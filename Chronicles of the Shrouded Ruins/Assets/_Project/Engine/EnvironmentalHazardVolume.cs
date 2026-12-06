using ShroudedRuins.Core;
using ShroudedRuins.Data;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Engine
{
    public enum EnvironmentHazardType
    {
        LavaBurn = 0,
        ShallowWater = 1
    }

    /// <summary>
    /// Handles environmental interaction for Lava lakes/rivers (PeriodicField burn damage) and Water lakes.
    /// </summary>
    public sealed class EnvironmentalHazardVolume : MonoBehaviour
    {
        [SerializeField] private EnvironmentHazardType hazardType = EnvironmentHazardType.LavaBurn;
        [SerializeField] private float radiusX = 30f;
        [SerializeField] private float radiusZ = 30f;
        [SerializeField] private float verticalTolerance = 3.2f;
        [SerializeField] private float tickInterval = 0.85f;
        [SerializeField] private float damagePerTick = 12f;

        private float _timer;
        private CombatLoopController _combatLoop;

        public void Configure(EnvironmentHazardType type, float halfWidthX, float halfWidthZ, float tickDmg = 12f)
        {
            hazardType = type;
            radiusX = Mathf.Max(1f, halfWidthX);
            radiusZ = Mathf.Max(1f, halfWidthZ);
            damagePerTick = Mathf.Max(0f, tickDmg);
        }

        private void Start()
        {
            _combatLoop = FindFirstObjectByType<CombatLoopController>();
        }

        private void Update()
        {
            if (hazardType != EnvironmentHazardType.LavaBurn || damagePerTick <= 0f) return;

            _timer += Time.deltaTime;
            if (_timer < tickInterval) return;
            _timer = 0f;

            if (_combatLoop == null) _combatLoop = FindFirstObjectByType<CombatLoopController>();
            if (_combatLoop == null || _combatLoop.CombatSystem == null) return;

            Vector3 center = transform.position;
            var actors = FindObjectsByType<EntityActorTag>(FindObjectsSortMode.None);
            for (int i = 0; i < actors.Length; i++)
            {
                var actor = actors[i];
                if (actor == null || !actor.Id.IsValid) continue;
                if (actor.Role == ActorRole.Npc || actor.Role == ActorRole.LiuShen) continue;

                Vector3 pos = actor.transform.position;
                if (Mathf.Abs(pos.y - center.y) > verticalTolerance) continue;
                float nx = (pos.x - center.x) / radiusX;
                float nz = (pos.z - center.z) / radiusZ;
                if (nx * nx + nz * nz <= 1f)
                {
                    _combatLoop.CombatSystem.SubmitHitReport(new HitReport
                    {
                        AttackerId = EntityId.Invalid,
                        TargetId = actor.Id,
                        TechniqueId = "env_lava_burn",
                        BaseDamage = damagePerTick,
                        CenterDistanceRatio = 0f,
                        Nature = DamageNature.PeriodicField,
                        HitPoint = pos + Vector3.up * 0.4f,
                        KnockbackDirection = Vector3.up
                    });
                }
            }
        }
    }
}
