using System;
using ShroudedRuins.Core;
using ShroudedRuins.Data;

namespace ShroudedRuins.Systems
{
    /// <summary>
    /// Pure C# River of Time traversal system:
    /// - Requires minimum cultivation realm to enter.
    /// - Consumes large cultivation exp on entry and continuously while inside.
    /// - Enforces strict max stay duration (backlash on timeout).
    /// - Alters Karma (writes paradox flags & shifts NPC affinities) upon crossing eras.
    /// </summary>
    public sealed class RiverOfTimeSystem
    {
        private readonly GameClock _clock;
        private readonly EventBus _eventBus;
        private readonly GameStateStore _stateStore;

        public int MinRealmLevelRequired { get; set; } = 1;
        public float EntryExpCost { get; set; } = 80f;
        public float ExpDrainPerSecond { get; set; } = 18f;
        public float MaxStayDurationSeconds { get; set; } = 8.0f;
        public float BacklashDamage { get; set; } = 45f;

        public bool IsInRiver { get; private set; }
        public EraRealm TargetEra { get; private set; }
        public string TargetNodeId { get; private set; }
        public float RemainingStaySeconds { get; private set; }
        public int CrossingCount { get; private set; }

        public RiverOfTimeSystem(GameClock clock, EventBus eventBus, GameStateStore stateStore)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
        }

        public bool TryEnterRiver(EraRealm targetEra, string targetNodeId, ref float availableCultivationExp)
        {
            if (IsInRiver) return false;

            int maxRealm = _stateStore.Snapshot.GetMaxRealmLevel();
            if (maxRealm < MinRealmLevelRequired)
            {
                _eventBus.Publish(new RiverOfTimeRejectedEvent
                {
                    Reason = $"修為不足（需至少第 {MinRealmLevelRequired} 境，目前最高 {maxRealm} 境），無法踏入時間長河！",
                    RequiredRealmLevel = MinRealmLevelRequired,
                    CurrentMaxRealmLevel = maxRealm
                });
                return false;
            }

            if (availableCultivationExp < EntryExpCost)
            {
                _eventBus.Publish(new RiverOfTimeRejectedEvent
                {
                    Reason = $"靈力／修為儲備不足（需 {EntryExpCost:0} 修為），無法撕開時間長河！",
                    RequiredRealmLevel = MinRealmLevelRequired,
                    CurrentMaxRealmLevel = maxRealm
                });
                return false;
            }

            availableCultivationExp -= EntryExpCost;
            IsInRiver = true;
            TargetEra = targetEra;
            TargetNodeId = targetNodeId;
            RemainingStaySeconds = MaxStayDurationSeconds;

            _eventBus.Publish(new RiverOfTimeStateChangedEvent
            {
                IsInRiver = true,
                TargetEra = TargetEra,
                TargetNodeId = TargetNodeId,
                RemainingStaySeconds = RemainingStaySeconds,
                MaxStaySeconds = MaxStayDurationSeconds
            });
            return true;
        }

        public void Tick(ref float availableCultivationExp)
        {
            if (!IsInRiver) return;

            float dt = _clock.CombatDeltaTime;
            if (dt <= 0f) return;

            RemainingStaySeconds -= dt;
            availableCultivationExp = Math.Max(0f, availableCultivationExp - ExpDrainPerSecond * dt);

            if (RemainingStaySeconds <= 0f || availableCultivationExp <= 0f)
            {
                string reason = RemainingStaySeconds <= 0f
                    ? "在時間長河停留過久，遭歲月之力反噬！"
                    : "修為耗盡，被時間長河強行逐出！";

                IsInRiver = false;
                _eventBus.Publish(new RiverOfTimeBacklashEvent
                {
                    HealthPenalty = BacklashDamage,
                    Reason = reason
                });
                _eventBus.Publish(new RiverOfTimeStateChangedEvent
                {
                    IsInRiver = false,
                    TargetEra = _stateStore.Snapshot.CurrentEra,
                    TargetNodeId = _stateStore.Snapshot.CurrentNodeId,
                    RemainingStaySeconds = 0f,
                    MaxStaySeconds = MaxStayDurationSeconds
                });
            }
        }

        public bool CompleteCrossing()
        {
            if (!IsInRiver) return false;

            IsInRiver = false;
            CrossingCount++;

            string karmaFlag = $"karma_river_crossing_{CrossingCount}_{TargetEra}";
            _stateStore.AddKarmaFlag(karmaFlag);
            _stateStore.AddKarmaFlag("karma_time_paradox");

            // Crossing the River of Time subtly perturbs causal ties with era figures
            ShiftAffinity("npc_shihao", -5);
            ShiftAffinity("npc_yefan", -5);
            ShiftAffinity("npc_chufeng", -5);

            _stateStore.SetIdentity(
                _stateStore.Snapshot.OriginId,
                _stateStore.Snapshot.ConstitutionId,
                TargetEra,
                TargetNodeId,
                _stateStore.Snapshot.LifespanRemainingYears);

            _eventBus.Publish(new RiverOfTimeKarmaAlteredEvent
            {
                CrossingCount = CrossingCount,
                KarmaFlagAdded = karmaFlag,
                TargetEra = TargetEra
            });

            _eventBus.Publish(new RiverOfTimeStateChangedEvent
            {
                IsInRiver = false,
                TargetEra = TargetEra,
                TargetNodeId = TargetNodeId,
                RemainingStaySeconds = 0f,
                MaxStaySeconds = MaxStayDurationSeconds
            });

            _eventBus.Publish(new WorldNodeTravelRequestedEvent
            {
                FromNodeId = string.Empty,
                TargetNodeId = TargetNodeId,
                TargetEra = TargetEra,
                SceneName = string.Empty
            });

            return true;
        }

        private void ShiftAffinity(string npcId, int delta)
        {
            int cur = _stateStore.Snapshot.GetNpcAffinity(npcId);
            _stateStore.SetNpcAffinity(npcId, cur + delta);
        }
    }
}
