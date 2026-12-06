using ShroudedRuins.Data;
using UnityEngine;

namespace ShroudedRuins.Core
{
    public struct CultivationBreakthroughEvent : IGameEvent
    {
        public CultivationPathType Path;
        public int NewRealmLevel;
        public BreakthroughMode Mode;
        public float DaoPurity;
        public float Impurities;
    }

    public struct TribulationStartedEvent : IGameEvent
    {
        public CultivationPathType Path;
        public int TargetRealmLevel;
        public int TotalWaves;
        public float DamageMultiplier;
    }

    public struct TribulationLightningTelegraphEvent : IGameEvent
    {
        public int WaveIndex;
        public Vector3 StrikePosition;
        public float Radius;
        public float WarningDuration;
        public float Damage;
    }

    public struct TribulationCompletedEvent : IGameEvent
    {
        public bool Succeeded;
        public CultivationPathType Path;
        public int TargetRealmLevel;
        public BreakthroughMode Mode;
    }

    public struct SoulDissipatedEvent : IGameEvent
    {
        public int ReincarnationCount;
    }

    public struct OnSamsaraResetEvent : IGameEvent
    {
        public int NewReincarnationCount;
        public string InheritedConstitutionId;
        public int InheritedTreasureCount;
        public int SealedTechniqueCount;
    }

    public struct TechniqueUnsealedEvent : IGameEvent
    {
        public string TechniqueId;
    }

    public struct MeditationStateChangedEvent : IGameEvent
    {
        public bool IsMeditating;
        public float Progress01;
        public CultivationPathType Path;
    }

    public struct MeditationInterruptedEvent : IGameEvent
    {
        public CultivationPathType Path;
        public bool PenaltyApplied;
        public float ExpLost;
    }

    public struct FlightRejectedEvent : IGameEvent
    {
        public EraRealm CurrentEra;
        public string Reason;
    }

    public struct MeditationCompletedEvent : IGameEvent
    {
        public CultivationPathType Path;
        public float ExpGained;
        public float EfficiencyRatio;
        public int ConsecutiveCount;
    }

    public struct CombatCultivationGainedEvent : IGameEvent
    {
        public CultivationPathType Path;
        public float ExpGained;
        public int EnemyRealmLevel;
        public int PlayerRealmLevel;
        public float CompletionRatio;
    }

    public struct ActorRealmChangedEvent : IGameEvent
    {
        public EntityId EntityId;
        public int NewRealmLevel;
    }

    public struct CultivationManualUnlockedEvent : IGameEvent
    {
        public CultivationPathType Path;
        public string ManualId;
        public string DisplayName;
    }
}
