using System;
using System.Collections.Generic;
using ShroudedRuins.Core;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Systems
{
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
        }

        private readonly GameClock _clock;
        private readonly EventBus _eventBus;
        private readonly GameStateStore _stateStore;
        private readonly System.Random _rng;
        private readonly Dictionary<EntityId, NpcAgent> _npcs = new Dictionary<EntityId, NpcAgent>();

        private EntityId _playerId;
        private Vector3 _barrierCenter;
        private float _barrierRadius = 30f;

        public float RallyChance { get; set; } = 0.60f;
        public float RallyRadius { get; set; } = 28f;

        public NpcFactionAiSystem(GameClock clock, EventBus eventBus, GameStateStore stateStore, int? seed = null)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
            _rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();

            _eventBus.Subscribe<HitResolvedEvent>(OnHitResolved);
            _eventBus.Subscribe<EntityDefeatedEvent>(OnEntityDefeated);
        }

        public void Dispose()
        {
            _eventBus.Unsubscribe<HitResolvedEvent>(OnHitResolved);
            _eventBus.Unsubscribe<EntityDefeatedEvent>(OnEntityDefeated);
        }

        public void SetPlayerId(EntityId playerId) => _playerId = playerId;

        public void SetLiuShenBarrier(Vector3 center, float radius)
        {
            _barrierCenter = center;
            _barrierRadius = Math.Max(1f, radius);
        }

        public void RegisterNpc(EntityId id, string npcKey, bool isLiuShen, float aggroRadius = 15f, float attackRange = 2.6f, float moveSpeed = 4.2f, float attackInterval = 1.6f)
        {
            if (!id.IsValid) return;
            _npcs[id] = new NpcAgent
            {
                Id = id,
                NpcKey = npcKey,
                IsLiuShen = isLiuShen,
                AggroRadius = aggroRadius,
                AttackRange = isLiuShen ? _barrierRadius : attackRange,
                MoveSpeed = isLiuShen ? 0f : moveSpeed,
                AttackInterval = isLiuShen ? 0.9f : attackInterval
            };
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

        public void Tick(
            Vector3 playerPos,
            IReadOnlyList<EntityId> beastIds,
            Func<EntityId, bool> isAlive,
            Func<EntityId, Vector3> getPosition,
            Action<EntityId, Vector3> moveStep,
            Action<EntityId, EntityId> triggerAttackOnTarget)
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

                // Liu Shen immediately attacks any Beast inside the protective barrier
                if (npc.IsLiuShen)
                {
                    EntityId intruder = FindNearestBeastInRadius(_barrierCenter, _barrierRadius, beastIds, isAlive, getPosition);
                    if (intruder.IsValid)
                    {
                        npc.Timer = npc.AttackInterval;
                        triggerAttackOnTarget?.Invoke(npc.Id, intruder);
                    }
                    continue;
                }

                int affinity = _stateStore.Snapshot.GetNpcAffinity(npc.NpcKey);

                // Hostile NPC attacks player
                if (npc.IsHostileToPlayer && _playerId.IsValid && isAlive(_playerId))
                {
                    float dist = Vector3.Distance(myPos, playerPos);
                    if (dist <= npc.AttackRange)
                    {
                        npc.Timer = npc.AttackInterval;
                        triggerAttackOnTarget?.Invoke(npc.Id, _playerId);
                    }
                    else if (dist <= npc.AggroRadius)
                    {
                        Vector3 dir = (playerPos - myPos);
                        dir.y = 0f;
                        if (dir.sqrMagnitude > 0.001f) moveStep?.Invoke(npc.Id, dir.normalized * (npc.MoveSpeed * dt));
                    }
                    continue;
                }

                // Friendly NPC (affinity >= 60) defends player against Beasts or Hostile NPCs in range
                if (affinity >= 60)
                {
                    EntityId threat = FindNearestThreatForAlly(myPos, npc.AggroRadius, beastIds, isAlive, getPosition);
                    if (threat.IsValid)
                    {
                        Vector3 threatPos = getPosition(threat);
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
                            if (dir.sqrMagnitude > 0.001f) moveStep?.Invoke(npc.Id, dir.normalized * (npc.MoveSpeed * dt));
                        }
                    }
                    continue;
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
                }
            }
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
    }
}
