using ShroudedRuins.Data;
using UnityEngine;

namespace ShroudedRuins.Core
{
    public struct KarmaChoiceAppliedEvent : IGameEvent
    {
        public string EventId;
        public string NpcId;
        public int ChoiceIndex;
        public int NewAffinity;
        public string GrantedFlag;
    }

    public struct WorldNodeTravelRequestedEvent : IGameEvent
    {
        public string FromNodeId;
        public string TargetNodeId;
        public EraRealm TargetEra;
        public string SceneName;
    }

    public struct UiTravelNodeRequestEvent : IGameEvent
    {
        public string TargetNodeId;
    }

    public struct UiKarmaChoiceRequestEvent : IGameEvent
    {
        public string EventId;
        public int ChoiceIndex;
    }

    public struct UiRestartRunRequestEvent : IGameEvent { }

    public struct KarmaDialogueOpenedEvent : IGameEvent
    {
        public string EventId;
        public string NpcId;
        public string NpcDisplayName;
        public string PromptText;
        public string[] ChoiceTexts;
    }
}
