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
            Transform root = animator.transform;

            var lUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var lLowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var lHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            var rUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var rLowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var rHand = animator.GetBoneTransform(HumanBodyBones.RightHand);

            var lUpperLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var lLowerLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            var lFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            var rLowerLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            var rFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);

            // Arms reach forward & upward onto the wall, alternating with climbPhase
            AimBone(lUpperArm, lLowerArm, root.TransformDirection(new Vector3(-0.18f, 0.72f + wave * 0.35f, 0.68f)));
            AimBone(lLowerArm, lHand, root.TransformDirection(new Vector3(0.06f, 0.95f, 0.25f)));
            AimBone(rUpperArm, rLowerArm, root.TransformDirection(new Vector3(0.18f, 0.72f - wave * 0.35f, 0.68f)));
            AimBone(rLowerArm, rHand, root.TransformDirection(new Vector3(-0.06f, 0.95f, 0.25f)));

            // Legs bend knees forward toward wall & step alternately
            AimBone(lUpperLeg, lLowerLeg, root.TransformDirection(new Vector3(-0.10f, -0.35f - wave * 0.35f, 0.85f)));
            AimBone(lLowerLeg, lFoot, root.TransformDirection(new Vector3(0f, -0.92f, -0.25f)));
            AimBone(rUpperLeg, rLowerLeg, root.TransformDirection(new Vector3(0.10f, -0.35f + wave * 0.35f, 0.85f)));
            AimBone(rLowerLeg, rFoot, root.TransformDirection(new Vector3(0f, -0.92f, -0.25f)));
        }

        private void ApplyFlightPose()
        {
            float bob = Mathf.Sin(Time.time * 2.5f) * 0.07f;
            float forwardTilt = Mathf.Clamp(_planarSpeed * 1.4f, 0f, 22f);
            animator.transform.localPosition = new Vector3(0f, bob, 0f);
            animator.transform.localRotation = Quaternion.Slerp(animator.transform.localRotation, Quaternion.Euler(forwardTilt, 0f, 0f), Time.deltaTime * 8f);

            if (!animator.isHuman) return;

            Transform root = animator.transform;
            var lUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var lLowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var lHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            var rUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var rLowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var rHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var lUpperLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var lLowerLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            var rUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            var rLowerLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);

            // Calm cultivator hovering pose: arms swept slightly back & outward, legs straight down/slightly back
            AimBone(lUpperArm, lLowerArm, root.TransformDirection(new Vector3(-0.42f, -0.78f, -0.45f)));
            AimBone(lLowerArm, lHand, root.TransformDirection(new Vector3(-0.30f, -0.72f, -0.62f)));
            AimBone(rUpperArm, rLowerArm, root.TransformDirection(new Vector3(0.42f, -0.78f, -0.45f)));
            AimBone(rLowerArm, rHand, root.TransformDirection(new Vector3(0.30f, -0.72f, -0.62f)));
            AimBone(lUpperLeg, lLowerLeg, root.TransformDirection(new Vector3(-0.06f, -0.96f, -0.22f)));
            AimBone(rUpperLeg, rLowerLeg, root.TransformDirection(new Vector3(0.06f, -0.96f, -0.22f)));
        }

        private static void AimBone(Transform bone, Transform childBone, Vector3 targetWorldDir)
        {
            if (bone == null || childBone == null || targetWorldDir.sqrMagnitude < 0.0001f) return;
            Vector3 currentDir = childBone.position - bone.position;
            if (currentDir.sqrMagnitude < 0.0001f) return;
            Quaternion delta = Quaternion.FromToRotation(currentDir.normalized, targetWorldDir.normalized);
            bone.rotation = delta * bone.rotation;
        }
    }
}
