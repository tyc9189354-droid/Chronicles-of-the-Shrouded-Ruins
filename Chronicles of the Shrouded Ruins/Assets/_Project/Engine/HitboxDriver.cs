using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Systems;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Engine
{
    /// <summary>
    /// Executes 3D Hitbox overlap checks from ResolvedTechniqueStats, applies overcharge inaccuracy offset,
    /// and reports HitReport (with center-distance ratio) to ActionCombatSystem without computing damage itself.
    /// </summary>
    [RequireComponent(typeof(EntityActorTag))]
    public sealed class HitboxDriver : MonoBehaviour
    {
        [SerializeField] private float forwardOffset = 1.4f;
        [SerializeField] private float verticalOffset = 1.0f;
        [SerializeField] private LayerMask hurtboxMask = ~0;

        private EntityActorTag _actorTag;
        private Vector3 _lastGizmoCenter;
        private Vector3 _lastGizmoSize;
        private float _gizmoTimer;

        private void Awake()
        {
            _actorTag = GetComponent<EntityActorTag>();
        }

        private void Update()
        {
            if (_gizmoTimer > 0f) _gizmoTimer -= Time.deltaTime;
        }

        public void ExecuteAttackHitbox(
            ResolvedTechniqueStats stats,
            string techniqueId,
            float baseDamage,
            TechniqueSO techniqueAsset,
            ActionCombatSystem combatSystem)
        {
            if (combatSystem == null || _actorTag == null) return;

            Vector3 center = transform.position + transform.forward * forwardOffset + Vector3.up * verticalOffset;
            if (stats.IsOvercharged && stats.OverchargeOffsetRadius > 0f)
            {
                Vector2 offset2D = Random.insideUnitCircle * stats.OverchargeOffsetRadius;
                center += new Vector3(offset2D.x, 0f, offset2D.y);
            }

            Vector3 halfExtents = stats.HitboxSize * 0.5f;
            float maxRadius = Mathf.Max(0.01f, halfExtents.magnitude);

            _lastGizmoCenter = center;
            _lastGizmoSize = stats.HitboxSize;
            _gizmoTimer = 0.25f;

            Collider[] hits = Physics.OverlapBox(center, halfExtents, transform.rotation, hurtboxMask, QueryTriggerInteraction.Collide);
            var hitEntities = new HashSet<EntityId>();

            for (int i = 0; i < hits.Length; i++)
            {
                var hurtbox = hits[i].GetComponent<HurtboxTarget>();
                if (hurtbox == null) continue;
                if (!hurtbox.EntityId.IsValid || hurtbox.EntityId == _actorTag.Id) continue;
                if (!hitEntities.Add(hurtbox.EntityId)) continue;

                Vector3 hitPoint = hurtbox.ClosestPoint(center);
                float dist = Vector3.Distance(hitPoint, center);
                float centerDistanceRatio = Mathf.Clamp01(dist / maxRadius);

                Vector3 knockDir = (hurtbox.WorldCenter - transform.position);
                knockDir.y = 0f;
                knockDir = knockDir.sqrMagnitude > 0.001f ? knockDir.normalized : transform.forward;

                combatSystem.SubmitHitReport(new HitReport
                {
                    AttackerId = _actorTag.Id,
                    TargetId = hurtbox.EntityId,
                    TechniqueId = techniqueId,
                    ResolvedStats = stats,
                    BaseDamage = baseDamage,
                    CenterDistanceRatio = centerDistanceRatio,
                    Nature = stats.DamageNature,
                    HitPoint = hitPoint,
                    KnockbackDirection = knockDir
                }, techniqueAsset);
            }
        }

        private void OnDrawGizmos()
        {
            if (_gizmoTimer <= 0f) return;
            Gizmos.color = new Color(1f, 0.35f, 0.1f, 0.65f);
            Gizmos.matrix = Matrix4x4.TRS(_lastGizmoCenter, transform.rotation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, _lastGizmoSize);
        }
    }
}
