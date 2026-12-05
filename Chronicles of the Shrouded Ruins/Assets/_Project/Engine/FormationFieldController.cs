using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Systems;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Engine
{
    /// <summary>
    /// 3D ground formation array with rotating rune rings & rising aura, emitting PeriodicField HitReports.
    /// </summary>
    public sealed class FormationFieldController : MonoBehaviour
    {
        private EntityId _ownerId;
        private string _techniqueId;
        private float _radius;
        private float _remainingDuration;
        private float _tickInterval = 0.5f;
        private float _tickTimer;
        private float _tickDamage = 8f;
        private ActionCombatSystem _combatSystem;

        private Transform _innerRing;
        private Transform _outerRing;

        public void Initialize(
            EntityId ownerId,
            string techniqueId,
            float radius,
            float duration,
            float tickDamage,
            ActionCombatSystem combatSystem)
        {
            _ownerId = ownerId;
            _techniqueId = techniqueId;
            _radius = Mathf.Max(0.5f, radius);
            _remainingDuration = Mathf.Max(0.5f, duration);
            _tickDamage = tickDamage;
            _combatSystem = combatSystem;
            _tickTimer = 0.1f;

            BuildVisualArray();
        }

        private void BuildVisualArray()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Color goldGlow = new Color(0.95f, 0.72f, 0.22f);

            // Base translucent disc
            transform.localScale = new Vector3(_radius * 2f, 0.03f, _radius * 2f);
            var baseRenderer = GetComponent<Renderer>();
            if (baseRenderer != null && litShader != null)
            {
                var mat = new Material(litShader);
                mat.color = new Color(0.18f, 0.14f, 0.06f, 0.7f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", goldGlow * 0.6f);
                baseRenderer.material = mat;
            }

            // Inner rotating square rune frame
            var inner = GameObject.CreatePrimitive(PrimitiveType.Cube);
            inner.name = "RuneFrame_Inner";
            inner.transform.SetParent(transform, false);
            inner.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            inner.transform.localScale = new Vector3(0.68f, 0.6f, 0.68f);
            Destroy(inner.GetComponent<Collider>());
            ApplyGlow(inner.GetComponent<Renderer>(), litShader, goldGlow * 1.8f);
            _innerRing = inner.transform;

            // Outer rotating diamond rune frame
            var outer = GameObject.CreatePrimitive(PrimitiveType.Cube);
            outer.name = "RuneFrame_Outer";
            outer.transform.SetParent(transform, false);
            outer.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            outer.transform.localScale = new Vector3(0.85f, 0.4f, 0.85f);
            outer.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            Destroy(outer.GetComponent<Collider>());
            ApplyGlow(outer.GetComponent<Renderer>(), litShader, new Color(0.85f, 0.35f, 0.15f) * 1.6f);
            _outerRing = outer.transform;
        }

        private static void ApplyGlow(Renderer r, Shader shader, Color emission)
        {
            if (r == null || shader == null) return;
            var mat = new Material(shader);
            mat.color = emission;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            r.material = mat;
        }

        private void Update()
        {
            float dt = GameRuntimeContext.Instance != null
                ? GameRuntimeContext.Instance.Clock.CombatDeltaTime
                : Time.deltaTime;

            if (dt <= 0f) return;

            if (_innerRing != null) _innerRing.Rotate(Vector3.up, 65f * dt);
            if (_outerRing != null) _outerRing.Rotate(Vector3.up, -40f * dt);

            _remainingDuration -= dt;
            if (_remainingDuration <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            _tickTimer -= dt;
            if (_tickTimer <= 0f)
            {
                _tickTimer = _tickInterval;
                ApplyPeriodicPulse();
            }
        }

        private void ApplyPeriodicPulse()
        {
            if (_combatSystem == null) return;

            Collider[] hits = Physics.OverlapSphere(transform.position, _radius, ~0, QueryTriggerInteraction.Collide);
            var hitEntities = new HashSet<EntityId>();

            for (int i = 0; i < hits.Length; i++)
            {
                var hurtbox = hits[i].GetComponent<HurtboxTarget>();
                if (hurtbox == null || !hurtbox.EntityId.IsValid || hurtbox.EntityId == _ownerId) continue;
                if (!hitEntities.Add(hurtbox.EntityId)) continue;

                float dist = Vector3.Distance(hurtbox.WorldCenter, transform.position);
                float ratio = Mathf.Clamp01(dist / _radius);

                _combatSystem.SubmitHitReport(new HitReport
                {
                    AttackerId = _ownerId,
                    TargetId = hurtbox.EntityId,
                    TechniqueId = _techniqueId,
                    ResolvedStats = new ResolvedTechniqueStats
                    {
                        DamageMultiplier = 1f,
                        DamageNature = DamageNature.PeriodicField
                    },
                    BaseDamage = _tickDamage,
                    CenterDistanceRatio = ratio,
                    Nature = DamageNature.PeriodicField,
                    HitPoint = hurtbox.WorldCenter,
                    KnockbackDirection = Vector3.zero
                });
            }
        }
    }
}
