using ShroudedRuins.Core;
using ShroudedRuins.Data;
using UnityEngine;

namespace ShroudedRuins.Engine
{
    /// <summary>
    /// 3D CharacterController motor supporting camera-relative movement, pure spatial dodge (no I-Frames),
    /// and high-tier aerial flight.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(EntityActorTag))]
    public sealed class CharacterMotor : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ThirdPersonCameraRig cameraRig;

        [Header("Ground Movement")]
        [SerializeField] private float walkSpeed = 5.5f;
        [SerializeField] private float sprintSpeed = 9.0f;
        [SerializeField] private float rotationSpeed = 14f;
        [SerializeField] private float jumpHeight = 1.6f;
        [SerializeField] private float gravity = -24f;

        [Header("Pure Spatial Dodge (No I-Frames)")]
        [SerializeField] private float dodgeDistance = 5.5f;
        [SerializeField] private float dodgeDuration = 0.22f;
        [SerializeField] private float dodgeCooldown = 0.45f;

        [Header("Aerial Flight")]
        [SerializeField] private float flightSpeed = 12f;
        [SerializeField] private float flightSprintSpeed = 20f;
        [SerializeField] private float flightVerticalSpeed = 8f;

        [Header("Wall & Cliff Climbing")]
        [SerializeField] private float climbSpeed = 4.2f;
        [SerializeField] private float climbSprintSpeed = 6.5f;
        [SerializeField] private float climbDetectDistance = 0.72f;
        [SerializeField] private float minClimbSlopeAngle = 48f;

        private CharacterController _controller;
        private EntityActorTag _actorTag;

        private MoveIntent _moveIntent;
        private Vector3 _verticalVelocity;
        private float _dodgeTimer;
        private float _dodgeCooldownTimer;
        private Vector3 _dodgeDirection;
        private Vector3 _wallNormal;
        private float _climbCooldownTimer;
        private float _mantleTimer;
        private float _mantleDuration = 0.38f;
        private Vector3 _mantleForwardDir;

