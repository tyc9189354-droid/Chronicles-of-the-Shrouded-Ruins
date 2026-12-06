using System.Linq;
using System.Text;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Engine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.View
{
    /// <summary>
    /// 古卷墨金 + 暗黑系統數值 + 可點擊星圖 HUD（只讀 StateStore 快照 & 訂閱 EventBus）。
    /// </summary>
    public sealed class HudController : MonoBehaviour
    {
        private static readonly Color InkBlack = new Color(0.06f, 0.055f, 0.05f, 0.90f);
        private static readonly Color DeepBronze = new Color(0.20f, 0.16f, 0.11f, 0.95f);
        private static readonly Color BronzeGold = new Color(0.84f, 0.68f, 0.36f, 1f);
        private static readonly Color CinnabarRed = new Color(0.80f, 0.20f, 0.16f, 1f);
        private static readonly Color JadeGreen = new Color(0.22f, 0.65f, 0.45f, 1f);

        private Text _statusText;
        private Text _sealedText;
        private Text _combatFeedText;
        private float _feedTimer;

        private Image _hpFill;
        private Text _hpText;
        private Image _cultivationFill;
        private Text _cultivationText;
        private float _playerHp = 200f;
        private float _playerMaxHp = 200f;
        private EntityId _playerId;

        private Image _chargeFill;
        private Text _chargeLabel;

        private GameObject _statusPanelGo;
        private GameObject _chargeBarBgGo;
        private GameObject _starHintGo;
        private GameObject _titleMenuPanel;
        private GameObject _optionsPanel;
        private Text _titleHintText;
        private Text _volumeLabelText;
        private Text _sensitivityLabelText;
        private float _masterVolume = 1.0f;
        private float _mouseSensitivity = 1.0f;
        private bool _optionsOpenedFromPause;

        private GameObject _starMapPanel;
        private GameObject _karmaPanel;
        private GameObject _deathPanel;
        private GameObject _pauseMenuPanel;
        private GameObject _achievementsPanel;
        private GameObject _databasePanel;
        private Text _achievementsListText;
        private Text _databaseContentText;
        private Text _pauseSaveHintText;
        private Text _karmaTitleText;
        private Text _karmaPromptText;
        private Button[] _karmaButtons;
        private Button[] _karmaTradeButtons;
        private Text _karmaTradeHeaderText;
        private string _activeKarmaEventId;
        private string _activeKarmaNpcId;
        private readonly string[] _activeTradeOfferIds = new string[3];

        private bool _isMeditating;
        private float _meditationProgress;

        private bool _isInRiver;
        private float _riverRemaining;
        private float _riverMax = 8f;
        private EraRealm _riverTargetEra;
        private bool _wasCursorLocked;

        private bool _isCharging;
        private float _chargeElapsed;
        private const float OverchargeThresholdPreview = 1.5f;
        private const float MaxChargePreview = 2.5f;

        private Font _builtinFont;

        private void Start()
        {
            _builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            FindPlayerId();
            EnsureEventSystem();
            BuildHudCanvas();
            SetGameplayHudVisible(false);
            UpdateCursorForPanels();

            var ctx = GameRuntimeContext.Instance;
            if (ctx != null)
            {
                ctx.Bus.Subscribe<CombatStateChangedEvent>(OnCombatStateChanged);
                ctx.Bus.Subscribe<EntityHealthChangedEvent>(OnEntityHealthChanged);
                ctx.Bus.Subscribe<HitResolvedEvent>(OnHitResolved);
                ctx.Bus.Subscribe<KarmaDialogueOpenedEvent>(OnKarmaDialogueOpened);
                ctx.Bus.Subscribe<WorldNodeTravelRequestedEvent>(OnWorldNodeTraveled);
                ctx.Bus.Subscribe<OnSamsaraResetEvent>(OnSamsaraReset);
                ctx.Bus.Subscribe<RiverOfTimeStateChangedEvent>(OnRiverStateChanged);
                ctx.Bus.Subscribe<RiverOfTimeRejectedEvent>(OnRiverRejected);
                ctx.Bus.Subscribe<RiverOfTimeKarmaAlteredEvent>(OnRiverKarmaAltered);
                ctx.Bus.Subscribe<RiverOfTimeBacklashEvent>(OnRiverBacklash);
                ctx.Bus.Subscribe<SoulDissipatedEvent>(OnSoulDissipated);
                ctx.Bus.Subscribe<CultivationBreakthroughEvent>(OnCultivationBreakthrough);
                ctx.Bus.Subscribe<MeditationStateChangedEvent>(OnMeditationStateChanged);
                ctx.Bus.Subscribe<MeditationInterruptedEvent>(OnMeditationInterrupted);
                ctx.Bus.Subscribe<MeditationCompletedEvent>(OnMeditationCompleted);
                ctx.Bus.Subscribe<CombatCultivationGainedEvent>(OnCombatCultivationGained);
                ctx.Bus.Subscribe<FlightRejectedEvent>(OnFlightRejected);
                ctx.Bus.Subscribe<CultivationManualUnlockedEvent>(OnManualUnlocked);
                ctx.Bus.Subscribe<TradeCompletedEvent>(OnTradeCompleted);
                ctx.Bus.Subscribe<GameSavedEvent>(OnGameSaved);
                ctx.Bus.Subscribe<GameLoadedEvent>(OnGameLoaded);
                ctx.Bus.Subscribe<AchievementUnlockedEvent>(OnAchievementUnlocked);
                ctx.Bus.Subscribe<ConspiracyOmenTriggeredEvent>(OnConspiracyOmen);
                ctx.Bus.Subscribe<DefenseQuestIssuedEvent>(OnDefenseQuestIssued);
                ctx.Bus.Subscribe<ConspiracyAssaultStartedEvent>(OnConspiracyAssaultStarted);
                ctx.Bus.Subscribe<ConspiracyResolvedEvent>(OnConspiracyResolved);
                ctx.Bus.Subscribe<FriendlyBeastInteractionEvent>(OnFriendlyBeastInteraction);
                ctx.Bus.Subscribe<VillageRescueSummonedEvent>(OnVillageRescueSummoned);
                ctx.Bus.Subscribe<VillageRescueEndedEvent>(OnVillageRescueEnded);
            }
        }

        private void OnDestroy()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return;
            ctx.Bus.Unsubscribe<CombatStateChangedEvent>(OnCombatStateChanged);
            ctx.Bus.Unsubscribe<EntityHealthChangedEvent>(OnEntityHealthChanged);
            ctx.Bus.Unsubscribe<HitResolvedEvent>(OnHitResolved);
            ctx.Bus.Unsubscribe<KarmaDialogueOpenedEvent>(OnKarmaDialogueOpened);
            ctx.Bus.Unsubscribe<WorldNodeTravelRequestedEvent>(OnWorldNodeTraveled);
            ctx.Bus.Unsubscribe<OnSamsaraResetEvent>(OnSamsaraReset);
            ctx.Bus.Unsubscribe<RiverOfTimeStateChangedEvent>(OnRiverStateChanged);
            ctx.Bus.Unsubscribe<RiverOfTimeRejectedEvent>(OnRiverRejected);
            ctx.Bus.Unsubscribe<RiverOfTimeKarmaAlteredEvent>(OnRiverKarmaAltered);
            ctx.Bus.Unsubscribe<RiverOfTimeBacklashEvent>(OnRiverBacklash);
            ctx.Bus.Unsubscribe<SoulDissipatedEvent>(OnSoulDissipated);
            ctx.Bus.Unsubscribe<CultivationBreakthroughEvent>(OnCultivationBreakthrough);
            ctx.Bus.Unsubscribe<MeditationStateChangedEvent>(OnMeditationStateChanged);
            ctx.Bus.Unsubscribe<MeditationInterruptedEvent>(OnMeditationInterrupted);
            ctx.Bus.Unsubscribe<MeditationCompletedEvent>(OnMeditationCompleted);
            ctx.Bus.Unsubscribe<CombatCultivationGainedEvent>(OnCombatCultivationGained);
            ctx.Bus.Unsubscribe<FlightRejectedEvent>(OnFlightRejected);
            ctx.Bus.Unsubscribe<CultivationManualUnlockedEvent>(OnManualUnlocked);
            ctx.Bus.Unsubscribe<TradeCompletedEvent>(OnTradeCompleted);
            ctx.Bus.Unsubscribe<GameSavedEvent>(OnGameSaved);
            ctx.Bus.Unsubscribe<GameLoadedEvent>(OnGameLoaded);
            ctx.Bus.Unsubscribe<AchievementUnlockedEvent>(OnAchievementUnlocked);
            ctx.Bus.Unsubscribe<ConspiracyOmenTriggeredEvent>(OnConspiracyOmen);
            ctx.Bus.Unsubscribe<DefenseQuestIssuedEvent>(OnDefenseQuestIssued);
            ctx.Bus.Unsubscribe<ConspiracyAssaultStartedEvent>(OnConspiracyAssaultStarted);
            ctx.Bus.Unsubscribe<ConspiracyResolvedEvent>(OnConspiracyResolved);
            ctx.Bus.Unsubscribe<FriendlyBeastInteractionEvent>(OnFriendlyBeastInteraction);
            ctx.Bus.Unsubscribe<VillageRescueSummonedEvent>(OnVillageRescueSummoned);
            ctx.Bus.Unsubscribe<VillageRescueEndedEvent>(OnVillageRescueEnded);
        }

        private void Update()
        {
            bool escPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#if UNITY_EDITOR
            // Unity Editor swallows the first Esc press to unlock CursorLockMode.Locked; detect that transition directly
            if (!escPressed && _wasCursorLocked && Cursor.lockState == CursorLockMode.None && !IsAnyPanelOpen())
            {
                escPressed = true;
            }
#endif
            if (escPressed)
            {
                HandleEscapePressed();
            }

            if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame && _starMapPanel != null
                && (_pauseMenuPanel == null || !_pauseMenuPanel.activeSelf))
            {
                _starMapPanel.SetActive(!_starMapPanel.activeSelf);
                UpdateCursorForPanels();
            }

            if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame
                && (_pauseMenuPanel == null || !_pauseMenuPanel.activeSelf))
            {
                GameRuntimeContext.Instance?.Bus.Publish(new UiUseRescueTalismanRequestEvent());
            }

            _wasCursorLocked = Cursor.lockState == CursorLockMode.Locked;

            if (_isMeditating)
            {
                _chargeFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_meditationProgress), 1f);
                _chargeFill.color = JadeGreen;
                _chargeLabel.text = $"【打坐吐納中】{_meditationProgress * 100f:0}% — 移動、出招或受擊將會打斷！";
                return;
            }

            if (_isInRiver)
            {
                _riverRemaining = Mathf.Max(0f, _riverRemaining - Time.deltaTime);
            }

            if (_isCharging) _chargeElapsed += Time.deltaTime;
            else _chargeElapsed = 0f;

            if (_feedTimer > 0f)
            {
                _feedTimer -= Time.deltaTime;
                if (_feedTimer <= 0f && _combatFeedText != null) _combatFeedText.text = string.Empty;
            }

            UpdateChargeBar();
            RefreshStatusSnapshot();
        }

        private void FindPlayerId()
        {
            var actors = FindObjectsByType<EntityActorTag>(FindObjectsSortMode.None);
            for (int i = 0; i < actors.Length; i++)
            {
                if (actors[i].IsPlayer)
                {
                    _playerId = actors[i].Id;
                    break;
                }
            }
        }

        private void OnCombatStateChanged(CombatStateChangedEvent evt)
        {
            if (!_playerId.IsValid) FindPlayerId();
            if (evt.ActorId == _playerId)
            {
                _isCharging = evt.NewState == CombatState.Charging;
                if (_isCharging) _chargeElapsed = 0f;
            }
        }

        private void OnEntityHealthChanged(EntityHealthChangedEvent evt)
        {
            if (!_playerId.IsValid) FindPlayerId();
            if (evt.EntityId == _playerId)
            {
                _playerHp = evt.CurrentHealth;
                _playerMaxHp = Mathf.Max(1f, evt.MaxHealth);
                if (_hpFill != null) _hpFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_playerHp / _playerMaxHp), 1f);
                if (_hpText != null) _hpText.text = $"氣血 {_playerHp:0} / {_playerMaxHp:0}";
            }
        }

        private void OnHitResolved(HitResolvedEvent evt)
        {
            if (_combatFeedText == null) return;
            if (evt.AttackerId == _playerId)
            {
                string tag = evt.Nature == DamageNature.PeriodicField ? "陣紋蝕傷" : "寶術命中";
                _combatFeedText.color = BronzeGold;
                _combatFeedText.text = $"【{tag}】造成 {evt.FinalDamage:0.0} 傷害";
                _feedTimer = 1.6f;
            }
            else if (evt.TargetId == _playerId)
            {
                _combatFeedText.color = CinnabarRed;
                _combatFeedText.text = evt.TriggeredInterrupt
                    ? $"【受擊打斷】損失 {evt.FinalDamage:0.0} 氣血！"
                    : $"【承受傷害】-{evt.FinalDamage:0.0} 氣血";
                _feedTimer = 1.6f;
            }
        }

        private void OnSamsaraReset(OnSamsaraResetEvent evt)
        {
            if (_combatFeedText == null) return;
            _combatFeedText.color = BronzeGold;
            _combatFeedText.text = $"【輪迴轉世】第 {evt.NewReincarnationCount + 1} 世開啟・繼承 {evt.InheritedTreasureCount} 件法寶";
            _feedTimer = 3.5f;
        }

        private void OnKarmaDialogueOpened(KarmaDialogueOpenedEvent evt)
        {
            if (_karmaPanel == null) return;
            _activeKarmaEventId = evt.EventId;
            _activeKarmaNpcId = evt.NpcId;
            _karmaTitleText.text = $"【因果與交易】{evt.NpcDisplayName}";
            _karmaPromptText.text = evt.PromptText;

            for (int i = 0; i < _karmaButtons.Length; i++)
            {
                if (evt.ChoiceTexts != null && i < evt.ChoiceTexts.Length)
                {
                    _karmaButtons[i].gameObject.SetActive(true);
                    _karmaButtons[i].GetComponentInChildren<Text>().text = evt.ChoiceTexts[i];
                }
                else
                {
                    _karmaButtons[i].gameObject.SetActive(false);
                }
            }

            RefreshKarmaTradeButtons();
            _karmaPanel.SetActive(true);
            UpdateCursorForPanels();
        }

        private void RefreshKarmaTradeButtons()
        {
            if (_karmaTradeButtons == null) return;
            int stones = GameRuntimeContext.Instance != null
                ? GameRuntimeContext.Instance.StateStore.Snapshot.GetItemCount(NpcTradeCatalog.SpiritStoneItemId)
                : 0;
            if (_karmaTradeHeaderText != null)
            {
                _karmaTradeHeaderText.text = $"— 此界功法與兵刃交易（持有靈石：{stones}）—";
            }

            var offers = NpcTradeCatalog.GetOffersForNpc(_activeKarmaNpcId);
            for (int i = 0; i < _karmaTradeButtons.Length; i++)
            {
                if (i < offers.Length)
                {
                    _activeTradeOfferIds[i] = offers[i].OfferId;
                    _karmaTradeButtons[i].gameObject.SetActive(true);
                    string tag = offers[i].Category == TradeItemCategory.CultivationManual ? "[功法]" : $"[兵刃 +{offers[i].BonusDamage:0}]";
                    _karmaTradeButtons[i].GetComponentInChildren<Text>().text = $"{tag} {offers[i].DisplayName}（{offers[i].CostSpiritStones} 靈石）";
                }
                else
                {
                    _activeTradeOfferIds[i] = null;
                    _karmaTradeButtons[i].gameObject.SetActive(false);
                }
            }
        }

        private void OnTradeCompleted(TradeCompletedEvent evt)
        {
            if (_combatFeedText != null)
            {
                _combatFeedText.color = evt.Succeeded ? JadeGreen : CinnabarRed;
                _combatFeedText.text = evt.Message;
                _feedTimer = 2.8f;
            }
            if (_karmaPanel != null && _karmaPanel.activeSelf)
            {
                RefreshKarmaTradeButtons();
            }
        }

        private void RequestTradeOffer(int index)
        {
            if (index < 0 || index >= _activeTradeOfferIds.Length) return;
            string offerId = _activeTradeOfferIds[index];
            if (string.IsNullOrEmpty(offerId)) return;
            GameRuntimeContext.Instance?.Bus.Publish(new UiTradeOfferRequestEvent
            {
                NpcId = _activeKarmaNpcId,
                OfferId = offerId
            });
        }

        private void OnWorldNodeTraveled(WorldNodeTravelRequestedEvent evt)
        {
            if (_starMapPanel != null) _starMapPanel.SetActive(false);
            UpdateCursorForPanels();
        }

        private void OnRiverStateChanged(RiverOfTimeStateChangedEvent evt)
        {
            _isInRiver = evt.IsInRiver;
            _riverRemaining = evt.RemainingStaySeconds;
            _riverMax = Mathf.Max(1f, evt.MaxStaySeconds);
            _riverTargetEra = evt.TargetEra;
            if (_isInRiver && _starMapPanel != null)
            {
                _starMapPanel.SetActive(false);
                UpdateCursorForPanels();
            }
        }

        private void OnRiverRejected(RiverOfTimeRejectedEvent evt)
        {
            if (_combatFeedText == null) return;
            _combatFeedText.color = CinnabarRed;
            _combatFeedText.text = $"{evt.Reason}（可按 R 打坐突破）";
            _feedTimer = 3.0f;
        }

        private void OnRiverKarmaAltered(RiverOfTimeKarmaAlteredEvent evt)
        {
            if (_combatFeedText == null) return;
            _combatFeedText.color = BronzeGold;
            _combatFeedText.text = $"【因果改寫】橫渡時間長河（第 {evt.CrossingCount} 次），因果錄已變動！";
            _feedTimer = 3.0f;
        }

        private void OnRiverBacklash(RiverOfTimeBacklashEvent evt)
        {
            if (_combatFeedText == null) return;
            _combatFeedText.color = CinnabarRed;
            _combatFeedText.text = $"【時間反噬】{evt.Reason}（-{evt.HealthPenalty:0} 氣血）";
            _feedTimer = 3.2f;
        }

        private void OnSoulDissipated(SoulDissipatedEvent evt)
        {
            if (_deathPanel == null) return;
            if (_starMapPanel != null) _starMapPanel.SetActive(false);
            if (_karmaPanel != null) _karmaPanel.SetActive(false);
            _deathPanel.SetActive(true);
            UpdateCursorForPanels();
        }

        private void OnCultivationBreakthrough(CultivationBreakthroughEvent evt)
        {
            if (_combatFeedText == null) return;
            string realmName = CultivationPathCatalog.GetRealmName(evt.Path, evt.NewRealmLevel);
            _combatFeedText.color = BronzeGold;
            _combatFeedText.text = $"【破境成功】晉升「{realmName}」！（道基純度 {evt.DaoPurity:0}）";
            _feedTimer = 3.0f;
        }

        private void OnConspiracyOmen(ConspiracyOmenTriggeredEvent evt)
        {
            if (_combatFeedText == null) return;
            _combatFeedText.color = new Color(0.95f, 0.72f, 0.25f, 1f);
            _combatFeedText.text = $"【世界預兆】{evt.OmenSummary}";
            _feedTimer = 4.5f;
        }

        private void OnDefenseQuestIssued(DefenseQuestIssuedEvent evt)
        {
            if (_combatFeedText == null) return;
            _combatFeedText.color = BronzeGold;
            _combatFeedText.text = $"【抵禦委託・{evt.QuestGiverDisplayName}】{evt.QuestTitle}";
            _feedTimer = 5.0f;
        }

        private void OnConspiracyAssaultStarted(ConspiracyAssaultStartedEvent evt)
        {
            if (_combatFeedText == null) return;
            _combatFeedText.color = CinnabarRed;
            _combatFeedText.text = $"【緊急警報】邪修與凶獸聯軍正進攻{evt.TargetZoneName}！";
            _feedTimer = 5.0f;
        }

        private void OnConspiracyResolved(ConspiracyResolvedEvent evt)
        {
            if (_combatFeedText == null) return;
            _combatFeedText.color = evt.Succeeded ? JadeGreen : CinnabarRed;
            _combatFeedText.text = $"【事件結算】{evt.Summary}";
            _feedTimer = 4.5f;
        }

        private void OnFriendlyBeastInteraction(FriendlyBeastInteractionEvent evt)
        {
            if (_combatFeedText == null) return;
            _combatFeedText.color = JadeGreen;
            _combatFeedText.text = $"【靈獸結緣】{evt.Message}";
            _feedTimer = 3.5f;
        }

        private void OnVillageRescueSummoned(VillageRescueSummonedEvent evt)
        {
            if (_combatFeedText == null) return;
            _combatFeedText.color = evt.Succeeded ? BronzeGold : CinnabarRed;
            _combatFeedText.text = $"【石村信物】{evt.Message}";
            _feedTimer = 4.0f;
        }

        private void OnVillageRescueEnded(VillageRescueEndedEvent evt)
        {
            if (_combatFeedText == null) return;
            _combatFeedText.color = BronzeGold;
            _combatFeedText.text = $"【援軍撤離】{evt.Summary}";
            _feedTimer = 3.5f;
        }

        private void OnMeditationStateChanged(MeditationStateChangedEvent evt)
        {
            _isMeditating = evt.IsMeditating;
            _meditationProgress = evt.Progress01;
        }

        private void OnMeditationInterrupted(MeditationInterruptedEvent evt)
        {
            if (_combatFeedText == null) return;
            _combatFeedText.color = CinnabarRed;
            _combatFeedText.text = evt.PenaltyApplied
                ? $"【打坐被打斷】氣息紊亂，修為扣減 {evt.ExpLost:0}！"
                : "【打坐中斷】幸未傷及道基。";
            _feedTimer = 2.6f;
        }

        private void OnMeditationCompleted(MeditationCompletedEvent evt)
        {
            if (_combatFeedText == null) return;
            _combatFeedText.color = JadeGreen;
            _combatFeedText.text = $"【打坐圓滿】修為 +{evt.ExpGained:0}（閉關效率 {evt.EfficiencyRatio * 100f:0}%，重複打坐將遞減）";
            _feedTimer = 2.6f;
        }

        private void OnCombatCultivationGained(CombatCultivationGainedEvent evt)
        {
            if (_combatFeedText == null) return;
            _combatFeedText.color = BronzeGold;
            _combatFeedText.text = $"【越境磨礪】激戰高境強敵（完成度 {evt.CompletionRatio * 100f:0}%），修為 +{evt.ExpGained:0}！";
            _feedTimer = 2.4f;
        }

        private void OnFlightRejected(FlightRejectedEvent evt)
        {
            if (_combatFeedText == null) return;
            _combatFeedText.color = CinnabarRed;
            _combatFeedText.text = $"【御空受限】{evt.Reason}";
            _feedTimer = 2.6f;
        }

        private void OnManualUnlocked(CultivationManualUnlockedEvent evt)
        {
            if (_combatFeedText == null) return;
            _combatFeedText.color = JadeGreen;
            _combatFeedText.text = $"【習得功法】{evt.DisplayName}！按 1/2/3 可切換修煉體系";
            _feedTimer = 3.2f;
        }

        private void OnGameSaved(GameSavedEvent evt)
        {
            if (_pauseSaveHintText != null)
            {
                _pauseSaveHintText.text = $"已於 {evt.SavedAtText} 存檔成功";
            }
            if (_combatFeedText != null)
            {
                _combatFeedText.color = JadeGreen;
                _combatFeedText.text = $"【存檔成功】進度已寫入 ({evt.SavedAtText})";
                _feedTimer = 2.4f;
            }
        }

        private void OnGameLoaded(GameLoadedEvent evt)
        {
            if (evt.Success)
            {
                if (_titleMenuPanel != null) _titleMenuPanel.SetActive(false);
                SetGameplayHudVisible(true);
                UpdateCursorForPanels();
                if (_combatFeedText != null)
                {
                    _combatFeedText.color = JadeGreen;
                    _combatFeedText.text = $"【{evt.Message}】";
                    _feedTimer = 2.6f;
                }
            }
            else if (_titleHintText != null)
            {
                _titleHintText.color = CinnabarRed;
                _titleHintText.text = evt.Message;
            }
        }

        private void OnAchievementUnlocked(AchievementUnlockedEvent evt)
        {
            if (_combatFeedText != null)
            {
                _combatFeedText.color = BronzeGold;
                _combatFeedText.text = $"【成就達成】{evt.Title} — {evt.Description}";
                _feedTimer = 3.2f;
            }
            if (_achievementsPanel != null && _achievementsPanel.activeSelf)
            {
                RefreshAchievementsList();
            }
        }

        private void HandleEscapePressed()
        {
            if (_titleMenuPanel != null && _titleMenuPanel.activeSelf) return;
            if (_deathPanel != null && _deathPanel.activeSelf) return;

            if (_optionsPanel != null && _optionsPanel.activeSelf)
            {
                CloseOptionsPanel();
                return;
            }

            if (_achievementsPanel != null && _achievementsPanel.activeSelf)
            {
                _achievementsPanel.SetActive(false);
                if (_pauseMenuPanel != null) _pauseMenuPanel.SetActive(true);
                UpdateCursorForPanels();
                return;
            }

            if (_databasePanel != null && _databasePanel.activeSelf)
            {
                _databasePanel.SetActive(false);
                if (_pauseMenuPanel != null) _pauseMenuPanel.SetActive(true);
                UpdateCursorForPanels();
                return;
            }

            if (_starMapPanel != null && _starMapPanel.activeSelf)
            {
                _starMapPanel.SetActive(false);
                UpdateCursorForPanels();
                return;
            }

            if (_karmaPanel != null && _karmaPanel.activeSelf)
            {
                _karmaPanel.SetActive(false);
                UpdateCursorForPanels();
                return;
            }

            if (_pauseMenuPanel != null)
            {
                bool nextOpen = !_pauseMenuPanel.activeSelf;
                _pauseMenuPanel.SetActive(nextOpen);
                if (_pauseSaveHintText != null) _pauseSaveHintText.text = string.Empty;
                UpdateCursorForPanels();
            }
        }

        private bool IsAnyPanelOpen()
        {
            return (_titleMenuPanel != null && _titleMenuPanel.activeSelf)
                || (_optionsPanel != null && _optionsPanel.activeSelf)
                || (_pauseMenuPanel != null && _pauseMenuPanel.activeSelf)
                || (_achievementsPanel != null && _achievementsPanel.activeSelf)
                || (_databasePanel != null && _databasePanel.activeSelf)
                || (_starMapPanel != null && _starMapPanel.activeSelf)
                || (_karmaPanel != null && _karmaPanel.activeSelf)
                || (_deathPanel != null && _deathPanel.activeSelf);
        }

        private void UpdateCursorForPanels()
        {
            bool pauseOpen = (_titleMenuPanel != null && _titleMenuPanel.activeSelf)
                          || (_optionsPanel != null && _optionsPanel.activeSelf)
                          || (_pauseMenuPanel != null && _pauseMenuPanel.activeSelf)
                          || (_achievementsPanel != null && _achievementsPanel.activeSelf)
                          || (_databasePanel != null && _databasePanel.activeSelf);
            bool anyOpen = IsAnyPanelOpen();

            GameRuntimeContext.Instance?.Clock.SetCombatPaused(pauseOpen);
            Cursor.lockState = anyOpen ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = anyOpen;
            _wasCursorLocked = Cursor.lockState == CursorLockMode.Locked;
        }

        private void UpdateChargeBar()
        {
            if (_chargeFill == null || _chargeLabel == null) return;

            if (_isMeditating)
            {
                _chargeFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_meditationProgress), 1f);
                _chargeFill.color = JadeGreen;
                _chargeLabel.text = $"【打坐吐納中】{_meditationProgress * 100f:0}% — 移動、出招或受擊將會打斷！";
                return;
            }

            if (_isInRiver)
            {
                _chargeFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_riverRemaining / _riverMax), 1f);
                _chargeFill.color = _riverRemaining < 2.5f ? CinnabarRed : new Color(0.45f, 0.40f, 0.95f, 1f);
                _chargeLabel.text = $"【時間長河穿梭中】剩餘 {_riverRemaining:0.0}s — 按【Enter】降臨目標紀元（不可久留！）";
                return;
            }

            float ratio = Mathf.Clamp01(_chargeElapsed / MaxChargePreview);
            _chargeFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
            bool overcharged = _chargeElapsed > OverchargeThresholdPreview;
            _chargeFill.color = overcharged ? CinnabarRed : BronzeGold;
            _chargeLabel.text = _isCharging
                ? (overcharged ? "【過載警戒】失去精準瞄準・隨機偏移" : $"蓄力引動中 {_chargeElapsed:0.0}s（過載閾值 {OverchargeThresholdPreview:0.0}s）")
                : "左鍵 普攻/蓄力 | 右鍵 閃避 | 貼牆前推 攀爬 | F 御空 | E 佈陣 | R 打坐 | B 破境 | M 星圖 | G 互動";
        }

        private void RefreshStatusSnapshot()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null || _statusText == null) return;

            var snap = ctx.StateStore.Snapshot;
            string eraName = snap.CurrentEra switch
            {
                EraRealm.DaHuang => "大荒古域・石村",
                EraRealm.Beidou => "北斗星域・荒古禁地",
                EraRealm.Kunlun => "崑崙場域・煉獄",
                _ => "未知域"
            };

            string luanName = snap.IsPathUnlocked(CultivationPathType.LuanGu)
                ? CultivationPathCatalog.GetRealmName(CultivationPathType.LuanGu, snap.GetRealmLevel(CultivationPathType.LuanGu))
                : "未習得";
            string miName = snap.IsPathUnlocked(CultivationPathType.MiJing)
                ? CultivationPathCatalog.GetRealmName(CultivationPathType.MiJing, snap.GetRealmLevel(CultivationPathType.MiJing))
                : "未習得";
            string jinName = snap.IsPathUnlocked(CultivationPathType.JinHua)
                ? CultivationPathCatalog.GetRealmName(CultivationPathType.JinHua, snap.GetRealmLevel(CultivationPathType.JinHua))
                : "未習得";

            int stones = snap.GetItemCount(NpcTradeCatalog.SpiritStoneItemId);
            _statusText.text =
                $"<size=20><b>【{eraName}】</b></size>  <size=14>靈石：{stones}</size>\n" +
                $"亂古[{luanName}] 秘境[{miName}] 進化[{jinName}]\n" +
                $"道基純度：{snap.DaoPurity:0}  |  雜質：{snap.Impurities:0}\n" +
                $"壽元：{snap.LifespanRemainingYears:0.0} 年  |  輪迴：{snap.SamsaraMastery * 100f:0}%（第 {snap.ReincarnationCount + 1} 世）";

            if (_cultivationFill != null && _cultivationText != null)
            {
                CultivationPathType activePath = snap.SelectedCultivationPath;
                string pathLabel = activePath switch
                {
                    CultivationPathType.MiJing => "秘境",
                    CultivationPathType.JinHua => "進化",
                    _ => "亂古"
                };
                int realmLevel = snap.GetRealmLevel(activePath);
                string realmName = CultivationPathCatalog.GetRealmName(activePath, realmLevel);
                float currentExp = snap.GetPathExp(activePath);
                float requiredExp = CultivationPathCatalog.GetRequiredExpForNextRealm(realmLevel);
                float ratio = Mathf.Clamp01(currentExp / Mathf.Max(1f, requiredExp));
                _cultivationFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
                _cultivationText.text = $"修為（{pathLabel}・{realmName}） {currentExp:0} / {requiredExp:0} ({ratio * 100f:0}%)";
            }

            if (_sealedText != null)
            {
                var sb = new StringBuilder();
                foreach (var kv in snap.Techniques)
                {
                    if (kv.Value.SealedByReincarnation)
                    {
                        sb.AppendLine($"[待條件解封] {kv.Key}");
                    }
                }
                _sealedText.text = sb.ToString();
            }
        }

        private void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildHudCanvas()
        {
            var canvasGo = new GameObject("AncientScroll_HUD");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();

            // Top-Left Ancient Scroll Panel
            _statusPanelGo = CreatePanel(canvasGo.transform, "StatusPanel", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -20f), new Vector2(510f, 214f));
            _statusText = CreateText(_statusPanelGo.transform, "StatusText", "", 16, BronzeGold, TextAnchor.UpperLeft, new Vector2(0f, -12f), new Vector2(478f, 118f));

            // HP Bar inside Status Panel
            var hpBg = CreatePanel(_statusPanelGo.transform, "HpBarBg", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(476f, 24f));
            var hpFillGo = new GameObject("HpFill");
            hpFillGo.transform.SetParent(hpBg.transform, false);
            _hpFill = hpFillGo.AddComponent<Image>();
            _hpFill.color = JadeGreen;
            var hpRt = _hpFill.rectTransform;
            hpRt.anchorMin = Vector2.zero;
            hpRt.anchorMax = Vector2.one;
            hpRt.offsetMin = new Vector2(2f, 2f);
            hpRt.offsetMax = new Vector2(-2f, -2f);
            _hpText = CreateText(hpBg.transform, "HpText", "氣血 200 / 200", 14, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(470f, 22f));
            _hpText.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _hpText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _hpText.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            // Cultivation Exp Progress Bar inside Status Panel
            var cultBg = CreatePanel(_statusPanelGo.transform, "CultivationBarBg", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(476f, 24f));
            var cultFillGo = new GameObject("CultivationFill");
            cultFillGo.transform.SetParent(cultBg.transform, false);
            _cultivationFill = cultFillGo.AddComponent<Image>();
            _cultivationFill.color = new Color(0.84f, 0.62f, 0.22f, 1f);
            var cultRt = _cultivationFill.rectTransform;
            cultRt.anchorMin = Vector2.zero;
            cultRt.anchorMax = new Vector2(0f, 1f);
            cultRt.offsetMin = new Vector2(2f, 2f);
            cultRt.offsetMax = new Vector2(-2f, -2f);
            _cultivationText = CreateText(cultBg.transform, "CultivationText", "修為 0 / 300 (0%)", 13, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(470f, 22f));
            _cultivationText.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _cultivationText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _cultivationText.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            _sealedText = CreateText(canvasGo.transform, "SealedText", "", 16, CinnabarRed, TextAnchor.UpperLeft, new Vector2(20f, -242f), new Vector2(460f, 100f));
            _sealedText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _sealedText.rectTransform.anchorMax = new Vector2(0f, 1f);
            _sealedText.rectTransform.pivot = new Vector2(0f, 1f);

            // Combat Feed Text
            _combatFeedText = CreateText(canvasGo.transform, "CombatFeed", "", 20, BronzeGold, TextAnchor.MiddleCenter, new Vector2(0f, 92f), new Vector2(680f, 36f));
            _combatFeedText.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            _combatFeedText.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            _combatFeedText.rectTransform.pivot = new Vector2(0.5f, 0f);

            // Bottom Charge / Overcharge Bar with Threshold Marker
            _chargeBarBgGo = CreatePanel(canvasGo.transform, "ChargeBarBg", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 32f), new Vector2(760f, 40f));
            var fillGo = new GameObject("ChargeFill");
            fillGo.transform.SetParent(_chargeBarBgGo.transform, false);
            _chargeFill = fillGo.AddComponent<Image>();
            _chargeFill.color = BronzeGold;
            var fillRt = _chargeFill.rectTransform;
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.offsetMin = new Vector2(3f, 3f);
            fillRt.offsetMax = new Vector2(-3f, -3f);

            // Overcharge threshold vertical line (1.5 / 2.5 = 0.6)
            var markerGo = new GameObject("OverchargeMarker");
            markerGo.transform.SetParent(_chargeBarBgGo.transform, false);
            var markerImg = markerGo.AddComponent<Image>();
            markerImg.color = CinnabarRed;
            var markerRt = markerImg.rectTransform;
            float ratioPos = OverchargeThresholdPreview / MaxChargePreview;
            markerRt.anchorMin = new Vector2(ratioPos, 0f);
            markerRt.anchorMax = new Vector2(ratioPos, 1f);
            markerRt.sizeDelta = new Vector2(4f, 0f);

            _chargeLabel = CreateText(_chargeBarBgGo.transform, "ChargeLabel", "", 15, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(750f, 34f));
            _chargeLabel.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _chargeLabel.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _chargeLabel.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            // Top-Right Star Map Toggle Hint & Panel
            _starHintGo = CreatePanel(canvasGo.transform, "StarMapBadge", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -20f), new Vector2(240f, 38f));
            var sealTxt = CreateText(_starHintGo.transform, "BadgeTxt", "【M】星圖  |  【Esc】系統選單", 15, BronzeGold, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(230f, 34f));
            sealTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            sealTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            sealTxt.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            _starMapPanel = CreatePanel(canvasGo.transform, "StarMapPanel", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -66f), new Vector2(300f, 230f));
            CreateText(_starMapPanel.transform, "StarTitle", "【三界節點星圖・跨界傳送】", 17, BronzeGold, TextAnchor.UpperCenter, new Vector2(0f, -12f), new Vector2(280f, 30f));
            CreateButton(_starMapPanel.transform, "大荒古域（石村）", new Vector2(0f, -55f), new Vector2(250f, 42f), () => RequestTravel("node_dahuang"));
            CreateButton(_starMapPanel.transform, "北斗星域（荒古禁地）", new Vector2(0f, -108f), new Vector2(250f, 42f), () => RequestTravel("node_beidou"));
            CreateButton(_starMapPanel.transform, "崑崙場域（煉獄）", new Vector2(0f, -161f), new Vector2(250f, 42f), () => RequestTravel("node_kunlun"));
            _starMapPanel.SetActive(false);

            // Center Karma & NPC Trade Panel
            _karmaPanel = CreatePanel(canvasGo.transform, "KarmaPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 470f));
            _karmaTitleText = CreateText(_karmaPanel.transform, "KarmaTitle", "【因果與交易】", 22, BronzeGold, TextAnchor.UpperCenter, new Vector2(0f, -14f), new Vector2(520f, 34f));
            _karmaPromptText = CreateText(_karmaPanel.transform, "KarmaPrompt", "", 16, Color.white, TextAnchor.UpperLeft, new Vector2(0f, -54f), new Vector2(500f, 64f));

            _karmaButtons = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                _karmaButtons[i] = CreateButton(_karmaPanel.transform, $"選項 {i + 1}", new Vector2(0f, -124f - i * 44f), new Vector2(490f, 38f), () => SelectKarmaChoice(idx));
            }

            _karmaTradeHeaderText = CreateText(_karmaPanel.transform, "TradeHeader", "— 此界功法與兵刃交易 —", 15, BronzeGold, TextAnchor.MiddleCenter, new Vector2(0f, -264f), new Vector2(500f, 26f));
            _karmaTradeButtons = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                int tIdx = i;
                _karmaTradeButtons[i] = CreateButton(_karmaPanel.transform, $"交易 {i + 1}", new Vector2(0f, -296f - i * 44f), new Vector2(490f, 38f), () => RequestTradeOffer(tIdx));
            }
            _karmaPanel.SetActive(false);

            // Death / Soul Dissipated Panel
            _deathPanel = CreatePanel(canvasGo.transform, "DeathPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 260f));
            var deathOutline = _deathPanel.GetComponent<Outline>();
            if (deathOutline != null) deathOutline.effectColor = CinnabarRed;
            CreateText(_deathPanel.transform, "DeathTitle", "【真靈消散・身死道消】", 26, CinnabarRed, TextAnchor.UpperCenter, new Vector2(0f, -24f), new Vector2(480f, 40f));
            CreateText(_deathPanel.transform, "DeathDesc", "輪迴法門尚未修成（未達 100%），無法重入輪迴。\n此世修為與因果已隨風而逝（按 N 可修習輪迴法門）。", 16, BronzeGold, TextAnchor.MiddleCenter, new Vector2(0f, -78f), new Vector2(460f, 70f));
            CreateButton(_deathPanel.transform, "重開一世", new Vector2(0f, -178f), new Vector2(220f, 46f), RestartNewRun);
            _deathPanel.SetActive(false);

            // Esc Pause Menu Panel
            _pauseMenuPanel = CreatePanel(canvasGo.transform, "PauseMenuPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(380f, 472f));
            CreateText(_pauseMenuPanel.transform, "PauseTitle", "【系統選單】", 24, BronzeGold, TextAnchor.UpperCenter, new Vector2(0f, -20f), new Vector2(340f, 36f));
            _pauseSaveHintText = CreateText(_pauseMenuPanel.transform, "SaveHint", "", 14, JadeGreen, TextAnchor.MiddleCenter, new Vector2(0f, -58f), new Vector2(340f, 24f));
            CreateButton(_pauseMenuPanel.transform, "繼續遊戲", new Vector2(0f, -92f), new Vector2(260f, 44f), ResumeFromPauseMenu);
            CreateButton(_pauseMenuPanel.transform, "立即存檔", new Vector2(0f, -150f), new Vector2(260f, 44f), () => GameRuntimeContext.Instance?.Bus.Publish(new UiSaveGameRequestEvent()));
            CreateButton(_pauseMenuPanel.transform, "成就列表", new Vector2(0f, -208f), new Vector2(260f, 44f), OpenAchievementsPanel);
            CreateButton(_pauseMenuPanel.transform, "玩家資料庫", new Vector2(0f, -266f), new Vector2(260f, 44f), OpenDatabasePanel);
            CreateButton(_pauseMenuPanel.transform, "遊戲選項", new Vector2(0f, -324f), new Vector2(260f, 44f), () => OpenOptionsPanel(fromPause: true));
            CreateButton(_pauseMenuPanel.transform, "離開遊戲", new Vector2(0f, -382f), new Vector2(260f, 44f), () => GameRuntimeContext.Instance?.Bus.Publish(new UiQuitGameRequestEvent()));
            _pauseMenuPanel.SetActive(false);

            // Player Database Panel
            _databasePanel = CreatePanel(canvasGo.transform, "DatabasePanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 440f));
            CreateText(_databasePanel.transform, "DbTitle", "【玩家資料庫 (PlayerDatabase.json)】", 22, BronzeGold, TextAnchor.UpperCenter, new Vector2(0f, -18f), new Vector2(640f, 34f));
            _databaseContentText = CreateText(_databasePanel.transform, "DbContent", "", 15, Color.white, TextAnchor.UpperLeft, new Vector2(0f, -64f), new Vector2(620f, 296f));
            CreateButton(_databasePanel.transform, "返回選單", new Vector2(0f, -374f), new Vector2(200f, 42f), CloseDatabasePanel);
            _databasePanel.SetActive(false);

            // Achievements Panel
            _achievementsPanel = CreatePanel(canvasGo.transform, "AchievementsPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 420f));
            CreateText(_achievementsPanel.transform, "AchTitle", "【成就錄】", 24, BronzeGold, TextAnchor.UpperCenter, new Vector2(0f, -18f), new Vector2(520f, 36f));
            _achievementsListText = CreateText(_achievementsPanel.transform, "AchList", "", 16, Color.white, TextAnchor.UpperLeft, new Vector2(0f, -66f), new Vector2(500f, 270f));
            CreateButton(_achievementsPanel.transform, "返回選單", new Vector2(0f, -354f), new Vector2(200f, 42f), CloseAchievementsPanel);
            _achievementsPanel.SetActive(false);

            // Title / Main Menu Screen (shown on game launch)
            _titleMenuPanel = CreatePanel(canvasGo.transform, "TitleMenuPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
            _titleMenuPanel.GetComponent<Image>().color = new Color(0.04f, 0.038f, 0.035f, 0.94f);
            var titleCard = CreatePanel(_titleMenuPanel.transform, "TitleCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 430f));
            CreateText(titleCard.transform, "GameTitle", "【遮天墟紀】", 34, BronzeGold, TextAnchor.UpperCenter, new Vector2(0f, -26f), new Vector2(420f, 46f));
            CreateText(titleCard.transform, "GameSubtitle", "Chronicles of the Shrouded Ruins", 15, new Color(0.75f, 0.72f, 0.66f), TextAnchor.UpperCenter, new Vector2(0f, -74f), new Vector2(420f, 24f));
            _titleHintText = CreateText(titleCard.transform, "TitleHint", "", 15, BronzeGold, TextAnchor.MiddleCenter, new Vector2(0f, -106f), new Vector2(420f, 28f));
            CreateButton(titleCard.transform, "開新遊戲", new Vector2(0f, -148f), new Vector2(280f, 48f), StartNewGameFromTitle);
            CreateButton(titleCard.transform, "載入存檔", new Vector2(0f, -210f), new Vector2(280f, 48f), LoadGameFromTitle);
            CreateButton(titleCard.transform, "遊戲選項", new Vector2(0f, -272f), new Vector2(280f, 48f), () => OpenOptionsPanel(fromPause: false));
            CreateButton(titleCard.transform, "離開遊戲", new Vector2(0f, -334f), new Vector2(280f, 48f), () => GameRuntimeContext.Instance?.Bus.Publish(new UiQuitGameRequestEvent()));

            // Options Panel
            _optionsPanel = CreatePanel(canvasGo.transform, "OptionsPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 320f));
            CreateText(_optionsPanel.transform, "OptTitle", "【遊戲選項】", 24, BronzeGold, TextAnchor.UpperCenter, new Vector2(0f, -20f), new Vector2(420f, 36f));
            _volumeLabelText = CreateText(_optionsPanel.transform, "VolLabel", "主音量：100%", 18, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, -86f), new Vector2(220f, 36f));
            CreateButton(_optionsPanel.transform, "-", new Vector2(-145f, -86f), new Vector2(52f, 38f), () => AdjustVolume(-0.1f));
            CreateButton(_optionsPanel.transform, "+", new Vector2(145f, -86f), new Vector2(52f, 38f), () => AdjustVolume(0.1f));

            _sensitivityLabelText = CreateText(_optionsPanel.transform, "SensLabel", "視角靈敏度：1.0x", 18, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, -150f), new Vector2(220f, 36f));
            CreateButton(_optionsPanel.transform, "-", new Vector2(-145f, -150f), new Vector2(52f, 38f), () => AdjustSensitivity(-0.2f));
            CreateButton(_optionsPanel.transform, "+", new Vector2(145f, -150f), new Vector2(52f, 38f), () => AdjustSensitivity(0.2f));

            CreateButton(_optionsPanel.transform, "套用並返回", new Vector2(0f, -240f), new Vector2(220f, 44f), CloseOptionsPanel);
            _optionsPanel.SetActive(false);
        }

        private void SetGameplayHudVisible(bool visible)
        {
            if (_statusPanelGo != null) _statusPanelGo.SetActive(visible);
            if (_chargeBarBgGo != null) _chargeBarBgGo.SetActive(visible);
            if (_starHintGo != null) _starHintGo.SetActive(visible);
            if (_sealedText != null) _sealedText.gameObject.SetActive(visible);
        }

        private void StartNewGameFromTitle()
        {
            GameRuntimeContext.Instance?.Bus.Publish(new UiStartNewGameRequestEvent());
            if (_titleMenuPanel != null) _titleMenuPanel.SetActive(false);
            SetGameplayHudVisible(true);
            UpdateCursorForPanels();
        }

        private void LoadGameFromTitle()
        {
            GameRuntimeContext.Instance?.Bus.Publish(new UiLoadGameRequestEvent());
        }

        private void OpenOptionsPanel(bool fromPause)
        {
            _optionsOpenedFromPause = fromPause;
            if (fromPause && _pauseMenuPanel != null) _pauseMenuPanel.SetActive(false);
            if (!fromPause && _titleMenuPanel != null) _titleMenuPanel.SetActive(false);
            if (_optionsPanel != null) _optionsPanel.SetActive(true);
            UpdateCursorForPanels();
        }

        private void CloseOptionsPanel()
        {
            GameRuntimeContext.Instance?.Bus.Publish(new UiApplySettingsRequestEvent
            {
                MasterVolume = _masterVolume,
                MouseSensitivityMultiplier = _mouseSensitivity
            });
            if (_optionsPanel != null) _optionsPanel.SetActive(false);
            if (_optionsOpenedFromPause && _pauseMenuPanel != null) _pauseMenuPanel.SetActive(true);
            else if (!_optionsOpenedFromPause && _titleMenuPanel != null) _titleMenuPanel.SetActive(true);
            UpdateCursorForPanels();
        }

        private void AdjustVolume(float delta)
        {
            _masterVolume = Mathf.Clamp(_masterVolume + delta, 0f, 1f);
            if (_volumeLabelText != null) _volumeLabelText.text = $"主音量：{_masterVolume * 100f:0}%";
        }

        private void AdjustSensitivity(float delta)
        {
            _mouseSensitivity = Mathf.Clamp(_mouseSensitivity + delta, 0.4f, 2.6f);
            if (_sensitivityLabelText != null) _sensitivityLabelText.text = $"視角靈敏度：{_mouseSensitivity:0.0}x";
        }

        private void ResumeFromPauseMenu()
        {
            if (_pauseMenuPanel != null) _pauseMenuPanel.SetActive(false);
            UpdateCursorForPanels();
        }

        private void OpenAchievementsPanel()
        {
            if (_pauseMenuPanel != null) _pauseMenuPanel.SetActive(false);
            if (_achievementsPanel != null) _achievementsPanel.SetActive(true);
            RefreshAchievementsList();
            UpdateCursorForPanels();
        }

        private void CloseAchievementsPanel()
        {
            if (_achievementsPanel != null) _achievementsPanel.SetActive(false);
            if (_pauseMenuPanel != null) _pauseMenuPanel.SetActive(true);
            UpdateCursorForPanels();
        }

        private void OpenDatabasePanel()
        {
            if (_pauseMenuPanel != null) _pauseMenuPanel.SetActive(false);
            if (_databasePanel != null) _databasePanel.SetActive(true);
            if (_databaseContentText != null)
            {
                string header = string.Empty;
                var ctx = GameRuntimeContext.Instance;
                if (ctx != null)
                {
                    var snap = ctx.StateStore.Snapshot;
                    string flyStatus = CultivationPathCatalog.CanFlyInEra(snap.CurrentEra, snap.GetRealmLevel(CultivationPathType.LuanGu))
                        ? "已解封"
                        : "大荒禁空（需化靈境）";
                    header = $"<b>【即時玩家狀態】</b> 出身：{snap.OriginId}  |  體質：{snap.ConstitutionId}  |  御空：{flyStatus}\n\n";
                }
                _databaseContentText.text = header + new PlayerDatabase().FormatSummaryReport();
            }
            UpdateCursorForPanels();
        }

        private void CloseDatabasePanel()
        {
            if (_databasePanel != null) _databasePanel.SetActive(false);
            if (_pauseMenuPanel != null) _pauseMenuPanel.SetActive(true);
            UpdateCursorForPanels();
        }

        private void RefreshAchievementsList()
        {
            if (_achievementsListText == null || GameRuntimeContext.Instance == null) return;
            var unlocked = GameRuntimeContext.Instance.StateStore.Snapshot.UnlockedAchievements;
            var sb = new StringBuilder();
            for (int i = 0; i < AchievementCatalog.All.Length; i++)
            {
                var def = AchievementCatalog.All[i];
                bool isUnlocked = unlocked.Contains(def.Id);
                string tag = isUnlocked ? "<color=#D6AD5C>[已達成]</color>" : "<color=#888888>[未解鎖]</color>";
                sb.AppendLine($"{tag} <b>{def.Title}</b> — {def.Description}\n");
            }
            _achievementsListText.text = sb.ToString();
        }

        private void RestartNewRun()
        {
            if (_deathPanel != null) _deathPanel.SetActive(false);
            UpdateCursorForPanels();
            GameRuntimeContext.Instance?.Bus.Publish(new UiRestartRunRequestEvent());
        }

        private void RequestTravel(string targetNodeId)
        {
            GameRuntimeContext.Instance?.Bus.Publish(new UiTravelNodeRequestEvent { TargetNodeId = targetNodeId });
        }

        private void SelectKarmaChoice(int index)
        {
            if (!string.IsNullOrEmpty(_activeKarmaEventId))
            {
                GameRuntimeContext.Instance?.Bus.Publish(new UiKarmaChoiceRequestEvent
                {
                    EventId = _activeKarmaEventId,
                    ChoiceIndex = index
                });
            }
            if (_karmaPanel != null) _karmaPanel.SetActive(false);
            UpdateCursorForPanels();
        }

        private GameObject CreatePanel(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = InkBlack;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = BronzeGold;
            outline.effectDistance = new Vector2(2f, -2f);

            var rt = img.rectTransform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private Text CreateText(Transform parent, string name, string content, int fontSize, Color color, TextAnchor alignment, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = _builtinFont;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.text = content;
            text.supportRichText = true;

            var rt = text.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return text;
        }

        private Button CreateButton(Transform parent, string label, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = DeepBronze;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = BronzeGold;

            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);

            var txt = CreateText(go.transform, "Label", label, 16, BronzeGold, TextAnchor.MiddleCenter, Vector2.zero, size);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;

            return btn;
        }
    }
}
