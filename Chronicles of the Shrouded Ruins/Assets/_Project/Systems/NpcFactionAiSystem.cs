using System;
using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Systems
{
    public enum NpcRecoveryState
    {
        None = 0,
        RetreatingToVillage = 1,
        HealingInVillage = 2
    }

    /// <summary>
    /// Pure C# NPC Faction & Liu Shen Barrier AI:
    /// - Liu Shen immediately attacks any Beast entering Stone Village protective barrier.
    /// - NPCs with affinity >= 60 defend the player against Beasts and hostile NPCs.
    /// - NPCs with affinity < 0 attack the player; < -40 probabilistically rally nearby NPCs (< 40 affinity).
    /// - Combat between player and NPCs (outside sparring) reduces affinity.
    /// </summary>
    public sealed class NpcFactionAiSystem : IDisposable
    {
        private sealed class NpcAgent
        {
            public EntityId Id;
            public string NpcKey;
            public bool IsLiuShen;
            public DispositionAlignment Disposition;
            public bool IsConspiracyMember;
            public float AggroRadius;
            public float AttackRange;
            public float MoveSpeed;
            public float AttackInterval;
            public float Timer;
            public bool IsStaggered;
            public bool IsDefeated;
            public bool IsHostileToPlayer;
            public bool IsRallied;
            public float SparringRemaining;
            public NpcRecoveryState RecoveryState;
            public float HealTimer;
            public float MaxHealthCached = 200f;
            public float RescueRemaining;
            public bool NeedsRescueTeleport;
            public Vector3 RescueTeleportPos;
        }

        private readonly GameClock _clock;
        private readonly EventBus _eventBus;
        private readonly GameStateStore _stateStore;
        private readonly System.Random _rng;
        private readonly Dictionary<EntityId, NpcAgent> _npcs = new Dictionary<EntityId, NpcAgent>();

        private EntityId _playerId;
        private Vector3 _barrierCenter;
        private float _barrierRadius = 30f;
        private Vector3 _villageCenter = Vector3.zero;
        private Vector3 _villageGatePos = new Vector3(0f, 0f, 28f);
        private float _villageAlertGatherRadius = 68f;
        private float _villageDefenseAssistRadius = 50f;
        private float _villageHealRadius = 14f;
        private WorldEventPhase _conspiracyPhase = WorldEventPhase.Inactive;
        private Vector3 _omenStagingPos;
        private Vector3 _assaultTargetPos;

        public float RallyChance { get; set; } = 0.60f;
        public float RallyRadius { get; set; } = 28f;
        public float HealDurationSeconds { get; set; } = 10f;
        public float VillageDefenseLeashRadius { get; set; } = 32f;
        public float RescueDurationSeconds { get; set; } = 25f;
        public bool IsQuestDefenseAuthorized { get; set; }

        public NpcFactionAiSystem(GameClock clock, EventBus eventBus, GameStateStore stateStore, int? seed = null)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
            _rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();

            _eventBus.Subscribe<HitResolvedEvent>(OnHitResolved);
            _eventBus.Subscribe<EntityDefeatedEvent>(OnEntityDefeated);
            _eventBus.Subscribe<NpcCriticallyInjuredEvent>(OnNpcCriticallyInjured);
            _eventBus.Subscribe<ConspiracyOmenTriggeredEvent>(OnConspiracyOmen);
            _eventBus.Subscribe<ConspiracyAssaultStartedEvent>(OnConspiracyAssault);
            _eventBus.Subscribe<ConspiracyResolvedEvent>(OnConspiracyResolved);
        }

        public void Dispose()
        {
            _eventBus.Unsubscribe<HitResolvedEvent>(OnHitResolved);
            _eventBus.Unsubscribe<EntityDefeatedEvent>(OnEntityDefeated);
            _eventBus.Unsubscribe<NpcCriticallyInjuredEvent>(OnNpcCriticallyInjured);
            _eventBus.Unsubscribe<ConspiracyOmenTriggeredEvent>(OnConspiracyOmen);
            _eventBus.Unsubscribe<ConspiracyAssaultStartedEvent>(OnConspiracyAssault);
            _eventBus.Unsubscribe<ConspiracyResolvedEvent>(OnConspiracyResolved);
        }

        public void SetPlayerId(EntityId playerId) => _playerId = playerId;

        public void SetLiuShenBarrier(Vector3 center, float radius)
        {
            _barrierCenter = center;
            _barrierRadius = Math.Max(1f, radius);
        }

        public void SetVillageDefenseZones(Vector3 villageCenter, Vector3 gatePos, float alertGatherRadius = 68f, float defenseAssistRadius = 50f)
        {
            _villageCenter = villageCenter;
            _villageGatePos = gatePos;
            _villageAlertGatherRadius = alertGatherRadius;
            _villageDefenseAssistRadius = defenseAssistRadius;
        }

        public void RegisterNpc(
            EntityId id,
            string npcKey,
            bool isLiuShen,
            float aggroRadius = 15f,
            float attackRange = 2.6f,
            float moveSpeed = 4.2f,
            float attackInterval = 1.6f,
            DispositionAlignment disposition = DispositionAlignment.Neutral,
            bool isConspiracyMember = false)
        {
            if (!id.IsValid) return;
            if (disposition == DispositionAlignment.Malicious && !string.IsNullOrEmpty(npcKey) && _stateStore.Snapshot.GetNpcAffinity(npcKey) >= 0)
            {
                _stateStore.SetNpcAffinity(npcKey, -55);
            }
            _npcs[id] = new NpcAgent
            {
                Id = id,
                NpcKey = npcKey,
                IsLiuShen = isLiuShen,
                Disposition = disposition,
                IsConspiracyMember = isConspiracyMember,
                AggroRadius = aggroRadius,
                AttackRange = isLiuShen ? _barrierRadius : attackRange,
                MoveSpeed = isLiuShen ? 0f : moveSpeed,
                AttackInterval = isLiuShen ? 0.9f : attackInterval,
                IsHostileToPlayer = disposition == DispositionAlignment.Malicious
            };
        }

        public void SetConspiracyMember(EntityId id, bool isMember)
        {
            if (_npcs.TryGetValue(id, out var npc))
            {
                npc.IsConspiracyMember = isMember;
            }
        }

        public void StartSparring(string npcKey, float duration = 15f)
        {
            foreach (var npc in _npcs.Values)
            {
                if (npc.NpcKey == npcKey)
                {
                    npc.SparringRemaining = duration;
                    break;
                }
            }
        }

        public bool IsNpcHostileToPlayer(EntityId id) => _npcs.TryGetValue(id, out var npc) && npc.IsHostileToPlayer;
        public NpcRecoveryState GetRecoveryState(EntityId id) => _npcs.TryGetValue(id, out var npc) ? npc.RecoveryState : NpcRecoveryState.None;
        public bool IsNpcOnRescueDuty(EntityId id) => _npcs.TryGetValue(id, out var npc) && npc.RescueRemaining > 0f;

        public static bool IsStoneVillageDefenderKey(string npcKey)
        {
            if (string.IsNullOrEmpty(npcKey)) return false;
            return npcKey == "npc_shiyunfeng" ||
                   npcKey == "npc_shilinhu" ||
                   npcKey == "npc_shihao" ||
                   npcKey == "npc_ermeng" ||
                   npcKey == "npc_shifeijiao";
        }

        public bool TrySummonVillageRescue(Vector3 playerPos, string itemId = "")
        {
            string resolvedItem = itemId;
            if (string.IsNullOrEmpty(resolvedItem))
            {
                if (_stateStore.Snapshot.GetItemCount("item_liushen_leaf") > 0) resolvedItem = "item_liushen_leaf";
                else if (_stateStore.Snapshot.GetItemCount("item_village_bone_talisman") > 0) resolvedItem = "item_village_bone_talisman";
            }

            if (string.IsNullOrEmpty(resolvedItem) || _stateStore.Snapshot.GetItemCount(resolvedItem) <= 0)
            {
                _eventBus.Publish(new VillageRescueSummonedEvent
                {
                    Succeeded = false,
                    ItemId = resolvedItem ?? string.Empty,
                    Message = "沒有可用的石村救場信物（柳神枝葉／石村骨符）！"
                });
                return false;
            }

            // Pick an available Stone Village warrior (prefer ShiLinhu or ShiHao)
            NpcAgent chosen = null;
            foreach (var npc in _npcs.Values)
            {
                if (npc.IsLiuShen || npc.IsDefeated || npc.IsHostileToPlayer || npc.RecoveryState != NpcRecoveryState.None || npc.RescueRemaining > 0f) continue;
                if (!IsStoneVillageDefenderKey(npc.NpcKey)) continue;
                if (npc.NpcKey == "npc_shilinhu" || npc.NpcKey == "npc_shihao")
                {
                    chosen = npc;
                    break;
                }
                if (chosen == null) chosen = npc;
            }

            if (chosen == null)
            {
                _eventBus.Publish(new VillageRescueSummonedEvent
                {
                    Succeeded = false,
                    ItemId = resolvedItem,
                    Message = "石村眾人目前皆在療傷或已出動，暫時無法支援！"
                });
                return false;
            }

            _stateStore.AddItemCount(resolvedItem, -1);
            chosen.RescueRemaining = RescueDurationSeconds;
            chosen.NeedsRescueTeleport = true;
            chosen.RescueTeleportPos = playerPos + new Vector3(2.2f, 0f, 2.2f);

            string displayName = chosen.NpcKey switch
            {
                "npc_shilinhu" => "狩獵隊長・石林虎",
                "npc_shihao" => "少年石昊（小不點）",
                "npc_shiyunfeng" => "老族長・石雲峰",
                _ => "石村戰士"
            };

            _eventBus.Publish(new VillageRescueSummonedEvent
            {
                Succeeded = true,
                ItemId = resolvedItem,
                RescuerNpcKey = chosen.NpcKey,
                RescuerDisplayName = displayName,
                SummonPosition = chosen.RescueTeleportPos,
                DurationSeconds = RescueDurationSeconds,
                Message = $"信物碎裂生輝！{displayName}破空而至救場（持續 {RescueDurationSeconds:0} 秒）！"
            });
            return true;
        }

        public void Tick(
            Vector3 playerPos,
            IReadOnlyList<EntityId> beastIds,
            Func<EntityId, bool> isAlive,
            Func<EntityId, Vector3> getPosition,
            Action<EntityId, Vector3> moveStep,
            Action<EntityId, EntityId> triggerAttackOnTarget,
            Action<EntityId, float> healStep = null,
            Func<EntityId, float> getHealth = null,
            Func<EntityId, float> getMaxHealth = null,
            Action<EntityId, Vector3> teleportStep = null)
        {
            float dt = _clock.CombatDeltaTime;
            if (dt <= 0f) return;

            // 1. Update hostility & rally (< -40 rallies nearby < 40 NPCs)
            foreach (var npc in _npcs.Values)
            {
                if (npc.IsDefeated) continue;
                if (npc.SparringRemaining > 0f) npc.SparringRemaining = Math.Max(0f, npc.SparringRemaining - dt);

                int affinity = _stateStore.Snapshot.GetNpcAffinity(npc.NpcKey);
                npc.IsHostileToPlayer = affinity < 0 || npc.IsRallied;

                if (affinity < -40 && !npc.IsLiuShen)
                {
                    Vector3 myPos = getPosition(npc.Id);

                if (npc.NeedsRescueTeleport)
                {
                    npc.NeedsRescueTeleport = false;
                    teleportStep?.Invoke(npc.Id, npc.RescueTeleportPos);
                    myPos = npc.RescueTeleportPos;
                }

                if (npc.RescueRemaining > 0f)
                {
                    npc.RescueRemaining = Math.Max(0f, npc.RescueRemaining - dt);
                    if (npc.RescueRemaining <= 0f)
                    {
                        _eventBus.Publish(new VillageRescueEndedEvent
                        {
                            RescuerNpcKey = npc.NpcKey,
                            Summary = "石村援軍救場時限已到，撤回石村防區駐守。"
                        });
                    }
                }

                // Non-lethal normal NPCs at 1 HP retreat back to the village and heal over time
                if (npc.RecoveryState == NpcRecoveryState.RetreatingToVillage)
                {
                    Vector3 toVillage = _villageCenter - myPos;
                    toVillage.y = 0f;
                    if (toVillage.magnitude <= _villageHealRadius || npc.IsLiuShen)
                    {
                        npc.RecoveryState = NpcRecoveryState.HealingInVillage;
                        npc.HealTimer = Math.Max(0.5f, HealDurationSeconds);
                    }
                    else if (toVillage.sqrMagnitude > 0.001f)
                    {
                        moveStep?.Invoke(npc.Id, toVillage.normalized * (npc.MoveSpeed * dt));
                    }
                    continue;
                }

                if (npc.RecoveryState == NpcRecoveryState.HealingInVillage)
                {
                    npc.HealTimer -= dt;
                    float maxHp = getMaxHealth != null ? getMaxHealth(npc.Id) : npc.MaxHealthCached;
                    float healRate = maxHp / Math.Max(0.5f, HealDurationSeconds);
                    healStep?.Invoke(npc.Id, healRate * dt);

                    bool isFull = getHealth != null && getMaxHealth != null && getHealth(npc.Id) >= maxHp * 0.999f;
                    if (npc.HealTimer <= 0f || isFull)
                    {
                        if (getHealth != null && getMaxHealth != null && getHealth(npc.Id) < maxHp)
                        {
                            healStep?.Invoke(npc.Id, maxHp - getHealth(npc.Id));
                        }
                        npc.RecoveryState = NpcRecoveryState.None;
                        npc.HealTimer = 0f;
                        _eventBus.Publish(new NpcHealingCompletedEvent
                        {
                            EntityId = npc.Id,
                            CurrentHealth = maxHp,
                            MaxHealth = maxHp
                        });
                    }
                    continue;
                }
                    foreach (var other in _npcs.Values)
                    {
                        if (other.Id == npc.Id || other.IsDefeated || other.IsLiuShen || other.IsRallied) continue;
                        int otherAff = _stateStore.Snapshot.GetNpcAffinity(other.NpcKey);
                        if (otherAff < 40 && Vector3.Distance(myPos, getPosition(other.Id)) <= RallyRadius)
                        {
                            if (_rng.NextDouble() < RallyChance * dt)
                            {
                                other.IsRallied = true;
                                other.IsHostileToPlayer = true;
                            }
                        }
                    }
                }
            }

            // Pre-check nearest beast approaching Stone Village for gate gathering & defense assist
            EntityId villageAlertBeast = FindNearestBeastInRadius(_villageCenter, _villageAlertGatherRadius, beastIds, isAlive, getPosition);
            bool beastsNearVillageGate = villageAlertBeast.IsValid;
            bool beastsInAssistRange = beastsNearVillageGate &&
                Vector2.Distance(
                    new Vector2(getPosition(villageAlertBeast).x, getPosition(villageAlertBeast).z),
                    new Vector2(_villageCenter.x, _villageCenter.z)) <= _villageDefenseAssistRadius;
            int gateSlotIndex = 0;

            // 2. Run behavior per NPC
            foreach (var npc in _npcs.Values)
            {
                if (npc.IsDefeated) continue;

                if (npc.Timer > 0f)
                {
                    npc.Timer -= dt;
                    if (npc.Timer > 0f) continue;
                    npc.IsStaggered = false;
                }

                Vector3 myPos = getPosition(npc.Id);

                if (npc.NeedsRescueTeleport)
                {
                    npc.NeedsRescueTeleport = false;
                    teleportStep?.Invoke(npc.Id, npc.RescueTeleportPos);
                    myPos = npc.RescueTeleportPos;
                }

                if (npc.RescueRemaining > 0f)
                {
                    npc.RescueRemaining = Math.Max(0f, npc.RescueRemaining - dt);
                    if (npc.RescueRemaining <= 0f)
                    {
                        _eventBus.Publish(new VillageRescueEndedEvent
                        {
                            RescuerNpcKey = npc.NpcKey,
                            Summary = "石村援軍救場時限已到，撤回石村防區駐守。"
                        });
                    }
                }

                // Non-lethal normal NPCs at 1 HP retreat back to the village and heal over time
                if (npc.RecoveryState == NpcRecoveryState.RetreatingToVillage)
                {
                    Vector3 toVillage = _villageCenter - myPos;
                    toVillage.y = 0f;
                    if (toVillage.magnitude <= _villageHealRadius || npc.IsLiuShen)
                    {
                        npc.RecoveryState = NpcRecoveryState.HealingInVillage;
                        npc.HealTimer = Math.Max(0.5f, HealDurationSeconds);
                    }
                    else if (toVillage.sqrMagnitude > 0.001f)
                    {
                        moveStep?.Invoke(npc.Id, toVillage.normalized * (npc.MoveSpeed * dt));
                    }
                    continue;
                }

                if (npc.RecoveryState == NpcRecoveryState.HealingInVillage)
                {
                    npc.HealTimer -= dt;
                    float maxHp = getMaxHealth != null ? getMaxHealth(npc.Id) : npc.MaxHealthCached;
                    float healRate = maxHp / Math.Max(0.5f, HealDurationSeconds);
                    healStep?.Invoke(npc.Id, healRate * dt);

                    bool isFull = getHealth != null && getMaxHealth != null && getHealth(npc.Id) >= maxHp * 0.999f;
                    if (npc.HealTimer <= 0f || isFull)
                    {
                        if (getHealth != null && getMaxHealth != null && getHealth(npc.Id) < maxHp)
                        {
                            healStep?.Invoke(npc.Id, maxHp - getHealth(npc.Id));
                        }
                        npc.RecoveryState = NpcRecoveryState.None;
                        npc.HealTimer = 0f;
                        _eventBus.Publish(new NpcHealingCompletedEvent
                        {
                            EntityId = npc.Id,
                            CurrentHealth = maxHp,
                            MaxHealth = maxHp
                        });
                    }
                    continue;
                }

                // Liu Shen immediately attacks any hostile Beast or malicious NPC inside the protective barrier
                if (npc.IsLiuShen)
                {
                    EntityId intruder = FindNearestHostileIntruderInRadius(_barrierCenter, _barrierRadius, beastIds, isAlive, getPosition);
                    if (intruder.IsValid)
                    {
                        npc.Timer = npc.AttackInterval;
                        triggerAttackOnTarget?.Invoke(npc.Id, intruder);
                    }
                    continue;
                }

                int affinity = _stateStore.Snapshot.GetNpcAffinity(npc.NpcKey);

                // Hostile NPC attacks player or nearest friendly NPC, or marches on conspiracy target
                if (npc.IsHostileToPlayer)
                {
                    EntityId hostileTarget = FindNearestHostileTargetForMaliciousNpc(npc.Id, myPos, npc.AggroRadius, playerPos, isAlive, getPosition);
                    if (hostileTarget.IsValid)
                    {
                        Vector3 hPos = hostileTarget == _playerId ? playerPos : getPosition(hostileTarget);
                        float dist = Vector3.Distance(myPos, hPos);
                        if (dist <= npc.AttackRange)
                        {
                            npc.Timer = npc.AttackInterval;
                            triggerAttackOnTarget?.Invoke(npc.Id, hostileTarget);
                        }
                        else
                        {
                            Vector3 dir = hPos - myPos;
                            dir.y = 0f;
                            if (dir.sqrMagnitude > 0.001f) moveStep?.Invoke(npc.Id, dir.normalized * (npc.MoveSpeed * dt));
                        }
                        continue;
                    }

                    if (npc.IsConspiracyMember && (_conspiracyPhase == WorldEventPhase.Omen || _conspiracyPhase == WorldEventPhase.ActiveAssault))
                    {
                        Vector3 goal = _conspiracyPhase == WorldEventPhase.Omen ? _omenStagingPos : _assaultTargetPos;
                        Vector3 toGoal = goal - myPos;
                        toGoal.y = 0f;
                        float threshold = _conspiracyPhase == WorldEventPhase.Omen ? 6f : 3.5f;
                        if (toGoal.magnitude > threshold)
                        {
                            moveStep?.Invoke(npc.Id, toGoal.normalized * (npc.MoveSpeed * 0.85f * dt));
                        }
                    }
                    continue;
                }

                // Active Rescue Summon: exempt from village leash, fights threats near the player
                if (npc.RescueRemaining > 0f)
                {
                    EntityId rescueThreat = FindNearestThreatForAlly(myPos, Math.Max(npc.AggroRadius, 24f), beastIds, isAlive, getPosition);
                    if (rescueThreat.IsValid)
                    {
                        Vector3 threatPos = getPosition(rescueThreat);
                        float dist = Vector3.Distance(myPos, threatPos);
                        if (dist <= npc.AttackRange)
                        {
                            npc.Timer = npc.AttackInterval;
                            triggerAttackOnTarget?.Invoke(npc.Id, rescueThreat);
                        }
                        else
                        {
                            Vector3 dir = threatPos - myPos;
                            dir.y = 0f;
                            if (dir.sqrMagnitude > 0.001f) moveStep?.Invoke(npc.Id, dir.normalized * (npc.MoveSpeed * 1.25f * dt));
                        }
                    }
                    else
                    {
                        Vector3 toPlayer = (playerPos + new Vector3(2f, 0f, -2f)) - myPos;
                        toPlayer.y = 0f;
                        if (toPlayer.magnitude > 4.5f)
                        {
                            moveStep?.Invoke(npc.Id, toPlayer.normalized * (npc.MoveSpeed * dt));
                        }
                    }
                    continue;
                }

                // Stone Village Defense Leash: normal village NPCs stay inside VillageDefenseLeashRadius unless
                // there is an in-village threat, ActiveAssault, or explicit quest authorization.
                bool isVillageDefender = IsStoneVillageDefenderKey(npc.NpcKey);
                bool authorizedToDeploy = !isVillageDefender
                                          || beastsInAssistRange
                                          || _conspiracyPhase == WorldEventPhase.ActiveAssault
                                          || IsQuestDefenseAuthorized;

                if (isVillageDefender && !authorizedToDeploy)
                {
                    Vector2 offsetXZ = new Vector2(myPos.x - _villageCenter.x, myPos.z - _villageCenter.z);
                    if (offsetXZ.magnitude > VillageDefenseLeashRadius)
                    {
                        Vector3 toHome = _villageCenter - myPos;
                        toHome.y = 0f;
                        if (toHome.sqrMagnitude > 0.001f) moveStep?.Invoke(npc.Id, toHome.normalized * (npc.MoveSpeed * dt));
                        continue;
                    }
                }

                // Village defense assist: if beasts push close to Stone Village or ActiveAssault is underway, non-hostile NPCs defend
                if ((beastsInAssistRange || (_conspiracyPhase == WorldEventPhase.ActiveAssault && isVillageDefender)) && affinity >= 0)
                {
                    EntityId villageThreat = FindNearestThreatForAlly(_villageCenter, Math.Max(_villageDefenseAssistRadius, VillageDefenseLeashRadius + 18f), beastIds, isAlive, getPosition);
                    if (!villageThreat.IsValid && beastsInAssistRange) villageThreat = villageAlertBeast;
                    if (villageThreat.IsValid)
                    {
                        Vector3 threatPos = getPosition(villageThreat);
                        float dist = Vector3.Distance(myPos, threatPos);
                        if (dist <= npc.AttackRange)
                        {
                            npc.Timer = npc.AttackInterval;
                            triggerAttackOnTarget?.Invoke(npc.Id, villageThreat);
                        }
                        else
                        {
                            Vector3 dir = (threatPos - myPos);
                            dir.y = 0f;
                            if (dir.sqrMagnitude > 0.001f)
                            {
                                Vector3 step = dir.normalized * (npc.MoveSpeed * dt);
                                if (isVillageDefender && _conspiracyPhase != WorldEventPhase.ActiveAssault && !IsQuestDefenseAuthorized)
                                {
                                    step = ClampStepInsideVillage(myPos, step, _villageCenter, VillageDefenseLeashRadius);
                                }
                                if (step.sqrMagnitude > 0.000001f) moveStep?.Invoke(npc.Id, step);
                            }
                        }
                        continue;
                    }
                }

                // Friendly NPC (affinity >= 60): non-village NPCs help anywhere; village NPCs only help inside village leash unless authorized
                if (affinity >= 60)
                {
                    EntityId threat = FindNearestThreatForAlly(myPos, npc.AggroRadius, beastIds, isAlive, getPosition);
                    if (threat.IsValid)
                    {
                        Vector3 threatPos = getPosition(threat);
                        bool threatInsideVillage = Vector2.Distance(
                            new Vector2(threatPos.x, threatPos.z),
                            new Vector2(_villageCenter.x, _villageCenter.z)) <= VillageDefenseLeashRadius;

                        if (!isVillageDefender || authorizedToDeploy || threatInsideVillage)
                        {
                            float dist = Vector3.Distance(myPos, threatPos);
                            if (dist <= npc.AttackRange)
                            {
                                npc.Timer = npc.AttackInterval;
                                triggerAttackOnTarget?.Invoke(npc.Id, threat);
                            }
                            else
                            {
                                Vector3 dir = (threatPos - myPos);
                                dir.y = 0f;
                                if (dir.sqrMagnitude > 0.001f)
                                {
                                    Vector3 step = dir.normalized * (npc.MoveSpeed * dt);
                                    if (isVillageDefender && !authorizedToDeploy)
                                    {
                                        step = ClampStepInsideVillage(myPos, step, _villageCenter, VillageDefenseLeashRadius);
                                    }
                                    if (step.sqrMagnitude > 0.000001f) moveStep?.Invoke(npc.Id, step);
                                }
                            }
                            continue;
                        }
                    }
                }

                // Pairwise hostility against other NPCs or Beasts (e.g., if provoked or natural enemy)
                EntityId pairEnemy = FindNearestPairEnemy(npc.Id, myPos, npc.AggroRadius, beastIds, isAlive, getPosition);
                if (pairEnemy.IsValid)
                {
                    Vector3 ePos = getPosition(pairEnemy);
                    float dist = Vector3.Distance(myPos, ePos);
                    if (dist <= npc.AttackRange)
                    {
                        npc.Timer = npc.AttackInterval;
                        triggerAttackOnTarget?.Invoke(npc.Id, pairEnemy);
                    }
                    else
                    {
                        Vector3 dir = (ePos - myPos);
                        dir.y = 0f;
                        if (dir.sqrMagnitude > 0.001f) moveStep?.Invoke(npc.Id, dir.normalized * (npc.MoveSpeed * dt));
                    }
                    continue;
                }

                // Alert stance: when beasts approach Stone Village, villagers gather at the Stone Village Gate
                if (beastsNearVillageGate && affinity >= 0)
                {
                    float offsetX = (gateSlotIndex - 2) * 2.2f;
                    gateSlotIndex++;
                    Vector3 guardPos = _villageGatePos + new Vector3(offsetX, 0f, -2.0f);
                    Vector3 toGuard = guardPos - myPos;
                    toGuard.y = 0f;
                    if (toGuard.magnitude > 1.0f)
                    {
                        moveStep?.Invoke(npc.Id, toGuard.normalized * (npc.MoveSpeed * dt));
                    }
                }
            }
        }

        private static Vector3 ClampStepInsideVillage(Vector3 myPos, Vector3 step, Vector3 center, float radius)
        {
            if (radius <= 0f) return step;
            Vector2 nextXZ = new Vector2(myPos.x + step.x - center.x, myPos.z + step.z - center.z);
            float dist = nextXZ.magnitude;
            if (dist > radius)
            {
                Vector2 dir = dist > 0.001f ? nextXZ / dist : Vector2.zero;
                Vector2 clampedXZ = new Vector2(center.x, center.z) + dir * radius;
                return new Vector3(clampedXZ.x - myPos.x, step.y, clampedXZ.y - myPos.z);
            }
            return step;
        }

        private EntityId FindNearestHostileIntruderInRadius(Vector3 center, float radius, IReadOnlyList<EntityId> beasts, Func<EntityId, bool> isAlive, Func<EntityId, Vector3> getPos)
        {
            EntityId best = FindNearestBeastInRadius(center, radius, beasts, isAlive, getPos);
            float bestSq = best.IsValid ? (getPos(best) - center).sqrMagnitude : radius * radius;

            foreach (var other in _npcs.Values)
            {
                if (other.IsLiuShen || other.IsDefeated || !other.IsHostileToPlayer || !isAlive(other.Id)) continue;
                float dSq = (getPos(other.Id) - center).sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = other.Id;
                }
            }
            return best;
        }

        private EntityId FindNearestHostileTargetForMaliciousNpc(EntityId selfId, Vector3 origin, float radius, Vector3 playerPos, Func<EntityId, bool> isAlive, Func<EntityId, Vector3> getPos)
        {
            EntityId best = EntityId.Invalid;
            float bestSq = radius * radius;

            if (_playerId.IsValid && isAlive(_playerId))
            {
                float dSq = (playerPos - origin).sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = _playerId;
                }
            }

            foreach (var other in _npcs.Values)
            {
                if (other.Id == selfId || other.IsLiuShen || other.IsDefeated || other.IsHostileToPlayer || !isAlive(other.Id)) continue;
                float dSq = (getPos(other.Id) - origin).sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = other.Id;
                }
            }
            return best;
        }

        private EntityId FindNearestBeastInRadius(Vector3 center, float radius, IReadOnlyList<EntityId> beasts, Func<EntityId, bool> isAlive, Func<EntityId, Vector3> getPos)
        {
            if (beasts == null) return EntityId.Invalid;
            EntityId best = EntityId.Invalid;
            float bestSq = radius * radius;
            for (int i = 0; i < beasts.Count; i++)
            {
                var id = beasts[i];
                if (!id.IsValid || !isAlive(id)) continue;
                // Friendly beasts (e.g. high-intelligence beasts with positive affinity toward player) are not treated as threats
                if (_playerId.IsValid && _stateStore.Snapshot.GetPairAffinity(id, _playerId) > 0) continue;
                float dSq = (getPos(id) - center).sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = id;
                }
            }
            return best;
        }

        private EntityId FindNearestThreatForAlly(Vector3 origin, float radius, IReadOnlyList<EntityId> beasts, Func<EntityId, bool> isAlive, Func<EntityId, Vector3> getPos)
        {
            EntityId best = FindNearestBeastInRadius(origin, radius, beasts, isAlive, getPos);
            float bestSq = best.IsValid ? (getPos(best) - origin).sqrMagnitude : radius * radius;

            foreach (var other in _npcs.Values)
            {
                if (!other.IsHostileToPlayer || other.IsDefeated || !isAlive(other.Id)) continue;
                float dSq = (getPos(other.Id) - origin).sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = other.Id;
                }
            }
            return best;
        }

        private EntityId FindNearestPairEnemy(EntityId selfId, Vector3 origin, float radius, IReadOnlyList<EntityId> beasts, Func<EntityId, bool> isAlive, Func<EntityId, Vector3> getPos)
        {
            EntityId best = EntityId.Invalid;
            float bestSq = radius * radius;

            if (beasts != null)
            {
                for (int i = 0; i < beasts.Count; i++)
                {
                    var b = beasts[i];
                    if (!b.IsValid || !isAlive(b)) continue;
                    if (_stateStore.Snapshot.GetPairAffinity(selfId, b) >= 0) continue;
                    float dSq = (getPos(b) - origin).sqrMagnitude;
                    if (dSq <= bestSq) { bestSq = dSq; best = b; }
                }
            }

            foreach (var other in _npcs.Values)
            {
                if (other.Id == selfId || other.IsDefeated || !isAlive(other.Id)) continue;
                if (_stateStore.Snapshot.GetPairAffinity(selfId, other.Id) >= 0) continue;
                float dSq = (getPos(other.Id) - origin).sqrMagnitude;
                if (dSq <= bestSq) { bestSq = dSq; best = other.Id; }
            }
            return best;
        }

        private void OnHitResolved(HitResolvedEvent evt)
        {
            // Stagger NPC on DirectHit (same rule as player: No Super Armor)
            if (evt.TriggeredInterrupt && _npcs.TryGetValue(evt.TargetId, out var targetNpc) && !targetNpc.IsDefeated)
            {
                targetNpc.IsStaggered = true;
                targetNpc.Timer = 0.45f;
            }

            // Any attacker (Player, Beast, or another NPC) hitting an NPC reduces pairwise affinity
            if (_npcs.TryGetValue(evt.TargetId, out var hitNpc))
            {
                if (evt.AttackerId == _playerId)
                {
                    if (hitNpc.SparringRemaining <= 0f)
                    {
                        int cur = _stateStore.Snapshot.GetNpcAffinity(hitNpc.NpcKey);
                        _stateStore.SetNpcAffinity(hitNpc.NpcKey, cur - 15);
                        _stateStore.ModifyPairAffinity(evt.TargetId, evt.AttackerId, -15);
                    }
                }
                else if (evt.AttackerId.IsValid)
                {
                    _stateStore.ModifyPairAffinity(evt.TargetId, evt.AttackerId, -20);
                }
            }

            // NPC hits Player -> affinity drops
            if (evt.TargetId == _playerId && _npcs.TryGetValue(evt.AttackerId, out var atkNpc))
            {
                if (atkNpc.SparringRemaining <= 0f)
                {
                    int cur = _stateStore.Snapshot.GetNpcAffinity(atkNpc.NpcKey);
                    _stateStore.SetNpcAffinity(atkNpc.NpcKey, cur - 5);
                }
            }
        }

        private void OnEntityDefeated(EntityDefeatedEvent evt)
        {
            if (_npcs.TryGetValue(evt.EntityId, out var npc))
            {
                npc.IsDefeated = true;
            }
        }

        private void OnNpcCriticallyInjured(NpcCriticallyInjuredEvent evt)
        {
            if (_npcs.TryGetValue(evt.EntityId, out var npc) && !npc.IsDefeated && npc.Disposition != DispositionAlignment.Malicious)
            {
                npc.MaxHealthCached = Math.Max(1f, evt.MaxHealth);
                npc.RecoveryState = npc.IsLiuShen
                    ? NpcRecoveryState.HealingInVillage
                    : NpcRecoveryState.RetreatingToVillage;
                if (npc.RecoveryState == NpcRecoveryState.HealingInVillage)
                {
                    npc.HealTimer = Math.Max(0.5f, HealDurationSeconds);
                }
            }
        }

        private void OnConspiracyOmen(ConspiracyOmenTriggeredEvent evt)
        {
            _conspiracyPhase = WorldEventPhase.Omen;
            _omenStagingPos = evt.OmenStagingPosition;
            _assaultTargetPos = evt.TargetPosition;

            // Designated guardian NPC issues the defense quest to the player
            foreach (var npc in _npcs.Values)
            {
                if (!npc.IsDefeated && npc.NpcKey == evt.QuestGiverNpcKey)
                {
                    _eventBus.Publish(new DefenseQuestIssuedEvent
                    {
                        ConspiracyId = evt.ConspiracyId,
                        QuestGiverNpcKey = evt.QuestGiverNpcKey,
                        QuestGiverDisplayName = evt.QuestGiverDisplayName,
                        TargetZoneName = evt.TargetZoneName,
                        QuestTitle = $"抵禦合謀襲擊：{evt.TargetZoneName}",
                        QuestDescription = $"{evt.QuestGiverDisplayName}示警：{evt.OmenSummary} 請於預兆期提前瓦解密會，或死守{evt.TargetZoneName}！"
                    });
                    break;
                }
            }
        }

        private void OnConspiracyAssault(ConspiracyAssaultStartedEvent evt)
        {
            _conspiracyPhase = WorldEventPhase.ActiveAssault;
            _assaultTargetPos = evt.TargetPosition;
        }

        private void OnConspiracyResolved(ConspiracyResolvedEvent evt)
        {
            _conspiracyPhase = WorldEventPhase.Inactive;
            foreach (var npc in _npcs.Values)
            {
                npc.IsConspiracyMember = false;
            }
        }
    }
}
