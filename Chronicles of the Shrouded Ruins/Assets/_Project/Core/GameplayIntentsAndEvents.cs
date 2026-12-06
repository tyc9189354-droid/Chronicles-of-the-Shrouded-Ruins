using UnityEngine;

namespace ShroudedRuins.Core
{
    public struct MoveIntent
    {
        public Vector2 MoveInput;
        public bool SprintHeld;
        public bool AscendHeld;
        public bool DescendHeld;
    }

    public struct LookIntent
    {
        public Vector2 LookDelta;
    }

    public struct DodgeIntent
    {
        public EntityId ActorId;
        public Vector2 MoveInput;
    }

    public struct JumpIntent
    {
        public EntityId ActorId;
    }

    public struct ToggleFlightIntent
    {
        public EntityId ActorId;
    }

    public struct LockOnToggleIntent
    {
        public EntityId ActorId;
    }

    public struct LocomotionStateChangedEvent : IGameEvent
    {
        public EntityId ActorId;
        public bool IsGrounded;
        public bool IsFlying;
        public bool IsClimbing;
        public bool IsMantling;
        public bool IsDodging;
        public float PlanarSpeed;
    }
}
