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
            public float AggroRadius;
            public float AttackRange;
            public float MoveSpeed;
            public float AttackInterval;
            public float Timer;
            public AiBehaviorState State;
        }

        private readonly GameClock _clock;
        private readonly EventBus _eventBus;
        private readonly GameStateStore _stateStore;
        private readonly Dictionary<EntityId, AiAgent> _agents = new Dictionary<EntityId, AiAgent>();
        private EntityId _playerId;

        public EnemyAiSystem(GameClock clock, EventBus eventBus, GameStateStore stateStore = null)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _stateStore = stateStore;

            _eventBus.Subscribe<HitResolvedEvent>(OnHitResolved);
            _eventBus.Subscribe<EntityDefeatedEvent>(OnEntityDefeated);
        }

        public void SetPlayerId(EntityId playerId) => _playerId = playerId;

        public void Dispose()
        {
            _eventBus.Unsubscribe<HitResolvedEvent>(OnHitResolved);
            _eventBus.Unsubscribe<EntityDefeatedEvent>(OnEntityDefeated);
        }

        public void RegisterEnemy(EntityId id, float aggroRadius = 15f, float attackRange = 2.4f, float moveSpeed = 4.0f, float attackInterval = 2.0f, string affinityKey = "")
        {
            if (!id.IsValid) return;
            _agents[id] = new AiAgent
            {
                Id = id,
                AffinityKey = affinityKey,
                AggroRadius = aggroRadius,
                AttackRange = attackRange,
                MoveSpeed = moveSpeed,
                AttackInterval = attackInterval,
                State = AiBehaviorState.Idle
            };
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
            Action<EntityId, Vector3> faceTarget = null)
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

                // Select nearest hostile target (Player, other Beast, or NPC) using pairwise affinity < 0
                EntityId targetId = EntityId.Invalid;
                Vector3 targetPos = playerPosition;
                float bestDistSq = agent.AggroRadius * agent.AggroRadius;

                if (_stateStore != null && allActorIds != null && isAlive != null)
                {
                    for (int i = 0; i < allActorIds.Count; i++)
                    {
                        var candidate = allActorIds[i];
                        if (!candidate.IsValid || candidate == agent.Id || !isAlive(candidate)) continue;

                        int aff = _stateStore.Snapshot.GetPairAffinity(agent.Id, candidate);
                        if (candidate == _playerId && !string.IsNullOrEmpty(agent.AffinityKey))
                        {
                            aff = Math.Min(aff, _stateStore.Snapshot.GetNpcAffinity(agent.AffinityKey));
                        }
                        if (aff >= 0) continue;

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
                        agent.State = AiBehaviorState.Idle;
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
                            agent.State = AiBehaviorState.Idle;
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
                    moveStep?.Invoke(agent.Id, step);
                }
                else
                {
                    agent.State = AiBehaviorState.Idle;
                }
            }
        }

        private void OnHitResolved(HitResolvedEvent evt)
        {
            if (evt.TriggeredInterrupt && _agents.TryGetValue(evt.TargetId, out var agent) && agent.State != AiBehaviorState.Defeated)
            {
                agent.State = AiBehaviorState.Staggered;
                agent.Timer = 0.45f;
            }

            // Attacking a beast reduces pairwise affinity with the attacker (Player, NPC, or rival Beast)
            if (_stateStore != null && _agents.TryGetValue(evt.TargetId, out var hitBeast))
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
    }
}
