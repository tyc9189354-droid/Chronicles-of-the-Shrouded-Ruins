using System;
using ShroudedRuins.Data;
using UnityEngine;

namespace ShroudedRuins.Core
{
    /// <summary>
    /// Published when a macro world metric on the GameStateStore blackboard changes.
    /// </summary>
    public readonly struct WorldMetricChangedEvent : IGameEvent
    {
        public WorldMetricType Metric { get; init; }
        public float OldValue { get; init; }
        public float NewValue { get; init; }
    }

    /// <summary>
    /// Published before a malicious NPC + hostile beast conspiracy assault begins (Omen phase).
    /// </summary>
    public readonly struct ConspiracyOmenTriggeredEvent : IGameEvent
    {
        public string ConspiracyId { get; init; }
        public string TargetZoneName { get; init; }
        public Vector3 OmenStagingPosition { get; init; }
        public Vector3 TargetPosition { get; init; }
        public string QuestGiverNpcKey { get; init; }
        public string QuestGiverDisplayName { get; init; }
        public string OmenSummary { get; init; }
        public float OmenDurationSeconds { get; init; }
    }

    /// <summary>
    /// Published by a designated guardian NPC (e.g. LiuShen or ShiYunfeng) issuing a defense quest to the player.
    /// </summary>
    public readonly struct DefenseQuestIssuedEvent : IGameEvent
    {
        public string ConspiracyId { get; init; }
        public string QuestGiverNpcKey { get; init; }
        public string QuestGiverDisplayName { get; init; }
        public string TargetZoneName { get; init; }
        public string QuestTitle { get; init; }
        public string QuestDescription { get; init; }
    }

    /// <summary>
    /// Published when the Omen expires without disruption and the coordinated assault begins.
    /// Both NpcFactionAiSystem and EnemyAiSystem subscribe via EventBus (zero direct cross-system calls).
    /// </summary>
    public readonly struct ConspiracyAssaultStartedEvent : IGameEvent
    {
        public string ConspiracyId { get; init; }
        public string TargetZoneName { get; init; }
        public Vector3 TargetPosition { get; init; }
        public float AssaultDurationSeconds { get; init; }
    }

    /// <summary>
    /// Published when a conspiracy is disrupted in Omen, repelled during Assault, or succeeds in damaging the zone.
    /// </summary>
    public readonly struct ConspiracyResolvedEvent : IGameEvent
    {
        public string ConspiracyId { get; init; }
        public string TargetZoneName { get; init; }
        public bool Succeeded { get; init; }
        public bool DisruptedInOmen { get; init; }
        public string Summary { get; init; }
    }

    /// <summary>
    /// UI -> Engine request to accept or acknowledge the active defense quest.
    /// </summary>
    public readonly struct UiAcceptDefenseQuestRequestEvent : IGameEvent
    {
        public string ConspiracyId { get; init; }
    }

    /// <summary>
    /// Published when the player peacefully interacts with or trades with a friendly high-intelligence beast.
    /// </summary>
    public readonly struct FriendlyBeastInteractionEvent : IGameEvent
    {
        public EntityId BeastId { get; init; }
        public string BeastName { get; init; }
        public string RewardItemId { get; init; }
        public int RewardCount { get; init; }
        public string Message { get; init; }
    }

    /// <summary>
    /// UI/Input -> Engine request to consume a rescue talisman (e.g. LiuShen Leaf or Village Bone Talisman)
    /// and summon a Stone Village defender to aid the player in the wilderness.
    /// </summary>
    public readonly struct UiUseRescueTalismanRequestEvent : IGameEvent
    {
        public string ItemId { get; init; }
    }

    public readonly struct VillageRescueSummonedEvent : IGameEvent
    {
        public bool Succeeded { get; init; }
        public string ItemId { get; init; }
        public string RescuerNpcKey { get; init; }
        public string RescuerDisplayName { get; init; }
        public Vector3 SummonPosition { get; init; }
        public float DurationSeconds { get; init; }
        public string Message { get; init; }
    }

    public readonly struct VillageRescueEndedEvent : IGameEvent
    {
        public string RescuerNpcKey { get; init; }
        public string Summary { get; init; }
    }
}

namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}
