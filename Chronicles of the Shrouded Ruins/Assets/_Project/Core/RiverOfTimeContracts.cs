using ShroudedRuins.Data;

namespace ShroudedRuins.Core
{
    public struct EnterRiverOfTimeRequestEvent : IGameEvent
    {
        public string TargetNodeId;
        public EraRealm TargetEra;
    }

    public struct CompleteRiverCrossingRequestEvent : IGameEvent { }

    public struct RiverOfTimeStateChangedEvent : IGameEvent
    {
        public bool IsInRiver;
        public EraRealm TargetEra;
        public string TargetNodeId;
        public float RemainingStaySeconds;
        public float MaxStaySeconds;
    }

    public struct RiverOfTimeRejectedEvent : IGameEvent
    {
        public string Reason;
        public int RequiredRealmLevel;
        public int CurrentMaxRealmLevel;
    }

    public struct RiverOfTimeKarmaAlteredEvent : IGameEvent
    {
        public int CrossingCount;
        public string KarmaFlagAdded;
        public EraRealm TargetEra;
    }

    public struct RiverOfTimeBacklashEvent : IGameEvent
    {
        public float HealthPenalty;
        public string Reason;
    }
}
