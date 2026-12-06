using ShroudedRuins.Core;
using UnityEngine;

namespace ShroudedRuins.Engine
{
    /// <summary>
    /// Allows Stone Village NPCs (excluding LiuShen) to stroll naturally inside the village
    /// and publish LocomotionStateChangedEvent so they use the same animations as the player.
    /// </summary>
    [RequireComponent(typeof(EntityActorTag))]
    public sealed class VillageNpcWanderController : MonoBehaviour
    {
        [SerializeField] private Vector3 villageCenter = Vector3.zero;
        [SerializeField] private float wanderRadius = 22f;
        [SerializeField] private float walkSpeed = 2.4f;
        [SerializeField] private float minPauseSeconds = 1.6f;
        [SerializeField] private float maxPauseSeconds = 4.2f;

        private EntityActorTag _actorTag;
        private Transform _playerTransform;
        private Vector3 _targetPos;
        private float _pauseTimer;
        private bool _hasTarget;
        private bool _isRecovering;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureStoneVillageNpcsWander()
        {
            var actors = FindObjectsByType<EntityActorTag>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < actors.Length; i++)
            {
                var actor = actors[i];
                if (actor == null || actor.Role != ActorRole.Npc) continue;
                if (IsStoneVillageNpc(actor.NpcKey) && actor.GetComponent<VillageNpcWanderController>() == null)
                {
                    actor.gameObject.AddComponent<VillageNpcWanderController>();
                }
            }
        }

        public static bool IsStoneVillageNpc(string npcKey)
        {
            if (string.IsNullOrEmpty(npcKey)) return false;
            return npcKey == "npc_shiyunfeng" ||
                   npcKey == "npc_shilinhu" ||
                   npcKey == "npc_shihao" ||
                   npcKey == "npc_ermeng" ||
                   npcKey == "npc_shifeijiao";
        }

        private void Awake()
        {
            _actorTag = GetComponent<EntityActorTag>();
            _pauseTimer = Random.Range(0.5f, 2.5f);
        }

        private void OnEnable()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx != null)
            {
                ctx.Bus.Subscribe<NpcCriticallyInjuredEvent>(OnNpcCriticallyInjured);
                ctx.Bus.Subscribe<NpcHealingCompletedEvent>(OnNpcHealingCompleted);
            }
        }

        private void OnDisable()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx != null)
            {
                ctx.Bus.Unsubscribe<NpcCriticallyInjuredEvent>(OnNpcCriticallyInjured);
                ctx.Bus.Unsubscribe<NpcHealingCompletedEvent>(OnNpcHealingCompleted);
            }
        }

        private void OnNpcCriticallyInjured(NpcCriticallyInjuredEvent evt)
        {
            if (_actorTag != null && evt.EntityId == _actorTag.Id)
            {
                _isRecovering = true;
                _hasTarget = false;
            }
        }

        private void OnNpcHealingCompleted(NpcHealingCompletedEvent evt)
        {
            if (_actorTag != null && evt.EntityId == _actorTag.Id)
            {
                _isRecovering = false;
            }
        }

        private void Update()
        {
            if (_actorTag == null || _actorTag.Role == ActorRole.LiuShen || !_actorTag.Id.IsValid || _isRecovering) return;

            float dt = GameRuntimeContext.Instance != null
                ? GameRuntimeContext.Instance.Clock.CombatDeltaTime
                : Time.deltaTime;
            if (dt <= 0f)
            {
                PublishSpeed(0f);
                return;
            }

            if (_playerTransform == null)
            {
                var actors = FindObjectsByType<EntityActorTag>(FindObjectsSortMode.None);
                for (int i = 0; i < actors.Length; i++)
                {
                    if (actors[i] != null && actors[i].IsPlayer)
                    {
                        _playerTransform = actors[i].transform;
                        break;
                    }
                }
            }

            // Pause and face the player when the player approaches to talk
            if (_playerTransform != null)
            {
                Vector3 toPlayer = _playerTransform.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude < 3.2f * 3.2f)
                {
                    if (toPlayer.sqrMagnitude > 0.01f)
                    {
                        Quaternion look = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                        transform.rotation = Quaternion.Slerp(transform.rotation, look, 6f * dt);
                    }
                    PublishSpeed(0f);
                    return;
                }
            }

            if (_pauseTimer > 0f)
            {
                _pauseTimer -= dt;
                PublishSpeed(0f);
                return;
            }

            if (!_hasTarget)
            {
                PickNextTarget();
            }

            Vector3 delta = _targetPos - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude < 0.65f * 0.65f)
            {
                _hasTarget = false;
                _pauseTimer = Random.Range(minPauseSeconds, maxPauseSeconds);
                PublishSpeed(0f);
                return;
            }

            Vector3 dir = delta.normalized;
            // Avoid walking into stone houses or LiuShen altar
            if (Physics.Raycast(transform.position + Vector3.up * 0.9f, dir, out RaycastHit hit, 1.35f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<EntityActorTag>() == null)
                {
                    _hasTarget = false;
                    _pauseTimer = Random.Range(0.8f, 1.8f);
                    PublishSpeed(0f);
                    return;
                }
            }

            Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 7f * dt);

            Vector3 nextPos = transform.position + dir * (walkSpeed * dt);
            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                nextPos.y = terrain.SampleHeight(nextPos) + terrain.transform.position.y;
            }
            transform.position = nextPos;

            PublishSpeed(walkSpeed);
        }

        private void PickNextTarget()
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(3.5f, wanderRadius);
            _targetPos = new Vector3(
                villageCenter.x + Mathf.Cos(angle) * dist,
                transform.position.y,
                villageCenter.z + Mathf.Sin(angle) * dist);
            _hasTarget = true;
        }

        private void PublishSpeed(float speed)
        {
            if (GameRuntimeContext.Instance == null || _actorTag == null) return;
            GameRuntimeContext.Instance.Bus.Publish(new LocomotionStateChangedEvent
            {
                ActorId = _actorTag.Id,
                IsGrounded = true,
                IsFlying = false,
                IsClimbing = false,
                IsMantling = false,
                IsDodging = false,
                PlanarSpeed = speed
            });
        }
    }
}
