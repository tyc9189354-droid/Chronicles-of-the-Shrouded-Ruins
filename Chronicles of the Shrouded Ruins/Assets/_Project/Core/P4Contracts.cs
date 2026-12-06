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

    public struct UiSaveGameRequestEvent : IGameEvent { }

    public struct UiQuitGameRequestEvent : IGameEvent { }

    public struct UiStartNewGameRequestEvent : IGameEvent { }

    public struct UiLoadGameRequestEvent : IGameEvent { }

    public struct UiApplySettingsRequestEvent : IGameEvent
    {
        public float MasterVolume;
        public float MouseSensitivityMultiplier;
    }

    public struct GameLoadedEvent : IGameEvent
    {
        public bool Success;
        public string Message;
        public EraRealm LoadedEra;
    }

    public struct GameSavedEvent : IGameEvent
    {
        public string SavePath;
        public string SavedAtText;
    }

    public struct AchievementUnlockedEvent : IGameEvent
    {
        public string AchievementId;
        public string Title;
        public string Description;
    }

    public struct UiTradeOfferRequestEvent : IGameEvent
    {
        public string NpcId;
        public string OfferId;
    }

    public struct TradeCompletedEvent : IGameEvent
    {
        public bool Succeeded;
        public string Message;
    }

    public struct WeaponEquippedEvent : IGameEvent
    {
        public EntityId ActorId;
        public string WeaponId;
        public string WeaponName;
        public float BonusDamage;
    }

    public readonly struct AchievementDefinition
    {
        public readonly string Id;
        public readonly string Title;
        public readonly string Description;

        public AchievementDefinition(string id, string title, string description)
        {
            Id = id;
            Title = title;
            Description = description;
        }
    }

    public static class AchievementCatalog
    {
        public static readonly AchievementDefinition[] All =
        {
            new AchievementDefinition("ach_first_blood", "初試鋒芒", "首次擊敗一名強敵或凶獸"),
            new AchievementDefinition("ach_breakthrough", "破境登階", "首次渡劫成功並突破境界"),
            new AchievementDefinition("ach_extreme_realm", "極境之姿", "以「衝擊極境」完成一次境界突破"),
            new AchievementDefinition("ach_river_of_time", "橫渡歲月", "踏入時間長河並成功降臨另一紀元"),
            new AchievementDefinition("ach_samsara_master", "輪迴真諦", "修成輪迴法門並完成一次轉世"),
            new AchievementDefinition("ach_karma_ally", "道友相交", "與任一原著人物好感度達到 20 以上")
        };
    }

    public struct KarmaDialogueOpenedEvent : IGameEvent
    {
        public string EventId;
        public string NpcId;
        public string NpcDisplayName;
        public string PromptText;
        public string[] ChoiceTexts;
    }
}
