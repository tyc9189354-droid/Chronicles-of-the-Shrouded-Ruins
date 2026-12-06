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
        private static readonly int MotionSpeedHash = Animator.StringToHash("MotionSpeed");
        private static readonly int GroundedHash = Animator.StringToHash("Grounded");
        private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
        private static readonly int FreeFallHash = Animator.StringToHash("FreeFall");
        private static readonly int IsFlyingHash = Animator.StringToHash("IsFlying");
        private static readonly int CombatStateHash = Animator.StringToHash("CombatState");

        private bool _hasSpeed, _hasMotionSpeed, _hasGrounded, _hasIsGrounded, _hasFreeFall, _hasIsFlying, _hasCombatState;
        private bool _isFlying;
        private bool _isClimbing;
        private float _planarSpeed;
        private float _climbPhase;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (actorTag == null) actorTag = GetComponent<EntityActorTag>();
            if (animator != null && animator.GetComponent<CharacterAnimationEventRelay>() == null)
            {
                animator.gameObject.AddComponent<CharacterAnimationEventRelay>();
            }
            CacheAnimatorParameters();
        }

        private void CacheAnimatorParameters()
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            foreach (var p in animator.parameters)
            {
                int h = p.nameHash;
                if (h == SpeedHash) _hasSpeed = true;
                else if (h == MotionSpeedHash) _hasMotionSpeed = true;
                else if (h == GroundedHash) _hasGrounded = true;
                else if (h == IsGroundedHash) _hasIsGrounded = true;
                else if (h == FreeFallHash) _hasFreeFall = true;
                else if (h == IsFlyingHash) _hasIsFlying = true;
                else if (h == CombatStateHash) _hasCombatState = true;
            }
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

            _isFlying = evt.IsFlying;
            _isClimbing = evt.IsClimbing;
            _planarSpeed = evt.PlanarSpeed;

            // Suppress StarterAssets InAir ("treading water") state while flying or climbing
            bool treatAsGrounded = evt.IsGrounded || evt.IsFlying || evt.IsClimbing;
            float animSpeed = (evt.IsFlying || evt.IsClimbing) ? 0f : evt.PlanarSpeed;

            if (_hasSpeed) animator.SetFloat(SpeedHash, animSpeed);
            if (_hasMotionSpeed) animator.SetFloat(MotionSpeedHash, 1f);
            if (_hasGrounded) animator.SetBool(GroundedHash, treatAsGrounded);
            if (_hasIsGrounded) animator.SetBool(IsGroundedHash, treatAsGrounded);
            if (_hasFreeFall) animator.SetBool(FreeFallHash, !treatAsGrounded);
            if (_hasIsFlying) animator.SetBool(IsFlyingHash, evt.IsFlying);
        }

        private void OnCombatStateChanged(CombatStateChangedEvent evt)
        {
            if (animator == null || actorTag == null || evt.ActorId != actorTag.Id) return;
            if (_hasCombatState) animator.SetInteger(CombatStateHash, (int)evt.NewState);
        }

        private void LateUpdate()
        {
            if (animator == null) return;

            if (_isClimbing)
            {
                if (_planarSpeed > 0.1f)
                {
                    _climbPhase += Time.deltaTime * Mathf.Clamp(_planarSpeed * 2.4f, 2f, 12f);
                }
                ApplyClimbingPose();
            }
            else if (_isFlying)
            {
                ApplyFlightPose();
            }
            else
            {
                animator.transform.localPosition = Vector3.Lerp(animator.transform.localPosition, Vector3.zero, Time.deltaTime * 12f);
                animator.transform.localRotation = Quaternion.Slerp(animator.transform.localRotation, Quaternion.identity, Time.deltaTime * 12f);
            }
        }

        private void ApplyClimbingPose()
        {
            animator.transform.localPosition = Vector3.zero;
            animator.transform.localRotation = Quaternion.Slerp(animator.transform.localRotation, Quaternion.Euler(-8f, 0f, 0f), Time.deltaTime * 10f);

            if (!animator.isHuman) return;

            float wave = Mathf.Sin(_climbPhase);
            float armReachL = -115f + wave * 28f;
            float armReachR = -115f - wave * 28f;
            float legStepL = -35f - wave * 25f;
            float legStepR = -35f + wave * 25f;

            RotateBoneOffset(HumanBodyBones.LeftUpperArm, new Vector3(armReachL, 0f, -14f));
            RotateBoneOffset(HumanBodyBones.RightUpperArm, new Vector3(armReachR, 0f, 14f));
            RotateBoneOffset(HumanBodyBones.LeftLowerArm, new Vector3(-48f, 0f, 0f));
            RotateBoneOffset(HumanBodyBones.RightLowerArm, new Vector3(-48f, 0f, 0f));
            RotateBoneOffset(HumanBodyBones.LeftUpperLeg, new Vector3(legStepL, 0f, 0f));
            RotateBoneOffset(HumanBodyBones.RightUpperLeg, new Vector3(legStepR, 0f, 0f));
            RotateBoneOffset(HumanBodyBones.LeftLowerLeg, new Vector3(52f + wave * 20f, 0f, 0f));
            RotateBoneOffset(HumanBodyBones.RightLowerLeg, new Vector3(52f - wave * 20f, 0f, 0f));
        }

        private void ApplyFlightPose()
        {
            float bob = Mathf.Sin(Time.time * 2.5f) * 0.07f;
            float forwardTilt = Mathf.Clamp(_planarSpeed * 1.4f, 0f, 22f);
            animator.transform.localPosition = new Vector3(0f, bob, 0f);
            animator.transform.localRotation = Quaternion.Slerp(animator.transform.localRotation, Quaternion.Euler(forwardTilt, 0f, 0f), Time.deltaTime * 8f);

            if (!animator.isHuman) return;

            RotateBoneOffset(HumanBodyBones.LeftUpperArm, new Vector3(18f, 0f, -22f));
            RotateBoneOffset(HumanBodyBones.RightUpperArm, new Vector3(18f, 0f, 22f));
            RotateBoneOffset(HumanBodyBones.LeftLowerArm, new Vector3(-16f, 0f, 0f));
            RotateBoneOffset(HumanBodyBones.RightLowerArm, new Vector3(-16f, 0f, 0f));
        }

        private void RotateBoneOffset(HumanBodyBones bone, Vector3 localEulerOffset)
        {
            Transform t = animator.GetBoneTransform(bone);
            if (t != null)
            {
                t.localRotation = Quaternion.Euler(localEulerOffset);
            }
        }
    }
}
