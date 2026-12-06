using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Systems;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Engine
{
    /// <summary>
    /// Scene-level coordinator bridging ActionCombatSystem, ProficiencySystem, EnemyAiSystem, and Engine actors.
    /// </summary>
    public sealed class CombatLoopController : MonoBehaviour
    {
        [Header("Optional ScriptableObject Overrides")]
        [SerializeField] private TechniqueSO primaryTechnique;
        [SerializeField] private TechniqueSO formationTechnique;
        [SerializeField] private TechniqueSO enemyAttackTechnique;

        private ActionCombatSystem _combatSystem;
        private ProficiencySystem _proficiencySystem;
        private EnemyAiSystem _enemyAiSystem;
        private NpcFactionAiSystem _npcFactionAi;
        private WorldEventDirectorSystem _worldEventDirector;

        private EntityActorTag _playerActor;
        private CharacterMotor _playerMotor;
        private readonly Dictionary<EntityId, HitboxDriver> _hitboxDrivers = new Dictionary<EntityId, HitboxDriver>();
        private readonly Dictionary<EntityId, Transform> _actorTransforms = new Dictionary<EntityId, Transform>();
        private readonly Dictionary<EntityId, Renderer> _actorRenderers = new Dictionary<EntityId, Renderer>();
        private readonly Dictionary<EntityId, float> _flashTimers = new Dictionary<EntityId, float>();
        private readonly Dictionary<EntityId, int> _actorRealms = new Dictionary<EntityId, int>();
        private readonly Dictionary<EntityId, float> _actorMaxHealth = new Dictionary<EntityId, float>();
        private readonly Dictionary<EntityId, float> _actorCultivationExp = new Dictionary<EntityId, float>();
        private readonly Dictionary<EntityId, EntityActorTag> _actorTags = new Dictionary<EntityId, EntityActorTag>();
        private readonly List<EntityId> _enemyIds = new List<EntityId>();
        private readonly List<EntityId> _npcIds = new List<EntityId>();
        private readonly List<EntityId> _allCombatActorIds = new List<EntityId>();
        private CultivationPathSO _sharedCultivationPath;

        public ActionCombatSystem CombatSystem => _combatSystem;

        public int GetActorRealmLevel(EntityId id) => _actorRealms.TryGetValue(id, out int lvl) ? lvl : 0;
        public float GetActorMaxHealth(EntityId id) => _actorMaxHealth.TryGetValue(id, out float hp) ? hp : 150f;

        private void Start()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return;

            EnsureDefaultTechniques();

            _combatSystem = new ActionCombatSystem(ctx.Clock, ctx.Bus, ctx.StateStore);
            _proficiencySystem = new ProficiencySystem(ctx.StateStore, ctx.Bus, usesPerLevel: 3);
            _enemyAiSystem = new EnemyAiSystem(ctx.Clock, ctx.Bus, ctx.StateStore);
            _npcFactionAi = new NpcFactionAiSystem(ctx.Clock, ctx.Bus, ctx.StateStore);
            _worldEventDirector = new WorldEventDirectorSystem(ctx.Clock, ctx.Bus, ctx.StateStore);
            _sharedCultivationPath = CultivationPathCatalog.CreateRuntimePath(CultivationPathType.LuanGu);

            ctx.Bus.Subscribe<AttackExecutionRequestedEvent>(OnAttackExecutionRequested);
            ctx.Bus.Subscribe<FormationPlacedEvent>(OnFormationPlaced);
            ctx.Bus.Subscribe<HitResolvedEvent>(OnHitResolved);
            ctx.Bus.Subscribe<SoulDissipatedEvent>(OnSoulDissipated);
            ctx.Bus.Subscribe<OnSamsaraResetEvent>(OnSamsaraReset);
            ctx.Bus.Subscribe<UiRestartRunRequestEvent>(OnUiRestartRun);
            ctx.Bus.Subscribe<KarmaChoiceAppliedEvent>(OnKarmaChoiceApplied);
            ctx.Bus.Subscribe<UiUseRescueTalismanRequestEvent>(OnUiUseRescueTalisman);
            ctx.Bus.Subscribe<UiAcceptDefenseQuestRequestEvent>(OnUiAcceptDefenseQuest);

            RegisterSceneActors();
        }

        private void OnDestroy()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx != null)
            {
                ctx.Bus.Unsubscribe<AttackExecutionRequestedEvent>(OnAttackExecutionRequested);
                ctx.Bus.Unsubscribe<FormationPlacedEvent>(OnFormationPlaced);
                ctx.Bus.Unsubscribe<HitResolvedEvent>(OnHitResolved);
                ctx.Bus.Unsubscribe<SoulDissipatedEvent>(OnSoulDissipated);
                ctx.Bus.Unsubscribe<OnSamsaraResetEvent>(OnSamsaraReset);
                ctx.Bus.Unsubscribe<UiRestartRunRequestEvent>(OnUiRestartRun);
                ctx.Bus.Unsubscribe<KarmaChoiceAppliedEvent>(OnKarmaChoiceApplied);
                ctx.Bus.Unsubscribe<UiUseRescueTalismanRequestEvent>(OnUiUseRescueTalisman);
                ctx.Bus.Unsubscribe<UiAcceptDefenseQuestRequestEvent>(OnUiAcceptDefenseQuest);
            }
            _proficiencySystem?.Dispose();
            _enemyAiSystem?.Dispose();
            _npcFactionAi?.Dispose();
            _worldEventDirector?.Dispose();
        }

        private void Update()
        {
            if (_combatSystem == null) return;

            _combatSystem.Tick();
            _worldEventDirector?.Tick(
                hasAvailableConspirators: () => HasAliveConspiracyCandidates(),
                onOmenSpawnConspirators: (stagingPos, targetPos) => DesignateConspiracyParticipants());

            if (_playerActor != null && _enemyAiSystem != null)
            {
                _enemyAiSystem.Tick(
                    _playerActor.transform.position,
                    id => _actorTransforms.TryGetValue(id, out var t) ? t.position : Vector3.zero,
                    (id, step) =>
                    {
                        if (_actorTransforms.TryGetValue(id, out var t))
                        {
                            t.position += step;
                            if (Mathf.Abs(step.y) < 0.001f)
                            {
                                SnapTransformToTerrain(t, isBeastCenterPivot: true);
                            }
                            if (step.sqrMagnitude > 0.0001f)
                            {
                                t.rotation = Quaternion.LookRotation(step.normalized, Vector3.up);
                            }
                        }
                    },
                    id =>
                    {
                        if (_actorTransforms.TryGetValue(id, out var t) && t != null && t.gameObject.activeInHierarchy)
                        {
                            int realm = _actorRealms.TryGetValue(id, out int r) ? r : 1;
                            _combatSystem.TryStartAttackOrCharge(id, enemyAttackTechnique, realmTier: realm);
                        }
                    },
                    id =>
                    {
                        int realm = _actorRealms.TryGetValue(id, out int r) ? r : 1;
                        EraRealm era = GameRuntimeContext.Instance != null ? GameRuntimeContext.Instance.StateStore.Snapshot.CurrentEra : EraRealm.DaHuang;
                        return CultivationPathCatalog.CanFlyInEra(era, realm);
                    },
                    _allCombatActorIds,
                    id => _combatSystem.GetHealth(id) > 0f && _actorTransforms.TryGetValue(id, out var t) && t != null && t.gameObject.activeInHierarchy,
                    (id, dir) =>
                    {
                        if (_actorTransforms.TryGetValue(id, out var t) && t != null && dir.sqrMagnitude > 0.001f)
                        {
                            dir.y = 0f;
                            if (dir.sqrMagnitude > 0.001f) t.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                        }
                    },
                    villageNoEntryCenter: (GameRuntimeContext.Instance == null || GameRuntimeContext.Instance.StateStore.Snapshot.CurrentEra == EraRealm.DaHuang) ? Vector3.zero : (Vector3?)null,
                    villageNoEntryRadius: 32f);
            }

            TickNpcAndBeastCultivation();

            if (_playerActor != null && _npcFactionAi != null)
            {
                _npcFactionAi.Tick(
                    _playerActor.transform.position,
                    _enemyIds,
                    id => _combatSystem.GetHealth(id) > 0f && _actorTransforms.TryGetValue(id, out var t) && t.gameObject.activeInHierarchy,
                    id => _actorTransforms.TryGetValue(id, out var t) ? t.position : Vector3.zero,
                    (id, step) =>
                    {
                        if (_actorTransforms.TryGetValue(id, out var t) && t.gameObject.activeInHierarchy)
                        {
                            t.position += step;
                            if (Mathf.Abs(step.y) < 0.001f)
                            {
                                SnapTransformToTerrain(t, isBeastCenterPivot: false);
                            }
                            if (step.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(step.normalized, Vector3.up);
                        }
                    },
                    (attackerId, targetId) =>
                    {
                        if (_actorTransforms.TryGetValue(attackerId, out var atkT) && _actorTransforms.TryGetValue(targetId, out var tgtT))
                        {
                            var tag = atkT.GetComponent<EntityActorTag>();
                            if (tag != null && tag.Role == ActorRole.LiuShen)
                            {
                                // Liu Shen strikes intruders inside the protective barrier directly with spirit-vine power
                                _combatSystem.SubmitHitReport(new HitReport
                                {
                                    AttackerId = attackerId,
                                    TargetId = targetId,
                                    TechniqueId = "liushen_barrier_strike",
                                    ResolvedStats = new ResolvedTechniqueStats { DamageMultiplier = 1f, DamageNature = DamageNature.DirectHit },
                                    BaseDamage = 120f,
                                    CenterDistanceRatio = 0f,
                                    Nature = DamageNature.DirectHit,
                                    HitPoint = tgtT.position + Vector3.up
                                });
                            }
                            else
                            {
                                Vector3 look = tgtT.position - atkT.position;
                                look.y = 0f;
                                if (look.sqrMagnitude > 0.001f) atkT.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
                                _combatSystem.TryStartAttackOrCharge(attackerId, enemyAttackTechnique, tag != null ? tag.RealmLevel : 1);
                            }
                        }
                    },
                    healStep: (id, amount) => _combatSystem.HealActor(id, amount),
                    getHealth: id => _combatSystem.GetHealth(id),
                    getMaxHealth: id => _combatSystem.GetMaxHealth(id),
                    teleportStep: (id, pos) =>
                    {
                        if (_actorTransforms.TryGetValue(id, out var t) && t != null)
                        {
                            t.position = pos;
                            SnapTransformToTerrain(t, isBeastCenterPivot: false);
                        }
                    });
            }

            UpdateHitFlashes();
        }

        public void OnPlayerAttackPressed()
        {
            if (_combatSystem == null || _playerActor == null) return;
            int mastery = GetPlayerMastery(primaryTechnique.Id);
            _combatSystem.TryStartAttackOrCharge(_playerActor.Id, primaryTechnique, realmTier: GetPlayerHighestRealm(), masteryLevel: mastery);
        }

        public void OnPlayerAttackReleased()
        {
            if (_combatSystem == null || _playerActor == null) return;
            _combatSystem.ReleaseCharge(_playerActor.Id);
        }

        public void OnPlayerPlaceFormation()
        {
            if (_combatSystem == null || _playerActor == null) return;
            Vector3 targetPos = _playerActor.transform.position + _playerActor.transform.forward * 3.0f;
            int mastery = GetPlayerMastery(formationTechnique.Id);
            _combatSystem.TryPlaceFormation(_playerActor.Id, formationTechnique, targetPos, realmTier: GetPlayerHighestRealm(), masteryLevel: mastery);
        }

        private static void SnapTransformToTerrain(Transform t, bool isBeastCenterPivot)
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain == null || t == null) return;
            Vector3 p = t.position;
            float groundY = terrain.SampleHeight(p) + terrain.transform.position.y;
            p.y = isBeastCenterPivot ? groundY + 0.95f * t.localScale.y : groundY;
            t.position = p;
        }

        private int GetPlayerHighestRealm()
        {
            var ctx = GameRuntimeContext.Instance;
            return ctx != null ? ctx.StateStore.Snapshot.GetMaxRealmLevel() : 0;
        }

        public void HealPlayer(float amount)
        {
            if (_combatSystem != null && _playerActor != null)
            {
                _combatSystem.HealActor(_playerActor.Id, amount);
            }
        }

        public void RegisterDynamicBeast(EntityActorTag beastActor)
        {
            if (beastActor == null || _combatSystem == null || _enemyAiSystem == null) return;
            var ctx = GameRuntimeContext.Instance;
            if (!beastActor.Id.IsValid && ctx != null) beastActor.AssignEntityId(ctx.AllocateEntityId());
            if (!beastActor.Id.IsValid) return;

            _actorTransforms[beastActor.Id] = beastActor.transform;
            _actorTags[beastActor.Id] = beastActor;
            var driver = beastActor.GetComponent<HitboxDriver>();
            if (driver != null) _hitboxDrivers[beastActor.Id] = driver;

            var renderer = beastActor.GetComponentInChildren<Renderer>();
            if (renderer != null) _actorRenderers[beastActor.Id] = renderer;

            _enemyIds.Add(beastActor.Id);
            _allCombatActorIds.Add(beastActor.Id);
            int realm = Mathf.Max(1, beastActor.RealmLevel);
            float enemyHp = 120f + realm * 45f;
            _actorRealms[beastActor.Id] = realm;
            _actorMaxHealth[beastActor.Id] = enemyHp;
            _actorCultivationExp[beastActor.Id] = 0f;

            string affKey = $"beast_{beastActor.Id.Value}";
            bool isFriendlyHighIq = beastActor.IntelligenceTier == BeastIntelligenceTier.HighIntelligence
                                    && beastActor.Disposition == DispositionAlignment.Friendly;
            if (ctx != null)
            {
                int initialAff = isFriendlyHighIq ? 60 : -20;
                ctx.StateStore.SetNpcAffinity(affKey, initialAff);
                ctx.StateStore.SetPairAffinity(beastActor.Id, _playerActor != null ? _playerActor.Id : EntityId.Invalid, initialAff);
                InitializePairAffinitiesForNewActor(beastActor);
            }

            _combatSystem.RegisterActor(
                beastActor.Id,
                maxHealth: enemyHp,
                maxQi: 100f + realm * 15f,
                defense: ModifierPipeline.ComputeRealmDefense(realm),
                realmLevel: realm,
                attackPower: ModifierPipeline.ComputeRealmAttackPower(realm));
            _enemyAiSystem.RegisterEnemy(
                beastActor.Id,
                aggroRadius: 15f,
                attackRange: 2.4f,
                moveSpeed: 3.6f,
                attackInterval: 2.1f,
                affinityKey: affKey,
                intelligenceTier: beastActor.IntelligenceTier,
                disposition: beastActor.Disposition);
        }

        public void RegisterDynamicNpc(EntityActorTag npcActor)
        {
            if (npcActor == null || _combatSystem == null || _npcFactionAi == null) return;
            var ctx = GameRuntimeContext.Instance;
            if (!npcActor.Id.IsValid && ctx != null) npcActor.AssignEntityId(ctx.AllocateEntityId());
            if (!npcActor.Id.IsValid) return;

            _actorTransforms[npcActor.Id] = npcActor.transform;
            _actorTags[npcActor.Id] = npcActor;
            var driver = npcActor.GetComponent<HitboxDriver>();
            if (driver != null) _hitboxDrivers[npcActor.Id] = driver;

            var renderer = npcActor.GetComponentInChildren<Renderer>();
            if (renderer != null) _actorRenderers[npcActor.Id] = renderer;

            _npcIds.Add(npcActor.Id);
            _allCombatActorIds.Add(npcActor.Id);
            int realm = Mathf.Max(1, npcActor.RealmLevel);
            float npcHp = 180f + realm * 55f;
            _actorRealms[npcActor.Id] = realm;
            _actorMaxHealth[npcActor.Id] = npcHp;
            _actorCultivationExp[npcActor.Id] = 0f;

            if (ctx != null)
            {
                if (npcActor.Disposition == DispositionAlignment.Malicious && !string.IsNullOrEmpty(npcActor.NpcKey))
                {
                    ctx.StateStore.SetNpcAffinity(npcActor.NpcKey, -55);
                }
                InitializePairAffinitiesForNewActor(npcActor);
            }

            _combatSystem.RegisterActor(
                npcActor.Id,
                maxHealth: npcHp,
                maxQi: 100f + realm * 20f,
                defense: ModifierPipeline.ComputeRealmDefense(realm),
                realmLevel: realm,
                attackPower: ModifierPipeline.ComputeRealmAttackPower(realm),
                isNonLethalNpc: npcActor.Disposition != DispositionAlignment.Malicious);
            _npcFactionAi.RegisterNpc(
                npcActor.Id,
                npcActor.NpcKey,
                isLiuShen: false,
                disposition: npcActor.Disposition);
        }

        public bool TryInteractWithFriendlyBeast(EntityId beastId, string beastName)
        {
            return _enemyAiSystem != null && _enemyAiSystem.InteractWithFriendlyBeast(beastId, beastName);
        }

        public void UnregisterDynamicBeast(EntityId id)
        {
            if (!id.IsValid) return;
            _enemyIds.Remove(id);
            _allCombatActorIds.Remove(id);
            _actorTransforms.Remove(id);
            _hitboxDrivers.Remove(id);
            _actorRenderers.Remove(id);
            _actorRealms.Remove(id);
            _actorMaxHealth.Remove(id);
            _combatSystem?.UnregisterActor(id);
        }

        public void OnPlayerDodgeRequested(DodgeIntent intent)
        {
            if (_playerMotor == null) return;
            if (_combatSystem == null || _combatSystem.TryDodgeCancel(_playerActor.Id))
            {
                _playerMotor.TriggerDodge(intent);
            }
        }

        private void RegisterSceneActors()
        {
            var ctx = GameRuntimeContext.Instance;
            var actors = FindObjectsByType<EntityActorTag>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < actors.Length; i++)
            {
                var actor = actors[i];
                if (actor == null) continue;
                if (!actor.Id.IsValid && ctx != null) actor.AssignEntityId(ctx.AllocateEntityId());
                if (!actor.Id.IsValid) continue;

                _actorTransforms[actor.Id] = actor.transform;
                _actorTags[actor.Id] = actor;
                var driver = actor.GetComponent<HitboxDriver>();
                if (driver != null) _hitboxDrivers[actor.Id] = driver;

                var renderer = actor.GetComponentInChildren<Renderer>();
                if (renderer != null) _actorRenderers[actor.Id] = renderer;

                if (actor.Role == ActorRole.Player)
                {
                    _playerActor = actor;
                    _playerMotor = actor.GetComponent<CharacterMotor>();
                    _allCombatActorIds.Add(actor.Id);
                    _actorRealms[actor.Id] = 0;
                    _actorMaxHealth[actor.Id] = 200f;
                    _combatSystem.RegisterActor(
                        actor.Id,
                        maxHealth: 200f,
                        maxQi: 100f,
                        defense: ModifierPipeline.ComputeRealmDefense(0),
                        realmLevel: 0,
                        attackPower: ModifierPipeline.ComputeRealmAttackPower(0));
                    _enemyAiSystem.SetPlayerId(actor.Id);
                    _npcFactionAi.SetPlayerId(actor.Id);
                    if (ctx != null && !ctx.StateStore.Snapshot.HasKarmaFlag("starter_rescue_leaf_granted"))
                    {
                        ctx.StateStore.AddItemCount(NpcTradeCatalog.LiuShenLeafItemId, 1);
                        ctx.StateStore.AddKarmaFlag("starter_rescue_leaf_granted");
                    }
                }
                else if (actor.Role == ActorRole.Npc || actor.Role == ActorRole.LiuShen)
                {
                    _npcIds.Add(actor.Id);
                    _allCombatActorIds.Add(actor.Id);
                    int realm = Mathf.Max(1, actor.RealmLevel);
                    float npcHp = 200f + realm * 65f;
                    _actorRealms[actor.Id] = realm;
                    _actorMaxHealth[actor.Id] = npcHp;
                    _actorCultivationExp[actor.Id] = 0f;
                    _combatSystem.RegisterActor(
                        actor.Id,
                        maxHealth: npcHp,
                        maxQi: 100f + realm * 20f,
                        defense: ModifierPipeline.ComputeRealmDefense(realm),
                        realmLevel: realm,
                        attackPower: ModifierPipeline.ComputeRealmAttackPower(realm),
                        isNonLethalNpc: actor.Disposition != DispositionAlignment.Malicious);

                    bool isLiuShen = actor.Role == ActorRole.LiuShen;
                    if (isLiuShen)
                    {
                        _npcFactionAi.SetLiuShenBarrier(actor.transform.position, 30f);
                        _npcFactionAi.SetVillageDefenseZones(Vector3.zero, new Vector3(0f, 0f, 28f), alertGatherRadius: 68f, defenseAssistRadius: 50f);
                        EnsureBarrierRingTransparent(actor.transform);
                    }
                    _npcFactionAi.RegisterNpc(actor.Id, actor.NpcKey, isLiuShen, disposition: actor.Disposition);
                }
                else
                {
                    _enemyIds.Add(actor.Id);
                    _allCombatActorIds.Add(actor.Id);
                    int realm = Mathf.Max(1, actor.RealmLevel);
                    float enemyHp = 120f + realm * 45f;
                    _actorRealms[actor.Id] = realm;
                    _actorMaxHealth[actor.Id] = enemyHp;
                    _actorCultivationExp[actor.Id] = 0f;
                    string affKey = $"beast_{actor.Id.Value}";
                    bool isFriendlyHighIq = actor.IntelligenceTier == BeastIntelligenceTier.HighIntelligence
                                            && actor.Disposition == DispositionAlignment.Friendly;
                    ctx?.StateStore.SetNpcAffinity(affKey, isFriendlyHighIq ? 60 : -20);
                    _combatSystem.RegisterActor(
                        actor.Id,
                        maxHealth: enemyHp,
                        maxQi: 100f,
                        defense: ModifierPipeline.ComputeRealmDefense(realm),
                        realmLevel: realm,
                        attackPower: ModifierPipeline.ComputeRealmAttackPower(realm));
                    _enemyAiSystem.RegisterEnemy(
                        actor.Id,
                        aggroRadius: 14f,
                        attackRange: 2.3f,
                        moveSpeed: 3.5f,
                        attackInterval: 2.2f,
                        affinityKey: affKey,
                        intelligenceTier: actor.IntelligenceTier,
                        disposition: actor.Disposition);
                }
            }

            foreach (var tag in _actorTags.Values)
            {
                InitializePairAffinitiesForNewActor(tag);
            }
        }

        private void InitializePairAffinitiesForNewActor(EntityActorTag actor)
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null || actor == null || actor.Role == ActorRole.Player) return;

            bool actorFriendlyBeast = actor.Role == ActorRole.Beast
                                      && actor.IntelligenceTier == BeastIntelligenceTier.HighIntelligence
                                      && actor.Disposition == DispositionAlignment.Friendly;
            bool actorMaliciousNpc = (actor.Role == ActorRole.Npc) && actor.Disposition == DispositionAlignment.Malicious;

            foreach (var other in _actorTags.Values)
            {
                if (other == null || other.Id == actor.Id || other.Role == ActorRole.Player) continue;

                bool otherFriendlyBeast = other.Role == ActorRole.Beast
                                          && other.IntelligenceTier == BeastIntelligenceTier.HighIntelligence
                                          && other.Disposition == DispositionAlignment.Friendly;
                bool otherMaliciousNpc = (other.Role == ActorRole.Npc) && other.Disposition == DispositionAlignment.Malicious;

                int pairAff;
                if (actor.Role == ActorRole.Beast && other.Role == ActorRole.Beast)
                {
                    // Friendly high-IQ beasts oppose malicious feral beasts; feral beasts stick together (+50)
                    pairAff = (actorFriendlyBeast != otherFriendlyBeast) ? -40 : 50;
                }
                else if ((actor.Role == ActorRole.Npc || actor.Role == ActorRole.LiuShen)
                      && (other.Role == ActorRole.Npc || other.Role == ActorRole.LiuShen))
                {
                    // Malicious NPCs are hostile to good/neutral villagers (-60), friendly to other malicious NPCs (+50)
                    pairAff = (actorMaliciousNpc == otherMaliciousNpc) ? 75 : -60;
                }
                else if (actorFriendlyBeast || otherFriendlyBeast)
                {
                    // Friendly high-IQ beasts are friendly to good/neutral NPCs (+60) and hostile to Malicious NPCs (-50)
                    bool hasMaliciousNpc = actorMaliciousNpc || otherMaliciousNpc;
                    pairAff = hasMaliciousNpc ? -50 : 60;
                }
                else if (actorMaliciousNpc || otherMaliciousNpc)
                {
                    // Malicious NPCs can ally with hostile beasts (+45) to conspire against settlements!
                    pairAff = 45;
                }
                else
                {
                    // Standard hostile beasts vs good/neutral NPCs start mutually hostile (-30)
                    pairAff = -30;
                }

                ctx.StateStore.SetPairAffinity(actor.Id, other.Id, pairAff);
                ctx.StateStore.SetPairAffinity(other.Id, actor.Id, pairAff);
            }
        }

        private bool HasAliveConspiracyCandidates()
        {
            bool hasMaliciousNpc = false;
            bool hasHostileBeast = false;
            foreach (var tag in _actorTags.Values)
            {
                if (tag == null || !tag.gameObject.activeInHierarchy || _combatSystem.GetHealth(tag.Id) <= 0f) continue;
                if (tag.Role == ActorRole.Npc && tag.Disposition == DispositionAlignment.Malicious) hasMaliciousNpc = true;
                if (tag.Role == ActorRole.Beast && tag.Disposition != DispositionAlignment.Friendly) hasHostileBeast = true;
                if (hasMaliciousNpc && hasHostileBeast) return true;
            }
            return false;
        }

        private void DesignateConspiracyParticipants()
        {
            if (_worldEventDirector == null) return;
            int npcBudget = 2;
            int beastBudget = 3;
            foreach (var tag in _actorTags.Values)
            {
                if (tag == null || !tag.gameObject.activeInHierarchy || _combatSystem.GetHealth(tag.Id) <= 0f) continue;
                if (npcBudget > 0 && tag.Role == ActorRole.Npc && tag.Disposition == DispositionAlignment.Malicious)
                {
                    _npcFactionAi?.SetConspiracyMember(tag.Id, true);
                    _worldEventDirector.RegisterConspiracyParticipant(tag.Id);
                    npcBudget--;
                }
                else if (beastBudget > 0 && tag.Role == ActorRole.Beast && tag.Disposition != DispositionAlignment.Friendly)
                {
                    _enemyAiSystem?.SetConspiracyAlly(tag.Id, true);
                    _worldEventDirector.RegisterConspiracyParticipant(tag.Id);
                    beastBudget--;
                }
            }
        }

        private void OnKarmaChoiceApplied(KarmaChoiceAppliedEvent evt)
        {
            if (!string.IsNullOrEmpty(evt.GrantedFlag) && evt.GrantedFlag.StartsWith("spar_"))
            {
                _npcFactionAi?.StartSparring(evt.NpcId, 15f);
            }
        }

        private void OnUiUseRescueTalisman(UiUseRescueTalismanRequestEvent evt)
        {
            if (_playerActor == null || _npcFactionAi == null) return;
            _npcFactionAi.TrySummonVillageRescue(_playerActor.transform.position, evt.ItemId);
        }

        private void OnUiAcceptDefenseQuest(UiAcceptDefenseQuestRequestEvent evt)
        {
            if (_npcFactionAi != null)
            {
                _npcFactionAi.IsQuestDefenseAuthorized = true;
            }
        }

        private void OnAttackExecutionRequested(AttackExecutionRequestedEvent evt)
        {
            if (_hitboxDrivers.TryGetValue(evt.AttackerId, out var driver))
            {
                var tech = evt.TechniqueId == primaryTechnique.Id ? primaryTechnique : enemyAttackTechnique;
                driver.ExecuteAttackHitbox(evt.Stats, evt.TechniqueId, evt.BaseDamage, tech, _combatSystem);
            }
        }

        private void OnFormationPlaced(FormationPlacedEvent evt)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = $"FormationField_{evt.TechniqueId}";
            go.transform.position = evt.Center + Vector3.up * 0.05f;
            Destroy(go.GetComponent<Collider>());

            var renderer = go.GetComponent<Renderer>();
            if (renderer != null && renderer.material != null)
            {
                renderer.material.color = new Color(0.85f, 0.65f, 0.2f, 0.45f);
            }

            var field = go.AddComponent<FormationFieldController>();
            field.Initialize(evt.OwnerId, evt.TechniqueId, evt.Radius, evt.Duration, tickDamage: 12f, _combatSystem);
        }

        private static void EnsureBarrierRingTransparent(Transform liuShenTransform)
        {
            if (liuShenTransform == null) return;
            var ring = liuShenTransform.Find("LiuShen_VillageBarrierRing");
            if (ring == null) return;
            var r = ring.GetComponent<Renderer>();
            if (r == null || r.material == null) return;

            var mat = r.material;
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            Color col = new Color(0.20f, 0.80f, 0.45f, 0.18f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mat.color = col;
        }

        private void OnSoulDissipated(SoulDissipatedEvent evt)
        {
            if (_playerMotor != null) _playerMotor.enabled = false;
        }

        private void OnSamsaraReset(OnSamsaraResetEvent evt)
        {
            if (_combatSystem != null && _playerActor != null)
            {
                _combatSystem.ReviveActor(_playerActor.Id);
            }
            if (_playerMotor != null) _playerMotor.enabled = true;
        }

        private void OnUiRestartRun(UiRestartRunRequestEvent evt)
        {
            if (_combatSystem != null && _playerActor != null)
            {
                _combatSystem.ReviveActor(_playerActor.Id);
            }
            for (int i = 0; i < _enemyIds.Count; i++)
            {
                _combatSystem?.ReviveActor(_enemyIds[i]);
            }
            if (_playerMotor != null) _playerMotor.enabled = true;
        }

        private void OnHitResolved(HitResolvedEvent evt)
        {
            _flashTimers[evt.TargetId] = 0.15f;
            if (_actorRenderers.TryGetValue(evt.TargetId, out var r) && r != null && r.material != null)
            {
                r.material.color = evt.Nature == DamageNature.DirectHit ? Color.red : new Color(1f, 0.6f, 0f);
            }

            // NPCs & Beasts also gain cultivation exp when fighting higher-realm targets
            if (_playerActor != null && evt.AttackerId != _playerActor.Id && _actorCultivationExp.ContainsKey(evt.AttackerId))
            {
                int atkRealm = _actorRealms.TryGetValue(evt.AttackerId, out int ar) ? ar : 1;
                int tgtRealm = _actorRealms.TryGetValue(evt.TargetId, out int tr) ? tr : 0;
                if (tgtRealm > atkRealm)
                {
                    _actorCultivationExp[evt.AttackerId] += (tgtRealm - atkRealm) * 25f;
                }
            }
        }

        private void TickNpcAndBeastCultivation()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null || _sharedCultivationPath == null || _sharedCultivationPath.Tiers == null) return;
            float dt = ctx.Clock.CombatDeltaTime;
            if (dt <= 0f) return;

            var keys = new List<EntityId>(_actorCultivationExp.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                var id = keys[i];
                if (_combatSystem.GetHealth(id) <= 0f) continue;
                if (!_actorTransforms.TryGetValue(id, out var t) || t == null || !t.gameObject.activeInHierarchy) continue;

                // Idle Beasts/NPCs cultivate slowly over time (interrupted if staggered)
                if (_combatSystem.GetState(id) == CombatState.Idle)
                {
                    _actorCultivationExp[id] += 18f * dt;
                }

                int curRealm = _actorRealms.TryGetValue(id, out int r) ? r : 1;
                if (curRealm < _sharedCultivationPath.Tiers.Count)
                {
                    float req = _sharedCultivationPath.Tiers[curRealm].RequiredCultivationExp;
                    if (_actorCultivationExp[id] >= req)
                    {
                        _actorCultivationExp[id] -= req;
                        int nextRealm = curRealm + 1;
                        _actorRealms[id] = nextRealm;
                        if (_actorTags.TryGetValue(id, out var tag) && tag != null) tag.SetRealmLevel(nextRealm);
                        _combatSystem.UpgradeActorRealmStats(id, nextRealm);
                        ctx.Bus.Publish(new ActorRealmChangedEvent { EntityId = id, NewRealmLevel = nextRealm });
                    }
                }
            }
        }

        private void UpdateHitFlashes()
        {
            if (_flashTimers.Count == 0) return;
            var keys = new List<EntityId>(_flashTimers.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                var id = keys[i];
                _flashTimers[id] -= Time.deltaTime;
                if (_flashTimers[id] <= 0f)
                {
                    _flashTimers.Remove(id);
                    if (_actorRenderers.TryGetValue(id, out var r) && r != null && r.material != null)
                    {
                        r.material.color = Color.white;
                    }
                }
            }
        }

        private int GetPlayerMastery(string techniqueId)
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return 0;
            return ctx.StateStore.Snapshot.Techniques.TryGetValue(techniqueId, out var t) ? t.MasteryLevel : 0;
        }

        private void EnsureDefaultTechniques()
        {
            if (primaryTechnique == null)
            {
                primaryTechnique = ScriptableObject.CreateInstance<TechniqueSO>();
                primaryTechnique.InitializeIdentity("tech_primary_baoshu", "太古寶術・破空");
                primaryTechnique.ConfigureForTest(
                    new TechniqueBaseParams
                    {
                        BaseDamage = 28f,
                        BaseWindup = 0.18f,
                        BaseActiveWindow = 0.18f,
                        BaseRecovery = 0.28f,
                        BaseQiCost = 10f,
                        BaseCooldown = 0.45f,
                        BaseHitboxSize = new Vector3(2.2f, 1.8f, 2.5f),
                        DamageNature = DamageNature.DirectHit
                    },
                    new MasteryScalingConfig
                    {
                        WindupReductionPerLevel = 0.004f,
                        RecoveryReductionPerLevel = 0.005f,
                        QiCostReductionPerLevel = 0.2f,
                        CooldownReductionPerLevel = 0.01f,
                        MinWindup = 0.06f,
                        MinRecovery = 0.10f,
                        MinQiCost = 2f,
                        MinCooldown = 0.2f
                    },
                    new ChargeConfig
                    {
                        SupportsCharge = true,
                        MaxChargeDuration = 2.5f,
                        OverchargeThreshold = 1.5f,
                        ActiveWindowBonusPerSec = 0.08f,
                        HitboxScaleBonusPerSec = 0.45f,
                        QiCostBonusPerSec = 8f,
                        DamageMultiplierPerSec = 0.6f,
                        OverchargeOffsetBaseRadius = 1.0f,
                        OverchargeOffsetRadiusPerSec = 1.5f,
                        CenterDistanceMinMultiplier = 0.25f,
                        CenterDistanceFalloffCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.25f)
                    });
            }

            if (formationTechnique == null)
            {
                formationTechnique = ScriptableObject.CreateInstance<TechniqueSO>();
                formationTechnique.InitializeIdentity("tech_formation_array", "九宮殺陣");
                formationTechnique.ConfigureForTest(
                    new TechniqueBaseParams
                    {
                        BaseDamage = 12f,
                        BaseWindup = 0.15f,
                        BaseActiveWindow = 5.0f,
                        BaseRecovery = 0.2f,
                        BaseQiCost = 20f,
                        BaseCooldown = 3.0f,
                        BaseHitboxSize = new Vector3(6f, 1f, 6f),
                        DamageNature = DamageNature.PeriodicField,
                        IsFormationField = true
                    },
                    new MasteryScalingConfig { MinWindup = 0.05f, MinRecovery = 0.1f, MinQiCost = 5f, MinCooldown = 1f },
                    new ChargeConfig { SupportsCharge = false, CenterDistanceMinMultiplier = 0.35f });
            }

            if (enemyAttackTechnique == null)
            {
                enemyAttackTechnique = ScriptableObject.CreateInstance<TechniqueSO>();
                enemyAttackTechnique.InitializeIdentity("tech_enemy_claw", "凶獸撲擊");
                enemyAttackTechnique.ConfigureForTest(
                    new TechniqueBaseParams
                    {
                        BaseDamage = 15f,
                        BaseWindup = 0.45f,
                        BaseActiveWindow = 0.20f,
                        BaseRecovery = 0.50f,
                        BaseQiCost = 0f,
                        BaseCooldown = 1.5f,
                        BaseHitboxSize = new Vector3(2.0f, 1.8f, 2.2f),
                        DamageNature = DamageNature.DirectHit
                    },
                    new MasteryScalingConfig(),
                    new ChargeConfig { SupportsCharge = false, CenterDistanceMinMultiplier = 0.3f });
            }
        }
    }
}
