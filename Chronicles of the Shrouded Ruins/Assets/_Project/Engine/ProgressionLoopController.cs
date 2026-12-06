using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Systems;
using UnityEngine;
using UnityEngine.InputSystem;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Engine
{
    /// <summary>
    /// Coordinates CharacterSystem, CultivationSystem (all 3 paths), TribulationSystem, and SamsaraSystem.
    /// </summary>
    public sealed class ProgressionLoopController : MonoBehaviour
    {
        [Header("Three-World Cultivation Paths")]
        [SerializeField] private CultivationPathSO luanGuPath;
        [SerializeField] private CultivationPathSO miJingPath;
        [SerializeField] private CultivationPathSO jinHuaPath;
        [Header("Character Creation Pools")]
        [SerializeField] private List<OriginSO> originPool = new List<OriginSO>();
        [SerializeField] private List<ConstitutionSO> constitutionPool = new List<ConstitutionSO>();
        [SerializeField] private CombatLoopController combatLoop;

        private CharacterSystem _characterSystem;
        private CultivationSystem _cultivationSystem;
        private TribulationSystem _tribulationSystem;
        private SamsaraSystem _samsaraSystem;
        private AchievementSystem _achievementSystem;
        private SaveSystem _saveSystem;
        private PlayerDatabase _playerDatabase;

        private EntityActorTag _playerActor;

        public CultivationSystem Cultivation => _cultivationSystem;

        private void Start()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return;

            if (combatLoop == null) combatLoop = GetComponent<CombatLoopController>();

            EnsurePaths();

            _saveSystem = new SaveSystem();
            _playerDatabase = new PlayerDatabase();
            _characterSystem = new CharacterSystem(ctx.Clock, ctx.Bus, ctx.StateStore);
            _cultivationSystem = new CultivationSystem(ctx.Bus, ctx.StateStore);
            _tribulationSystem = new TribulationSystem(ctx.Clock, ctx.Bus);
            _samsaraSystem = new SamsaraSystem(ctx.Bus, ctx.StateStore, _saveSystem);
            _achievementSystem = new AchievementSystem(ctx.Bus, ctx.StateStore);

            var actors = FindObjectsByType<EntityActorTag>(FindObjectsSortMode.None);
            for (int i = 0; i < actors.Length; i++)
            {
                if (actors[i].IsPlayer)
                {
                    _playerActor = actors[i];
                    _samsaraSystem.SetPlayerId(_playerActor.Id);
                    _achievementSystem.SetPlayerId(_playerActor.Id);
                    break;
                }
            }

            var (origins, constitutions) = ResolveOriginAndConstitutionPools();

            if (_playerActor != null)
            {
                _characterSystem.InitializeNewLife(_playerActor.Id, origins, constitutions);
            }

            ctx.Bus.Subscribe<TribulationCompletedEvent>(OnTribulationCompleted);
            ctx.Bus.Subscribe<CultivationBreakthroughEvent>(OnCultivationBreakthrough);
            ctx.Bus.Subscribe<OnSamsaraResetEvent>(OnSamsaraReset);
            ctx.Bus.Subscribe<UiRestartRunRequestEvent>(OnUiRestartRun);
            ctx.Bus.Subscribe<HitResolvedEvent>(OnHitResolved);
            ctx.Bus.Subscribe<EntityDefeatedEvent>(OnEntityDefeated);
            ctx.Bus.Subscribe<LocomotionStateChangedEvent>(OnLocomotionChanged);
            ctx.Bus.Subscribe<CombatStateChangedEvent>(OnCombatStateChanged);
            ctx.Bus.Subscribe<UiSaveGameRequestEvent>(OnUiSaveGame);
            ctx.Bus.Subscribe<UiQuitGameRequestEvent>(OnUiQuitGame);
            ctx.Bus.Subscribe<UiStartNewGameRequestEvent>(OnUiStartNewGame);
            ctx.Bus.Subscribe<UiLoadGameRequestEvent>(OnUiLoadGame);
            ctx.Bus.Subscribe<UiApplySettingsRequestEvent>(OnUiApplySettings);
            ctx.Bus.Subscribe<KarmaChoiceAppliedEvent>(_ => SyncPlayerDatabase());
            ctx.Bus.Subscribe<AchievementUnlockedEvent>(_ => SyncPlayerDatabase());
            ctx.Bus.Subscribe<UiTradeOfferRequestEvent>(OnUiTradeOffer);
            SyncPlayerDatabase();
        }

        private void OnDestroy()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx != null)
            {
                ctx.Bus.Unsubscribe<TribulationCompletedEvent>(OnTribulationCompleted);
                ctx.Bus.Unsubscribe<CultivationBreakthroughEvent>(OnCultivationBreakthrough);
                ctx.Bus.Unsubscribe<OnSamsaraResetEvent>(OnSamsaraReset);
                ctx.Bus.Unsubscribe<UiRestartRunRequestEvent>(OnUiRestartRun);
                ctx.Bus.Unsubscribe<HitResolvedEvent>(OnHitResolved);
                ctx.Bus.Unsubscribe<EntityDefeatedEvent>(OnEntityDefeated);
                ctx.Bus.Unsubscribe<LocomotionStateChangedEvent>(OnLocomotionChanged);
                ctx.Bus.Unsubscribe<CombatStateChangedEvent>(OnCombatStateChanged);
                ctx.Bus.Unsubscribe<UiSaveGameRequestEvent>(OnUiSaveGame);
                ctx.Bus.Unsubscribe<UiQuitGameRequestEvent>(OnUiQuitGame);
                ctx.Bus.Unsubscribe<UiStartNewGameRequestEvent>(OnUiStartNewGame);
                ctx.Bus.Unsubscribe<UiLoadGameRequestEvent>(OnUiLoadGame);
                ctx.Bus.Unsubscribe<UiApplySettingsRequestEvent>(OnUiApplySettings);
                ctx.Bus.Unsubscribe<UiTradeOfferRequestEvent>(OnUiTradeOffer);
            }
            _tribulationSystem?.Dispose();
            _samsaraSystem?.Dispose();
            _achievementSystem?.Dispose();
        }

        private void Update()
        {
            _characterSystem?.TickLifespan();

            if (_playerActor != null && _tribulationSystem != null)
            {
                _tribulationSystem.Tick(_playerActor.transform.position);
            }

            if (_cultivationSystem != null && GameRuntimeContext.Instance != null)
            {
                if (_cultivationSystem.TickMeditation(GameRuntimeContext.Instance.Clock.CombatDeltaTime))
                {
                    combatLoop?.HealPlayer(40f);
                    var path = GetActiveEraPath();
                    var pathSO = GetPathSO(path);
                    if (_cultivationSystem.CanAttemptBreakthrough(pathSO, out _, out var tier))
                    {
                        Debug.Log($"[Cultivation] {pathSO.DisplayName} 修為圓滿！可按 B 渡劫突破至【{tier.RealmName}】");
                    }
                }
            }

            if (Keyboard.current == null || _playerActor == null) return;

            // R = Start timed Meditation (can be interrupted by movement, combat, or DirectHit!)
            if (Keyboard.current.rKey.wasPressedThisFrame && _cultivationSystem != null)
            {
                _cultivationSystem.StartMeditation(GetActiveEraPath(), expReward: 150f);
            }

            // B = Attempt Breakthrough with 3D Tribulation for current Era's path
            if (Keyboard.current.bKey.wasPressedThisFrame && _cultivationSystem != null && _tribulationSystem != null)
            {
                var path = GetActiveEraPath();
                var pathSO = GetPathSO(path);
                if (_cultivationSystem.CanAttemptBreakthrough(pathSO, out int nextLvl, out var tier))
                {
                    _tribulationSystem.BeginTribulation(
                        _playerActor.Id,
                        path,
                        nextLvl,
                        BreakthroughMode.ExtremeRealm,
                        tier.TribulationWaveCount,
                        tier.TribulationDamageMultiplier);
                }
            }

            // T = Quick test 3D Tribulation
            if (Keyboard.current.tKey.wasPressedThisFrame && _tribulationSystem != null)
            {
                _tribulationSystem.BeginTribulation(_playerActor.Id, GetActiveEraPath(), 1, BreakthroughMode.ExtremeRealm, baseWaves: 3, baseDamageMultiplier: 1f);
            }

            // N = Train Samsara Technique (+25%)
            if (Keyboard.current.nKey.wasPressedThisFrame && _cultivationSystem != null)
            {
                _cultivationSystem.TrainSamsaraTechnique(0.25f);
            }

            // 1 / 2 / 3 = Switch between unlocked cultivation paths (must pick up other worlds' manuals first)
            if (GameRuntimeContext.Instance != null)
            {
                if (Keyboard.current.digit1Key.wasPressedThisFrame) TrySelectPath(CultivationPathType.LuanGu, "亂古法");
                if (Keyboard.current.digit2Key.wasPressedThisFrame) TrySelectPath(CultivationPathType.MiJing, "秘境法");
                if (Keyboard.current.digit3Key.wasPressedThisFrame) TrySelectPath(CultivationPathType.JinHua, "進化路");
            }
        }

        private void TrySelectPath(CultivationPathType path, string label)
        {
            var store = GameRuntimeContext.Instance?.StateStore;
            if (store == null) return;
            if (!store.SelectCultivationPath(path))
            {
                Debug.Log($"[Cultivation] 尚未拾取對應世界的【{label}】功法，無法修習！");
            }
            else
            {
                Debug.Log($"[Cultivation] 已切換當前修煉功法為【{label}】");
            }
        }

        public CultivationPathType GetActiveEraPath()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return CultivationPathType.LuanGu;
            return ctx.StateStore.Snapshot.SelectedCultivationPath;
        }

        private CultivationPathSO GetPathSO(CultivationPathType path)
        {
            return path switch
            {
                CultivationPathType.LuanGu => luanGuPath,
                CultivationPathType.MiJing => miJingPath,
                CultivationPathType.JinHua => jinHuaPath,
                _ => luanGuPath
            };
        }

        private void EnsurePaths()
        {
            if (luanGuPath == null) luanGuPath = CultivationPathCatalog.CreateRuntimePath(CultivationPathType.LuanGu);
            if (miJingPath == null) miJingPath = CultivationPathCatalog.CreateRuntimePath(CultivationPathType.MiJing);
            if (jinHuaPath == null) jinHuaPath = CultivationPathCatalog.CreateRuntimePath(CultivationPathType.JinHua);
        }

        private void OnHitResolved(HitResolvedEvent evt)
        {
            if (_playerActor == null) return;

            if (evt.TargetId == _playerActor.Id && evt.TriggeredInterrupt)
            {
                _cultivationSystem?.InterruptMeditation();
            }

            if (evt.AttackerId == _playerActor.Id && _cultivationSystem != null && combatLoop != null)
            {
                int enemyRealm = combatLoop.GetActorRealmLevel(evt.TargetId);
                float maxHp = Mathf.Max(1f, combatLoop.GetActorMaxHealth(evt.TargetId));
                float hitCompletion = Mathf.Clamp01(evt.FinalDamage / maxHp) * 0.6f;
                _cultivationSystem.GrantHigherRealmCombatExp(GetActiveEraPath(), enemyRealm, hitCompletion);
            }
        }

        private void OnEntityDefeated(EntityDefeatedEvent evt)
        {
            if (_playerActor == null || evt.KillerId != _playerActor.Id) return;
            var ctx = GameRuntimeContext.Instance;
            int enemyRealm = combatLoop != null ? combatLoop.GetActorRealmLevel(evt.EntityId) : 0;
            if (ctx != null)
            {
                int stonesEarned = 10 + enemyRealm * 15;
                ctx.StateStore.AddItemCount(NpcTradeCatalog.SpiritStoneItemId, stonesEarned);
            }
            if (_cultivationSystem != null && combatLoop != null)
            {
                _cultivationSystem.GrantHigherRealmCombatExp(GetActiveEraPath(), enemyRealm, 0.4f);
            }
        }

        private void OnUiTradeOffer(UiTradeOfferRequestEvent evt)
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null || _playerActor == null) return;
            if (!NpcTradeCatalog.TryGetOffer(evt.OfferId, out var offer)) return;

            int stones = ctx.StateStore.Snapshot.GetItemCount(NpcTradeCatalog.SpiritStoneItemId);
            if (stones < offer.CostSpiritStones)
            {
                ctx.Bus.Publish(new TradeCompletedEvent
                {
                    Succeeded = false,
                    Message = $"靈石不足！需要 {offer.CostSpiritStones} 靈石（目前持有 {stones}）。"
                });
                return;
            }

            if (offer.Category == TradeItemCategory.CultivationManual && ctx.StateStore.Snapshot.IsPathUnlocked(offer.UnlockPath))
            {
                ctx.Bus.Publish(new TradeCompletedEvent
                {
                    Succeeded = false,
                    Message = $"已習得 {offer.DisplayName}，無需重複購買。"
                });
                return;
            }

            ctx.StateStore.AddItemCount(NpcTradeCatalog.SpiritStoneItemId, -offer.CostSpiritStones);

            if (offer.Category == TradeItemCategory.CultivationManual)
            {
                ctx.StateStore.UnlockCultivationPath(offer.UnlockPath);
                ctx.Bus.Publish(new CultivationManualUnlockedEvent
                {
                    Path = offer.UnlockPath,
                    ManualId = offer.OfferId,
                    DisplayName = offer.DisplayName
                });
                ctx.Bus.Publish(new TradeCompletedEvent
                {
                    Succeeded = true,
                    Message = $"交易成功！習得 {offer.DisplayName}（消耗 {offer.CostSpiritStones} 靈石）。"
                });
            }
            else if (offer.Category == TradeItemCategory.RescueTalisman)
            {
                ctx.StateStore.AddItemCount(offer.OfferId, 1);
                ctx.Bus.Publish(new TradeCompletedEvent
                {
                    Succeeded = true,
                    Message = $"交易成功！獲得救場信物「{offer.DisplayName}」（按 G 鍵可於野外危急時召喚石村援軍）。"
                });
            }
            else
            {
                ctx.StateStore.AddItemCount(offer.OfferId, 1);
                ctx.StateStore.EquipWeapon(offer.OfferId);
                ctx.Bus.Publish(new WeaponEquippedEvent
                {
                    ActorId = _playerActor.Id,
                    WeaponId = offer.OfferId,
                    WeaponName = offer.DisplayName,
                    BonusDamage = offer.BonusDamage
                });
                ctx.Bus.Publish(new TradeCompletedEvent
                {
                    Succeeded = true,
                    Message = $"交易成功！裝備 {offer.DisplayName}（攻擊 +{offer.BonusDamage:0}，消耗 {offer.CostSpiritStones} 靈石）。"
                });
            }
            SyncPlayerDatabase();
        }

        private void OnLocomotionChanged(LocomotionStateChangedEvent evt)
        {
            if (_playerActor != null && evt.ActorId == _playerActor.Id && (evt.PlanarSpeed > 0.5f || evt.IsDodging))
            {
                _cultivationSystem?.InterruptMeditation();
            }
        }

        private void OnCombatStateChanged(CombatStateChangedEvent evt)
        {
            if (_playerActor != null && evt.ActorId == _playerActor.Id && evt.NewState != CombatState.Idle)
            {
                _cultivationSystem?.InterruptMeditation();
            }
        }

        private void OnCultivationBreakthrough(CultivationBreakthroughEvent evt)
        {
            if (_playerActor != null && combatLoop != null && combatLoop.CombatSystem != null)
            {
                int maxRealm = GameRuntimeContext.Instance != null
                    ? GameRuntimeContext.Instance.StateStore.Snapshot.GetMaxRealmLevel()
                    : evt.NewRealmLevel;
                combatLoop.CombatSystem.UpgradeActorRealmStats(_playerActor.Id, maxRealm);
            }
            SyncPlayerDatabase();
        }

        private void OnTribulationCompleted(TribulationCompletedEvent evt)
        {
            if (evt.Succeeded)
            {
                var pathSO = GetPathSO(evt.Path);
                _cultivationSystem?.CompleteBreakthrough(pathSO, evt.Mode);
                string realmName = CultivationPathCatalog.GetRealmName(evt.Path, evt.TargetRealmLevel);
                Debug.Log($"[Progression] 渡劫成功！晉升【{realmName}】！");
            }
            else
            {
                Debug.LogWarning("[Progression] 渡劫失敗！");
            }
        }

        private void OnSamsaraReset(OnSamsaraResetEvent evt)
        {
            _cultivationSystem?.ResetCultivationForReincarnation();
            Debug.Log($"[Samsara] 輪迴轉世完成！第 {evt.NewReincarnationCount + 1} 世，繼承法寶 {evt.InheritedTreasureCount} 件，待解封功法 {evt.SealedTechniqueCount} 部。");
        }

        private void OnUiRestartRun(UiRestartRunRequestEvent evt)
        {
            _cultivationSystem?.ResetCultivationForReincarnation();
            var (origins, constitutions) = ResolveOriginAndConstitutionPools();
            if (_playerActor != null)
            {
                _characterSystem?.InitializeNewLife(_playerActor.Id, origins, constitutions);
            }
        }

        private void OnUiSaveGame(UiSaveGameRequestEvent evt)
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null || _saveSystem == null) return;

            var snap = ctx.StateStore.Snapshot;
            var runData = new RunSaveData
            {
                OriginId = snap.OriginId,
                CurrentEra = snap.CurrentEra,
                CurrentNodeId = snap.CurrentNodeId,
                LifespanRemainingYears = snap.LifespanRemainingYears,
                DaoPurity = snap.DaoPurity,
                Impurities = snap.Impurities,
                SamsaraMastery = snap.SamsaraMastery,
                UnlockedAchievements = new List<string>(snap.UnlockedAchievements)
            };
            foreach (var kv in snap.PathRealms)
            {
                runData.PathRealms.Add(new PathRealmEntry { Path = kv.Key, Level = kv.Value });
            }
            foreach (var kv in snap.InventoryItems)
            {
                runData.InventoryItems.Add(new ItemCountEntry { ItemId = kv.Key, Count = kv.Value });
            }

            _saveSystem.SaveRun(runData);
            SyncPlayerDatabase();
            ctx.Bus.Publish(new GameSavedEvent
            {
                SavePath = _saveSystem.RunFilePath,
                SavedAtText = System.DateTime.Now.ToString("HH:mm:ss")
            });
            Debug.Log($"[SaveSystem] 存檔成功：{_saveSystem.RunFilePath}");
        }

        private void OnUiQuitGame(UiQuitGameRequestEvent evt)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnUiStartNewGame(UiStartNewGameRequestEvent evt)
        {
            OnUiRestartRun(new UiRestartRunRequestEvent());
            if (_playerActor != null)
            {
                combatLoop?.CombatSystem?.ReviveActor(_playerActor.Id);
            }
            SyncPlayerDatabase();
        }

        private void OnUiLoadGame(UiLoadGameRequestEvent evt)
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null || _saveSystem == null) return;

            var run = _saveSystem.LoadRun();
            if (run == null)
            {
                ctx.Bus.Publish(new GameLoadedEvent
                {
                    Success = false,
                    Message = "找不到存檔紀錄，請先「開新遊戲」並存檔。",
                    LoadedEra = EraRealm.DaHuang
                });
                return;
            }

            ctx.StateStore.ResetForNewRun(keepSamsaraInheritance: true);
            ctx.StateStore.SetIdentity(run.OriginId, ctx.StateStore.Snapshot.ConstitutionId, run.CurrentEra, run.CurrentNodeId, run.LifespanRemainingYears);
            ctx.StateStore.SetDaoFoundation(run.DaoPurity, run.Impurities);
            ctx.StateStore.SetSamsaraMastery(run.SamsaraMastery);

            if (run.PathRealms != null)
            {
                for (int i = 0; i < run.PathRealms.Count; i++)
                {
                    ctx.StateStore.SetRealmLevel(run.PathRealms[i].Path, run.PathRealms[i].Level);
                }
            }
            if (run.InventoryItems != null)
            {
                for (int i = 0; i < run.InventoryItems.Count; i++)
                {
                    ctx.StateStore.SetItemCount(run.InventoryItems[i].ItemId, run.InventoryItems[i].Count);
                }
            }
            if (run.UnlockedAchievements != null)
            {
                for (int i = 0; i < run.UnlockedAchievements.Count; i++)
                {
                    ctx.StateStore.UnlockAchievement(run.UnlockedAchievements[i]);
                }
            }

            if (_playerActor != null && combatLoop?.CombatSystem != null)
            {
                combatLoop.CombatSystem.UpgradeActorRealmStats(_playerActor.Id, ctx.StateStore.Snapshot.GetMaxRealmLevel());
            }

            ctx.Bus.Publish(new GameLoadedEvent
            {
                Success = true,
                Message = "存檔載入成功！",
                LoadedEra = run.CurrentEra
            });
            SyncPlayerDatabase();
        }

        private void SyncPlayerDatabase()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null || _playerDatabase == null) return;

            var combat = combatLoop?.CombatSystem;
            float hp = (_playerActor != null && combat != null) ? combat.GetHealth(_playerActor.Id) : 200f;
            float maxHp = (_playerActor != null && combat != null) ? combat.GetMaxHealth(_playerActor.Id) : 200f;
            float qi = (_playerActor != null && combat != null) ? combat.GetQi(_playerActor.Id) : 100f;

            var exps = new Dictionary<CultivationPathType, float>();
            if (_cultivationSystem != null)
            {
                exps[CultivationPathType.LuanGu] = _cultivationSystem.GetPathExp(CultivationPathType.LuanGu);
                exps[CultivationPathType.MiJing] = _cultivationSystem.GetPathExp(CultivationPathType.MiJing);
                exps[CultivationPathType.JinHua] = _cultivationSystem.GetPathExp(CultivationPathType.JinHua);
            }

            _playerDatabase.SyncFromSnapshot(ctx.StateStore.Snapshot, hp, maxHp, qi, 100f, 10f, exps);
        }

        private void OnUiApplySettings(UiApplySettingsRequestEvent evt)
        {
            AudioListener.volume = Mathf.Clamp01(evt.MasterVolume);
            var rig = FindAnyObjectByType<ThirdPersonCameraRig>();
            rig?.SetMouseSensitivity(evt.MouseSensitivityMultiplier);
        }

        private (List<OriginSO> origins, List<ConstitutionSO> constitutions) ResolveOriginAndConstitutionPools()
        {
            var origins = new List<OriginSO>();
            if (originPool != null)
            {
                for (int i = 0; i < originPool.Count; i++)
                {
                    if (originPool[i] != null && originPool[i].StartingEra == EraRealm.DaHuang)
                    {
                        origins.Add(originPool[i]);
                    }
                }
            }
            if (origins.Count == 0)
            {
                var fallbackOrigin = ScriptableObject.CreateInstance<OriginSO>();
                fallbackOrigin.InitializeIdentity("origin_shicun", "石村遺孤");
                origins.Add(fallbackOrigin);
            }

            var constitutions = constitutionPool != null && constitutionPool.Count > 0 ? constitutionPool : null;
            if (constitutions == null)
            {
                var fallbackConst = ScriptableObject.CreateInstance<ConstitutionSO>();
                fallbackConst.InitializeIdentity("const_huanggu", "荒古聖體");
                constitutions = new List<ConstitutionSO> { fallbackConst };
            }

            return (origins, constitutions);
        }
    }
}
