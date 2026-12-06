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
        private bool _isMantling;
        private float _planarSpeed;
        private CombatState _combatState;
        private GameObject _equippedWeaponGo;
        private bool _hasEquippedWeapon;
        private float _climbPhase;
        private float _mantleElapsed;
        private float _lastLocomotionEventTime = -10f;
        private Vector3 _prevWorldPos;
        private bool _hasPrevPos;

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
            ctx.Bus.Subscribe<WeaponEquippedEvent>(OnWeaponEquipped);
        }

        private void OnDisable()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return;
            ctx.Bus.Unsubscribe<LocomotionStateChangedEvent>(OnLocomotionChanged);
            ctx.Bus.Unsubscribe<CombatStateChangedEvent>(OnCombatStateChanged);
            ctx.Bus.Unsubscribe<WeaponEquippedEvent>(OnWeaponEquipped);
        }

        private void OnLocomotionChanged(LocomotionStateChangedEvent evt)
        {
            if (animator == null || actorTag == null || evt.ActorId != actorTag.Id) return;

            _isFlying = evt.IsFlying;
            _isClimbing = evt.IsClimbing;
            if (evt.IsMantling && !_isMantling) _mantleElapsed = 0f;
            _isMantling = evt.IsMantling;
            _planarSpeed = evt.PlanarSpeed;
            _lastLocomotionEventTime = Time.time;

            // Suppress StarterAssets InAir ("treading water") state while flying, climbing, or mantling
            bool treatAsGrounded = evt.IsGrounded || evt.IsFlying || evt.IsClimbing || evt.IsMantling;
            float animSpeed = (evt.IsFlying || evt.IsClimbing || evt.IsMantling) ? 0f : evt.PlanarSpeed;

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
            _combatState = evt.NewState;
            if (_hasCombatState) animator.SetInteger(CombatStateHash, (int)evt.NewState);
        }

        private void OnWeaponEquipped(WeaponEquippedEvent evt)
        {
            if (actorTag == null || evt.ActorId != actorTag.Id) return;
            _hasEquippedWeapon = !string.IsNullOrEmpty(evt.WeaponId);
            if (_equippedWeaponGo != null) Destroy(_equippedWeaponGo);
            if (!_hasEquippedWeapon || animator == null) return;

            Transform hand = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : animator.transform;
            if (hand == null) hand = animator.transform;

            _equippedWeaponGo = new GameObject($"Equipped_{evt.WeaponId}");
            _equippedWeaponGo.transform.SetParent(hand, false);
            _equippedWeaponGo.transform.localPosition = new Vector3(0f, 0.04f, 0.02f);
            _equippedWeaponGo.transform.localRotation = Quaternion.Euler(85f, 0f, 0f);
            float bladeLen = evt.WeaponId.Contains("spear") ? 1.65f : 1.15f;
            float bladeWidth = evt.WeaponId.Contains("sword") ? 0.14f : 0.10f;
            _equippedWeaponGo.AddComponent<MeshFilter>().sharedMesh = ProceduralMeshLibrary.CreateSwordBladeMesh(bladeWidth, 0.04f, bladeLen);
            var mr = _equippedWeaponGo.AddComponent<MeshRenderer>();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (lit != null)
            {
                var mat = new Material(lit);
                Color col = evt.WeaponId.Contains("kunlun") ? new Color(0.28f, 0.88f, 0.65f)
                          : (evt.WeaponId.Contains("beidou") ? new Color(0.32f, 0.65f, 0.98f) : new Color(0.92f, 0.74f, 0.30f));
                mat.color = col;
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", col * 1.4f);
                mr.sharedMaterial = mat;
            }
        }

        private void LateUpdate()
        {
            if (animator == null) return;

            // Fallback for NPCs moved directly by AI/CombatLoop without LocomotionStateChangedEvent
            if (actorTag != null && !actorTag.IsPlayer && Time.time - _lastLocomotionEventTime > 0.15f)
            {
                Vector3 curPos = transform.position;
                if (_hasPrevPos && Time.deltaTime > 0.0001f)
                {
                    Vector3 delta = curPos - _prevWorldPos;
                    delta.y = 0f;
                    float measuredSpeed = delta.magnitude / Time.deltaTime;
                    if (_hasSpeed) animator.SetFloat(SpeedHash, measuredSpeed);
                    if (_hasMotionSpeed) animator.SetFloat(MotionSpeedHash, 1f);
                    if (_hasGrounded) animator.SetBool(GroundedHash, true);
                    if (_hasIsGrounded) animator.SetBool(IsGroundedHash, true);
                    if (_hasFreeFall) animator.SetBool(FreeFallHash, false);
                }
                _prevWorldPos = curPos;
                _hasPrevPos = true;
            }

            if (_isMantling)
            {
                _mantleElapsed += Time.deltaTime;
                ApplyMantlePose();
            }
            else if (_isClimbing)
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
                if (animator.isHuman && (_combatState == CombatState.Windup || _combatState == CombatState.Active || _combatState == CombatState.Charging))
                {
                    ApplyAttackPose();
                }
            }
        }

        private void ApplyAttackPose()
        {
            Transform root = animator.transform;
            var rUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var rLowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var rHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var lUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var lLowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var lHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);

            if (_combatState == CombatState.Charging || _combatState == CombatState.Windup)
            {
                // Cock fist / weapon back
                AimBone(rUpperArm, rLowerArm, root.TransformDirection(new Vector3(0.45f, 0.15f, -0.55f)));
                AimBone(rLowerArm, rHand, root.TransformDirection(new Vector3(0.25f, 0.45f, 0.65f)));
                AimBone(lUpperArm, lLowerArm, root.TransformDirection(new Vector3(-0.35f, 0.10f, 0.55f)));
                AimBone(lLowerArm, lHand, root.TransformDirection(new Vector3(-0.15f, 0.55f, 0.45f)));
            }
            else if (_combatState == CombatState.Active)
            {
                // Forward fist punch or weapon strike
                Vector3 strikeDir = _hasEquippedWeapon
                    ? new Vector3(-0.20f, -0.15f, 0.92f)
                    : new Vector3(0.05f, 0.12f, 0.98f);
                AimBone(rUpperArm, rLowerArm, root.TransformDirection(strikeDir));
                AimBone(rLowerArm, rHand, root.TransformDirection(strikeDir));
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

        private void ApplyMantlePose()
        {
            float t = Mathf.Clamp01(_mantleElapsed / 0.38f);
            // Lean forward while vaulting over the ledge, then straighten up at the end
            float lean = Mathf.Sin(t * Mathf.PI) * 28f;
            animator.transform.localPosition = Vector3.zero;
            animator.transform.localRotation = Quaternion.Euler(lean, 0f, 0f);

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
            var lFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            var rLowerLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            var rFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);

            // Press hands down against the ledge to push body up, then relax outward
            float pushY = Mathf.Lerp(-0.75f, -0.95f, t);
            float pushZ = Mathf.Lerp(0.45f, 0.08f, t);
            AimBone(lUpperArm, lLowerArm, root.TransformDirection(new Vector3(-0.32f, pushY, pushZ)));
            AimBone(lLowerArm, lHand, root.TransformDirection(new Vector3(-0.22f, -0.92f, 0.25f)));
            AimBone(rUpperArm, rLowerArm, root.TransformDirection(new Vector3(0.32f, pushY, pushZ)));
            AimBone(rLowerArm, rHand, root.TransformDirection(new Vector3(0.22f, -0.92f, 0.25f)));

            // Tuck knees up onto the ledge first, then extend legs down to stand
            float kneeFwd = Mathf.Sin(t * Mathf.PI) * 0.90f;
            AimBone(lUpperLeg, lLowerLeg, root.TransformDirection(new Vector3(-0.10f, -0.55f, kneeFwd)));
            AimBone(lLowerLeg, lFoot, root.TransformDirection(new Vector3(0f, -0.95f, -0.20f)));
            AimBone(rUpperLeg, rLowerLeg, root.TransformDirection(new Vector3(0.10f, -0.75f, kneeFwd * 0.65f)));
            AimBone(rLowerLeg, rFoot, root.TransformDirection(new Vector3(0f, -0.95f, -0.15f)));
        }

        private void ApplyFlightPose()
        {
            float bob = Mathf.Sin(Time.time * 2.5f) * 0.06f;
            animator.transform.localPosition = new Vector3(0f, bob, 0f);

            // When hovering stationary, use the normal standing Idle animation (no forward tilt or swept arms)
            if (_planarSpeed <= 0.15f)
            {
                animator.transform.localRotation = Quaternion.Slerp(animator.transform.localRotation, Quaternion.identity, Time.deltaTime * 10f);
                return;
            }

            float forwardTilt = Mathf.Clamp(_planarSpeed * 1.4f, 0f, 22f);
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

            // Moving flight pose: arms swept back & outward, legs straight down/slightly back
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
