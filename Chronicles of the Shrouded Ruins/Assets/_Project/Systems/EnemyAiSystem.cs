using System;
using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Systems
{
    /// <summary>
    /// Pure C# real-time enemy & supreme boss AI state machine.
    /// Communicates with ActionCombatSystem solely via EventBus & callbacks.
    /// </summary>
    public sealed class EnemyAiSystem : IDisposable
    {
        public enum AiBehaviorState
        {
            Idle,
            Chase,
            AttackCooldown,
            Staggered,
            Defeated
        }

        private sealed class AiAgent
        {
            public EntityId Id;
            public string AffinityKey;
            public BeastIntelligenceTier IntelligenceTier;
            public DispositionAlignment Disposition;
            public bool IsConspiracyAlly;
            public float AggroRadius;
            public float AttackRange;
            public float MoveSpeed;
            public float AttackInterval;
            public float Timer;
            public float WanderTimer;
            public Vector3 WanderDir;
            public AiBehaviorState State;
        }

        private readonly GameClock _clock;
        private readonly EventBus _eventBus;
        private readonly GameStateStore _stateStore;
        private readonly Dictionary<EntityId, AiAgent> _agents = new Dictionary<EntityId, AiAgent>();
        private readonly System.Random _rng = new System.Random();
        private EntityId _playerId;
        private WorldEventPhase _conspiracyPhase = WorldEventPhase.Inactive;
        private Vector3 _omenStagingPos;
        private Vector3 _assaultTargetPos;

        public EnemyAiSystem(GameClock clock, EventBus eventBus, GameStateStore stateStore = null)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _stateStore = stateStore;

            _eventBus.Subscribe<HitResolvedEvent>(OnHitResolved);
            _eventBus.Subscribe<EntityDefeatedEvent>(OnEntityDefeated);
            _eventBus.Subscribe<ConspiracyOmenTriggeredEvent>(OnConspiracyOmen);
            _eventBus.Subscribe<ConspiracyAssaultStartedEvent>(OnConspiracyAssault);
            _eventBus.Subscribe<ConspiracyResolvedEvent>(OnConspiracyResolved);
        }

        public void SetPlayerId(EntityId playerId) => _playerId = playerId;

        public void Dispose()
        {
            _eventBus.Unsubscribe<HitResolvedEvent>(OnHitResolved);
            _eventBus.Unsubscribe<EntityDefeatedEvent>(OnEntityDefeated);
            _eventBus.Unsubscribe<ConspiracyOmenTriggeredEvent>(OnConspiracyOmen);
            _eventBus.Unsubscribe<ConspiracyAssaultStartedEvent>(OnConspiracyAssault);
            _eventBus.Unsubscribe<ConspiracyResolvedEvent>(OnConspiracyResolved);
        }

        public void RegisterEnemy(
            EntityId id,
            float aggroRadius = 15f,
            float attackRange = 2.4f,
            float moveSpeed = 4.0f,
            float attackInterval = 2.0f,
            string affinityKey = "",
            BeastIntelligenceTier intelligenceTier = BeastIntelligenceTier.Feral,
            DispositionAlignment disposition = DispositionAlignment.Malicious,
            bool isConspiracyAlly = false)
        {
            if (!id.IsValid) return;
            _agents[id] = new AiAgent
            {
                Id = id,
                AffinityKey = affinityKey,
                IntelligenceTier = intelligenceTier,
                Disposition = disposition,
                IsConspiracyAlly = isConspiracyAlly,
                AggroRadius = aggroRadius,
                AttackRange = attackRange,
                MoveSpeed = moveSpeed,
                AttackInterval = attackInterval,
                State = AiBehaviorState.Idle
            };
        }

        public void SetConspiracyAlly(EntityId id, bool isAlly)
        {
            if (_agents.TryGetValue(id, out var agent))
            {
                agent.IsConspiracyAlly = isAlly;
            }
        }

        public bool IsFriendlyHighIntelligenceBeast(EntityId id)
        {
            return _agents.TryGetValue(id, out var agent)
                   && agent.IntelligenceTier == BeastIntelligenceTier.HighIntelligence
                   && agent.Disposition == DispositionAlignment.Friendly;
        }

        public bool InteractWithFriendlyBeast(EntityId beastId, string beastName)
        {
            if (!IsFriendlyHighIntelligenceBeast(beastId)) return false;
            if (_stateStore != null)
            {
                float oldTrust = _stateStore.Snapshot.GetWorldMetric(WorldMetricType.IntelligentBeastTrust);
                float newTrust = _stateStore.ModifyWorldMetric(WorldMetricType.IntelligentBeastTrust, 4f);
                _eventBus.Publish(new WorldMetricChangedEvent
                {
                    Metric = WorldMetricType.IntelligentBeastTrust,
                    OldValue = oldTrust,
                    NewValue = newTrust
                });
                _stateStore.AddItemCount("item_essence_blood", 1);
            }
            _eventBus.Publish(new FriendlyBeastInteractionEvent
            {
                BeastId = beastId,
                BeastName = string.IsNullOrEmpty(beastName) ? "太古靈獸" : beastName,
                RewardItemId = "item_essence_blood",
                RewardCount = 1,
                Message = $"{(string.IsNullOrEmpty(beastName) ? "太古靈獸" : beastName)}對你點頭示好，贈予一份凶獸精血！"
            });
            return true;
        }

        public AiBehaviorState GetState(EntityId id) => _agents.TryGetValue(id, out var agent) ? agent.State : AiBehaviorState.Idle;

        public void Tick(
            Vector3 playerPosition,
            Func<EntityId, Vector3> getPosition,
            Action<EntityId, Vector3> moveStep,
            Action<EntityId> triggerAttack,
            Func<EntityId, bool> canFly = null,
            IReadOnlyList<EntityId> allActorIds = null,
            Func<EntityId, bool> isAlive = null,
            Action<EntityId, Vector3> faceTarget = null,
            Vector3? villageNoEntryCenter = null,
            float villageNoEntryRadius = 0f)
        {
            float dt = _clock.CombatDeltaTime;
            if (dt <= 0f) return;

            foreach (var agent in _agents.Values)
            {
                if (agent.State == AiBehaviorState.Defeated) continue;

                if (agent.State == AiBehaviorState.Staggered || agent.State == AiBehaviorState.AttackCooldown)
                {
                    agent.Timer -= dt;
                    if (agent.Timer <= 0f)
                    {
                        agent.State = AiBehaviorState.Idle;
                    }
                    continue;
                }

                Vector3 myPos = getPosition(agent.Id);
                bool flightAllowed = canFly != null && canFly(agent.Id);

                // Select nearest hostile non-beast target (Player or NPC) using pairwise affinity < 0
                EntityId targetId = EntityId.Invalid;
                Vector3 targetPos = playerPosition;
                float bestDistSq = agent.AggroRadius * agent.AggroRadius;

                if (_stateStore != null && allActorIds != null && isAlive != null)
                {
                    bool isFriendlyHighIq = agent.IntelligenceTier == BeastIntelligenceTier.HighIntelligence
                                            && agent.Disposition == DispositionAlignment.Friendly;

                    for (int i = 0; i < allActorIds.Count; i++)
                    {
                        var candidate = allActorIds[i];
                        if (!candidate.IsValid || candidate == agent.Id || !isAlive(candidate)) continue;

                        if (isFriendlyHighIq)
                        {
                            // Friendly high-intelligence beasts never attack the player or friendly NPCs;
                            // they only engage malicious enemies (e.g. evil NPCs or hostile feral beasts with pair affinity < 0).
                            if (candidate == _playerId) continue;
                            int pairAff = _stateStore.Snapshot.GetPairAffinity(agent.Id, candidate);
                            if (pairAff >= 0) continue;
                        }
                        else
                        {
                            // Standard hostile beasts never attack other hostile beasts
                            if (_agents.TryGetValue(candidate, out var otherBeast) && otherBeast.Disposition != DispositionAlignment.Friendly)
                            {
                                continue;
                            }

                            int aff = _stateStore.Snapshot.GetPairAffinity(agent.Id, candidate);
                            if (candidate == _playerId && !string.IsNullOrEmpty(agent.AffinityKey))
                            {
                                aff = Math.Min(aff, _stateStore.Snapshot.GetNpcAffinity(agent.AffinityKey));
                            }
                            if (aff >= 0) continue;
                        }

                        Vector3 cPos = getPosition(candidate);
                        Vector3 diff = cPos - myPos;
                        if (!flightAllowed) diff.y = 0f;
                        float dSq = diff.sqrMagnitude;
                        if (dSq <= bestDistSq)
                        {
                            bestDistSq = dSq;
                            targetId = candidate;
                            targetPos = cPos;
                        }
                    }

                    if (!targetId.IsValid)
                    {
                        // Conspiracy staging / assault movement when no immediate target in aggro range
                        if (agent.IsConspiracyAlly && !isFriendlyHighIq &&
                            (_conspiracyPhase == WorldEventPhase.Omen || _conspiracyPhase == WorldEventPhase.ActiveAssault))
                        {
                            Vector3 goal = _conspiracyPhase == WorldEventPhase.Omen ? _omenStagingPos : _assaultTargetPos;
                            Vector3 toGoal = goal - myPos;
                            toGoal.y = 0f;
                            float goalThreshold = _conspiracyPhase == WorldEventPhase.Omen ? 8f : 4f;
                            if (toGoal.magnitude > goalThreshold)
                            {
                                agent.State = AiBehaviorState.Chase;
                                Vector3 step = toGoal.normalized * (agent.MoveSpeed * 0.85f * dt);
                                if (_conspiracyPhase == WorldEventPhase.Omen)
                                {
                                    step = ClampStepOutsideVillage(myPos, step, villageNoEntryCenter, villageNoEntryRadius);
                                }
                                if (step.sqrMagnitude > 0.000001f) moveStep?.Invoke(agent.Id, step);
                                continue;
                            }
                        }

                        PerformIdleWander(agent, myPos, dt, moveStep, villageNoEntryCenter, villageNoEntryRadius);
                        continue;
                    }
                }
                else
                {
                    if (_stateStore != null && !string.IsNullOrEmpty(agent.AffinityKey))
                    {
                        int aff = _stateStore.Snapshot.GetNpcAffinity(agent.AffinityKey);
                        if (aff >= 0)
                        {
                            PerformIdleWander(agent, myPos, dt, moveStep, villageNoEntryCenter, villageNoEntryRadius);
                            continue;
                        }
                    }
                }

                Vector3 toTarget = targetPos - myPos;
                if (!flightAllowed) toTarget.y = 0f;
                float dist = toTarget.magnitude;

                if (dist <= agent.AttackRange)
                {
                    faceTarget?.Invoke(agent.Id, toTarget);
                    agent.State = AiBehaviorState.AttackCooldown;
                    agent.Timer = agent.AttackInterval;
                    triggerAttack?.Invoke(agent.Id);
                }
                else if (dist <= agent.AggroRadius && dist > 0.01f)
                {
                    agent.State = AiBehaviorState.Chase;
                    Vector3 step = toTarget.normalized * (agent.MoveSpeed * dt);
                    bool allowVillageEntry = agent.IsConspiracyAlly && _conspiracyPhase == WorldEventPhase.ActiveAssault;
                    if (!allowVillageEntry)
                    {
                        step = ClampStepOutsideVillage(myPos, step, villageNoEntryCenter, villageNoEntryRadius);
                    }
                    if (step.sqrMagnitude > 0.000001f)
                    {
                        moveStep?.Invoke(agent.Id, step);
                    }
                }
                else
                {
                    PerformIdleWander(agent, myPos, dt, moveStep, villageNoEntryCenter, villageNoEntryRadius);
                }
            }
        }

        private void PerformIdleWander(
            AiAgent agent,
            Vector3 myPos,
            float dt,
            Action<EntityId, Vector3> moveStep,
            Vector3? villageNoEntryCenter,
            float villageNoEntryRadius)
        {
            agent.State = AiBehaviorState.Idle;
            agent.WanderTimer -= dt;
            if (agent.WanderTimer <= 0f)
            {
                agent.WanderTimer = 2.0f + (float)_rng.NextDouble() * 3.0f;
                if (_rng.NextDouble() < 0.25)
                {
                    agent.WanderDir = Vector3.zero;
                }
                else
                {
                    double angle = _rng.NextDouble() * Math.PI * 2.0;
                    agent.WanderDir = new Vector3((float)Math.Cos(angle), 0f, (float)Math.Sin(angle));
                }
            }

            if (agent.WanderDir.sqrMagnitude > 0.01f)
            {
                Vector3 step = agent.WanderDir * (agent.MoveSpeed * 0.42f * dt);
                step = ClampStepOutsideVillage(myPos, step, villageNoEntryCenter, villageNoEntryRadius);
                if (step.sqrMagnitude > 0.000001f)
                {
                    moveStep?.Invoke(agent.Id, step);
                }
                else
                {
                    // Steer away from village if blocked
                    agent.WanderDir = -agent.WanderDir;
                }
            }
        }

        private static Vector3 ClampStepOutsideVillage(Vector3 myPos, Vector3 step, Vector3? centerOpt, float radius)
        {
            if (!centerOpt.HasValue || radius <= 0f) return step;
            Vector3 c = centerOpt.Value;
            Vector2 nextXZ = new Vector2(myPos.x + step.x - c.x, myPos.z + step.z - c.z);
            float dist = nextXZ.magnitude;
            if (dist < radius)
            {
                Vector2 dirOut = dist > 0.001f ? nextXZ / dist : new Vector2(0f, 1f);
                Vector2 targetXZ = new Vector2(c.x, c.z) + dirOut * radius;
                return new Vector3(targetXZ.x - myPos.x, step.y, targetXZ.y - myPos.z);
            }
            return step;
        }

        private void OnHitResolved(HitResolvedEvent evt)
        {
            if (evt.TriggeredInterrupt && _agents.TryGetValue(evt.TargetId, out var agent) && agent.State != AiBehaviorState.Defeated)
            {
                agent.State = AiBehaviorState.Staggered;
                agent.Timer = 0.45f;
            }

            // Attacking a beast reduces pairwise affinity with non-beast attackers (Player or NPC)
            if (_stateStore != null && _agents.TryGetValue(evt.TargetId, out var hitBeast) && !_agents.ContainsKey(evt.AttackerId))
            {
                _stateStore.ModifyPairAffinity(evt.TargetId, evt.AttackerId, -25);
                if (evt.AttackerId == _playerId && !string.IsNullOrEmpty(hitBeast.AffinityKey))
                {
                    int cur = _stateStore.Snapshot.GetNpcAffinity(hitBeast.AffinityKey);
                    _stateStore.SetNpcAffinity(hitBeast.AffinityKey, cur - 25);
                }
            }
        }

        private void OnEntityDefeated(EntityDefeatedEvent evt)
        {
            if (_agents.TryGetValue(evt.EntityId, out var agent))
            {
                agent.State = AiBehaviorState.Defeated;
            }
        }

        private void OnConspiracyOmen(ConspiracyOmenTriggeredEvent evt)
        {
            _conspiracyPhase = WorldEventPhase.Omen;
            _omenStagingPos = evt.OmenStagingPosition;
            _assaultTargetPos = evt.TargetPosition;
        }

        private void OnConspiracyAssault(ConspiracyAssaultStartedEvent evt)
        {
            _conspiracyPhase = WorldEventPhase.ActiveAssault;
            _assaultTargetPos = evt.TargetPosition;
        }

        private void OnConspiracyResolved(ConspiracyResolvedEvent evt)
        {
            _conspiracyPhase = WorldEventPhase.Inactive;
            foreach (var agent in _agents.Values)
            {
                agent.IsConspiracyAlly = false;
            }
        }
    }
}
