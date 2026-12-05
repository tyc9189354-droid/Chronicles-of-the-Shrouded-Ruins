using ShroudedRuins.Core;
using UnityEngine;

namespace ShroudedRuins.Engine
{
    /// <summary>
    /// Free-look third-person orbital camera rig with SphereCast anti-clipping and target lock-on.
    /// </summary>
    public sealed class ThirdPersonCameraRig : MonoBehaviour
    {
        [Header("Targets")]
        [SerializeField] private Transform followTarget;
        [SerializeField] private Vector3 pivotOffset = new Vector3(0f, 1.55f, 0f);

        [Header("Orbit & Sensitivity")]
        [SerializeField] private float distance = 5.0f;
        [SerializeField] private float minDistance = 0.8f;
        [SerializeField] private float sensitivityX = 0.18f;
        [SerializeField] private float sensitivityY = 0.14f;
        [SerializeField] private float minPitch = -35f;
        [SerializeField] private float maxPitch = 70f;
        [SerializeField] private bool invertY;

        [Header("Anti-Clipping")]
        [SerializeField] private float cameraRadius = 0.25f;
        [SerializeField] private LayerMask collisionMask = ~0;
        [SerializeField] private float distanceSmoothSpeed = 16f;

        [Header("Target Lock-On")]
        [SerializeField] private float lockOnMaxRange = 28f;
        [SerializeField] private float lockOnTurnSpeed = 10f;

        private float _yaw;
        private float _pitch = 15f;
        private float _currentDistance;
        private EntityActorTag _lockedTarget;
        private float _sensitivityMultiplier = 1f;

        public bool IsLockedOn => _lockedTarget != null;
        public Transform LockedTargetTransform => _lockedTarget != null ? _lockedTarget.LockOnPoint : null;

        public Vector3 ForwardXZ
        {
            get
            {
                Vector3 f = transform.forward;
                f.y = 0f;
                return f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.forward;
            }
        }

        public Vector3 RightXZ
        {
            get
            {
                Vector3 r = transform.right;
                r.y = 0f;
                return r.sqrMagnitude > 0.0001f ? r.normalized : Vector3.right;
            }
        }

        private void Awake()
        {
            _currentDistance = distance;
            if (followTarget != null)
            {
                _yaw = followTarget.eulerAngles.y;
            }
        }

        public void SetFollowTarget(Transform target)
        {
            followTarget = target;
            if (followTarget != null)
            {
                _yaw = followTarget.eulerAngles.y;
            }
        }

        public void SetMouseSensitivity(float multiplier)
        {
            _sensitivityMultiplier = Mathf.Clamp(multiplier, 0.2f, 3.0f);
        }

        public void ApplyLookIntent(LookIntent intent)
        {
            if (_lockedTarget != null) return;

            _yaw += intent.LookDelta.x * sensitivityX * _sensitivityMultiplier;
            float ySign = invertY ? 1f : -1f;
            _pitch = Mathf.Clamp(_pitch + intent.LookDelta.y * sensitivityY * _sensitivityMultiplier * ySign, minPitch, maxPitch);
        }

        public void ToggleLockOn()
        {
            if (_lockedTarget != null)
            {
                _lockedTarget = null;
                return;
            }

            if (followTarget == null) return;

            EntityActorTag[] candidates = FindObjectsByType<EntityActorTag>(FindObjectsSortMode.None);
            EntityActorTag best = null;
            float bestDistSq = lockOnMaxRange * lockOnMaxRange;
            Vector3 origin = followTarget.position;

            for (int i = 0; i < candidates.Length; i++)
            {
                var candidate = candidates[i];
                if (candidate == null || candidate.IsPlayer) continue;

                float distSq = (candidate.LockOnPoint.position - origin).sqrMagnitude;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    best = candidate;
                }
            }

            _lockedTarget = best;
        }

        private void LateUpdate()
        {
            if (followTarget == null) return;

            Vector3 pivot = followTarget.position + pivotOffset;

            if (_lockedTarget != null)
            {
                Vector3 toTarget = _lockedTarget.LockOnPoint.position - pivot;
                if (toTarget.sqrMagnitude > lockOnMaxRange * lockOnMaxRange)
                {
                    _lockedTarget = null;
                }
                else if (toTarget.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                    Vector3 euler = targetRot.eulerAngles;
                    float targetPitch = euler.x > 180f ? euler.x - 360f : euler.x;
                    targetPitch = Mathf.Clamp(targetPitch + 10f, minPitch, maxPitch);

                    _yaw = Mathf.LerpAngle(_yaw, euler.y, Time.deltaTime * lockOnTurnSpeed);
                    _pitch = Mathf.Lerp(_pitch, targetPitch, Time.deltaTime * lockOnTurnSpeed);
                }
            }

            Quaternion orbitRot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 desiredDir = -(orbitRot * Vector3.forward);

            float targetDistance = distance;
            if (Physics.SphereCast(pivot, cameraRadius, desiredDir, out RaycastHit hit, distance, collisionMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform != followTarget && !hit.transform.IsChildOf(followTarget))
                {
                    targetDistance = Mathf.Clamp(hit.distance - 0.1f, minDistance, distance);
                }
            }

            float smoothT = 1f - Mathf.Exp(-distanceSmoothSpeed * Time.deltaTime);
            _currentDistance = Mathf.Lerp(_currentDistance, targetDistance, smoothT);

            transform.position = pivot + desiredDir * _currentDistance;
            transform.rotation = orbitRot;
        }
    }
}
