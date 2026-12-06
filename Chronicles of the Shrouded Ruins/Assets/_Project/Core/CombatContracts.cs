using System;
using ShroudedRuins.Data;
using UnityEngine;

namespace ShroudedRuins.Core
{
    public struct ChargeStartIntent
    {
        public EntityId ActorId;
        public string TechniqueId;
    }

    public struct ChargeReleaseIntent
    {
        public EntityId ActorId;
    }

    public struct PlaceFormationIntent
    {
        public EntityId ActorId;
        public Vector3 TargetPosition;
        public string TechniqueId;
    }

    public struct HitReport
    {
        public EntityId AttackerId;
        public EntityId TargetId;
        public string TechniqueId;
        public ResolvedTechniqueStats ResolvedStats;
        public float BaseDamage;
        /// <summary>0 = exact center of hitbox, 1 = outer edge of hitbox.</summary>
        public float CenterDistanceRatio;
        public DamageNature Nature;
        public Vector3 HitPoint;
        public Vector3 KnockbackDirection;
    }

    public struct CombatStateChangedEvent : IGameEvent
    {
        public EntityId ActorId;
        public CombatState PreviousState;
        public CombatState NewState;
        public string TechniqueId;
    }

    public struct HitResolvedEvent : IGameEvent
    {
        public EntityId AttackerId;
        public EntityId TargetId;
        public string TechniqueId;
        public float FinalDamage;
        public DamageNature Nature;
        public bool TriggeredInterrupt;
        public Vector3 HitPoint;
        public Vector3 KnockbackDirection;
    }

    public struct EntityHealthChangedEvent : IGameEvent
    {
        public EntityId EntityId;
        public float CurrentHealth;
        public float MaxHealth;
        public float Delta;
    }

    public struct EntityDefeatedEvent : IGameEvent
    {
        public EntityId EntityId;
        public EntityId KillerId;
    }

    public struct NpcCriticallyInjuredEvent : IGameEvent
    {
        public EntityId EntityId;
        public EntityId AttackerId;
        public float CurrentHealth;
        public float MaxHealth;
    }

    public struct NpcHealingCompletedEvent : IGameEvent
    {
        public EntityId EntityId;
        public float CurrentHealth;
        public float MaxHealth;
    }

    public struct FormationPlacedEvent : IGameEvent
    {
        public EntityId OwnerId;
        public string TechniqueId;
        public Vector3 Center;
        public float Radius;
        public float Duration;
    }

    public struct ProficiencyGainedEvent : IGameEvent
    {
        public string TechniqueId;
        public int NewMasteryLevel;
    }

    public struct AttackExecutionRequestedEvent : IGameEvent
    {
        public EntityId AttackerId;
        public string TechniqueId;
        public ResolvedTechniqueStats Stats;
        public float BaseDamage;
    }
}