        public bool IsFlying { get; private set; }
        public bool IsClimbing { get; private set; }
        public bool IsMantling => _mantleTimer > 0f;
        public bool IsDodging => _dodgeTimer > 0f;
        public bool IsGrounded => _controller != null && _controller.isGrounded;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _actorTag = GetComponent<EntityActorTag>();
        }

        public void SetCameraRig(ThirdPersonCameraRig rig)
        {
            cameraRig = rig;
        }

        public void SetMoveIntent(MoveIntent intent)
        {
            _moveIntent = intent;
        }

        public void TriggerJump(JumpIntent intent)
        {
            if (IsFlying || IsDodging) return;
            if (IsClimbing)
            {
                Vector3 kickAway = _wallNormal * 0.35f;
                StopClimbing(0.35f);
                _controller.Move(kickAway);
                _verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
                return;
            }
            if (_controller.isGrounded)
            {
                _verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
        }

        public void TriggerDodge(DodgeIntent intent)
        {
            if (IsDodging || _dodgeCooldownTimer > 0f) return;
            if (IsClimbing) StopClimbing(0.35f);

            Vector3 camForward = cameraRig != null ? cameraRig.ForwardXZ : transform.forward;
            Vector3 camRight = cameraRig != null ? cameraRig.RightXZ : transform.right;

            Vector3 inputDir = camForward * intent.MoveInput.y + camRight * intent.MoveInput.x;
            _dodgeDirection = inputDir.sqrMagnitude > 0.01f ? inputDir.normalized : transform.forward;

            _dodgeTimer = dodgeDuration;
            _dodgeCooldownTimer = dodgeCooldown;
            transform.rotation = Quaternion.LookRotation(_dodgeDirection, Vector3.up);
        }

        public void ToggleFlight(ToggleFlightIntent intent)
        {
            if (GameRuntimeContext.Instance == null) return;

            if (!IsFlying)
            {
                var snap = GameRuntimeContext.Instance.StateStore.Snapshot;
                int luanGuLevel = snap.GetRealmLevel(CultivationPathType.LuanGu);
                if (!CultivationPathCatalog.CanFlyInEra(snap.CurrentEra, luanGuLevel))
                {
                    GameRuntimeContext.Instance.Bus.Publish(new FlightRejectedEvent
                    {
                        CurrentEra = snap.CurrentEra,
                        Reason = "大荒古域天地壓制，須達「化靈境」以上方可御空飛行！"
                    });
                    return;
                }
            }

            IsFlying = !IsFlying;
            if (IsFlying)
            {
                if (IsClimbing) StopClimbing(0.25f);
                _verticalVelocity = Vector3.zero;
                // Lift slightly if grounded so flight immediately detaches cleanly
                if (_controller.isGrounded)
                {
                    _controller.Move(Vector3.up * 0.25f);
                }
            }
        }

        private void Update()
        {
            float dt = GameRuntimeContext.Instance != null
                ? GameRuntimeContext.Instance.Clock.CombatDeltaTime
                : Time.deltaTime;

            if (dt <= 0f) return;

            if (IsFlying && GameRuntimeContext.Instance != null)
            {
                var snap = GameRuntimeContext.Instance.StateStore.Snapshot;
                if (!CultivationPathCatalog.CanFlyInEra(snap.CurrentEra, snap.GetRealmLevel(CultivationPathType.LuanGu)))
                {
                    IsFlying = false;
                }
            }

            if (_dodgeCooldownTimer > 0f)
            {
                _dodgeCooldownTimer = Mathf.Max(0f, _dodgeCooldownTimer - dt);
            }
            if (_climbCooldownTimer > 0f)
            {
                _climbCooldownTimer = Mathf.Max(0f, _climbCooldownTimer - dt);
            }

            Vector3 planarMove = Vector3.zero;

            if (IsDodging)
            {
                _dodgeTimer -= dt;
                float dodgeSpeed = dodgeDistance / Mathf.Max(0.01f, dodgeDuration);
                Vector3 dodgeStep = _dodgeDirection * (dodgeSpeed * dt);
                if (!IsFlying)
                {
                    _verticalVelocity.y += gravity * dt;
                    dodgeStep.y += _verticalVelocity.y * dt;
                }
                _controller.Move(dodgeStep);
                planarMove = _dodgeDirection * dodgeSpeed;
            }
            else if (IsFlying)
            {
                planarMove = UpdateFlightMovement(dt);
            }
            else if (IsMantling)
            {
                planarMove = UpdateMantlingMovement(dt);
            }
            else if (IsClimbing)
            {
                planarMove = UpdateClimbingMovement(dt);
            }
            else
            {
                planarMove = UpdateGroundMovement(dt);
            }

            PublishLocomotionState(planarMove.magnitude);
        }

        private Vector3 UpdateGroundMovement(float dt)
        {
            if (_controller.isGrounded && _verticalVelocity.y < 0f)
            {
                _verticalVelocity.y = -2f;
            }

            Vector3 moveDir = GetCameraRelativePlanarDirection(_moveIntent.MoveInput);
            if (TryStartClimbing(moveDir))
            {
                return Vector3.zero;
            }

            float targetSpeed = _moveIntent.SprintHeld ? sprintSpeed : walkSpeed;
            Vector3 horizontalVel = moveDir * targetSpeed;

            RotateCharacter(moveDir, dt);

            _verticalVelocity.y += gravity * dt;
            Vector3 motion = (horizontalVel + _verticalVelocity) * dt;
            _controller.Move(motion);

            return horizontalVel;
        }

        private Vector3 UpdateFlightMovement(float dt)
        {
            Vector3 moveDir = GetCameraRelativePlanarDirection(_moveIntent.MoveInput);
            float speed = _moveIntent.SprintHeld ? flightSprintSpeed : flightSpeed;
            Vector3 vel = moveDir * speed;

            float verticalInput = 0f;
            if (_moveIntent.AscendHeld) verticalInput += 1f;
            if (_moveIntent.DescendHeld) verticalInput -= 1f;
            vel.y = verticalInput * flightVerticalSpeed;

            RotateCharacter(moveDir, dt);
            _controller.Move(vel * dt);

            return new Vector3(vel.x, 0f, vel.z);
        }

        private Vector3 GetCameraRelativePlanarDirection(Vector2 input)
        {
            if (input.sqrMagnitude < 0.0001f) return Vector3.zero;

            Vector3 forward = cameraRig != null ? cameraRig.ForwardXZ : Vector3.forward;
            Vector3 right = cameraRig != null ? cameraRig.RightXZ : Vector3.right;
            Vector3 dir = forward * input.y + right * input.x;
            return dir.sqrMagnitude > 1f ? dir.normalized : dir;
        }

        private void RotateCharacter(Vector3 moveDir, float dt)
        {
            if (cameraRig != null && cameraRig.IsLockedOn && cameraRig.LockedTargetTransform != null)
            {
                Vector3 toTarget = cameraRig.LockedTargetTransform.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * dt);
                    return;
                }
            }

            if (moveDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * dt);
            }
        }

        private bool TryStartClimbing(Vector3 moveDir)
        {
            if (_climbCooldownTimer > 0f || moveDir.sqrMagnitude < 0.05f) return false;

            Vector3 origin = transform.position + Vector3.up * 0.95f;
            if (Physics.SphereCast(origin, 0.25f, moveDir.normalized, out RaycastHit hit, climbDetectDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!IsClimbableSurface(hit)) return false;
                if (Vector3.Angle(hit.normal, Vector3.up) < minClimbSlopeAngle) return false;

                IsClimbing = true;
                _wallNormal = hit.normal;
                _verticalVelocity = Vector3.zero;
                return true;
            }
            return false;
        }

        private Vector3 UpdateClimbingMovement(float dt)
        {
            if (_moveIntent.DescendHeld)
            {
                StopClimbing(0.35f);
                return Vector3.zero;
            }

            Vector3 origin = transform.position + Vector3.up * 0.95f;
            Vector3 probeDir = new Vector3(-_wallNormal.x, 0f, -_wallNormal.z);
            if (probeDir.sqrMagnitude < 0.001f) probeDir = transform.forward;
            probeDir.Normalize();

            if (Physics.Raycast(origin, probeDir, out RaycastHit hit, 1.05f, ~0, QueryTriggerInteraction.Ignore) && IsClimbableSurface(hit))
            {
                if (Vector3.Angle(hit.normal, Vector3.up) >= 35f)
                {
                    _wallNormal = Vector3.Slerp(_wallNormal, hit.normal, 12f * dt);
                }
                else
                {
                    // Reached walkable top slope
                    StopClimbing(0.35f);
                    return Vector3.zero;
                }
            }
            else
            {
                // Check for ledge mantle at top of wall
                if (_moveIntent.MoveInput.y > 0.1f)
                {
                    Vector3 ledgeCheckStart = transform.position + Vector3.up * 2.15f + probeDir * 0.85f;
                    if (Physics.Raycast(ledgeCheckStart, Vector3.down, 2.0f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        _mantleForwardDir = probeDir;
                        _mantleTimer = _mantleDuration;
                    }
                }
                StopClimbing(0.4f);
                return Vector3.zero;
            }

            Quaternion faceWall = Quaternion.LookRotation(probeDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, faceWall, rotationSpeed * dt);

            Vector3 wallUp = Vector3.ProjectOnPlane(Vector3.up, _wallNormal).normalized;
            if (wallUp.sqrMagnitude < 0.01f) wallUp = Vector3.up;
            Vector3 wallRight = Vector3.Cross(Vector3.up, probeDir).normalized;

            float speed = _moveIntent.SprintHeld ? climbSprintSpeed : climbSpeed;
            Vector3 climbVel = (wallUp * _moveIntent.MoveInput.y + wallRight * _moveIntent.MoveInput.x) * speed;
            Vector3 wallStick = -_wallNormal * 1.8f;
            _controller.Move((climbVel + wallStick) * dt);

            if (_moveIntent.MoveInput.y < -0.1f && _controller.isGrounded)
            {
                StopClimbing(0.25f);
            }

            return climbVel;
        }

        private Vector3 UpdateMantlingMovement(float dt)
        {
            _mantleTimer = Mathf.Max(0f, _mantleTimer - dt);
            float progress = 1f - (_mantleTimer / Mathf.Max(0.01f, _mantleDuration));

            // First half: pull upward onto ledge; second half: step forward onto top
            float upSpeed = progress < 0.55f ? 3.8f : 0.8f;
            float fwdSpeed = progress < 0.35f ? 1.2f : 3.2f;
            Vector3 motion = (Vector3.up * upSpeed + _mantleForwardDir * fwdSpeed) * dt;
            _controller.Move(motion);
            return _mantleForwardDir * fwdSpeed;
        }

        private void StopClimbing(float cooldown)
        {
            IsClimbing = false;
            _climbCooldownTimer = cooldown;
        }

        private static bool IsClimbableSurface(RaycastHit hit)
        {
            if (hit.collider == null) return false;
            if (hit.collider.GetComponentInParent<EntityActorTag>() != null) return false;
            if (hit.collider.GetComponentInParent<HurtboxTarget>() != null) return false;
            return true;
        }

        private void PublishLocomotionState(float planarSpeed)
        {
            if (GameRuntimeContext.Instance == null || _actorTag == null) return;

            GameRuntimeContext.Instance.Bus.Publish(new LocomotionStateChangedEvent
            {
                ActorId = _actorTag.Id,
                IsGrounded = IsGrounded,
                IsFlying = IsFlying,
                IsClimbing = IsClimbing,
                IsMantling = IsMantling,
                IsDodging = IsDodging,
                PlanarSpeed = planarSpeed
            });
        }
    }
}
