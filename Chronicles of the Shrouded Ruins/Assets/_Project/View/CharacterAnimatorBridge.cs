using ShroudedRuins.Core;
using ShroudedRuins.Engine;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.View
{
    /// <summary>
    /// Syncs Animator parameters from EventBus locomotion and combat state events.
    /// Read-only on Core/Engine; zero reference to Systems.
    /// </summary>
    public sealed class CharacterAnimatorBridge : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private EntityActorTag actorTag;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int GroundedHash = Animator.StringToHash("IsGrounded");
        private static readonly int FlyingHash = Animator.StringToHash("IsFlying");
        private static readonly int CombatStateHash = Animator.StringToHash("CombatState");

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (actorTag == null) actorTag = GetComponent<EntityActorTag>();
        }

        private void OnEnable()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return;
            ctx.Bus.Subscribe<LocomotionStateChangedEvent>(OnLocomotionChanged);
            ctx.Bus.Subscribe<CombatStateChangedEvent>(OnCombatStateChanged);
        }

        private void OnDisable()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return;
            ctx.Bus.Unsubscribe<LocomotionStateChangedEvent>(OnLocomotionChanged);
            ctx.Bus.Unsubscribe<CombatStateChangedEvent>(OnCombatStateChanged);
        }

        private void OnLocomotionChanged(LocomotionStateChangedEvent evt)
        {
            if (animator == null || actorTag == null || evt.ActorId != actorTag.Id) return;
            animator.SetFloat(SpeedHash, evt.PlanarSpeed);
            animator.SetBool(GroundedHash, evt.IsGrounded);
            animator.SetBool(FlyingHash, evt.IsFlying);
        }

        private void OnCombatStateChanged(CombatStateChangedEvent evt)
        {
            if (animator == null || actorTag == null || evt.ActorId != actorTag.Id) return;
            animator.SetInteger(CombatStateHash, (int)evt.NewState);
        }
    }
}
