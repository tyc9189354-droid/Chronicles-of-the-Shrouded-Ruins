using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Systems;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Engine
{
    /// <summary>
    /// 3D Tribulation visual & physical strike controller:
    /// Darkens sky/ambient light, spawns ground telegraph rings, and submits DirectHit HitReports on strike.
    /// </summary>
    public sealed class TribulationController : MonoBehaviour
    {
        private sealed class ActiveStrike
        {
            public GameObject TelegraphGo;
            public Vector3 Position;
            public float Radius;
            public float RemainingWarning;
            public float Damage;
        }

        [SerializeField] private CombatLoopController combatLoop;

        private readonly List<ActiveStrike> _strikes = new List<ActiveStrike>();
        private float _savedAmbientIntensity = 1f;
        private Light _mainLight;
        private float _savedLightIntensity = 1f;
        private bool _skyDarkened;

        private void Start()
        {
            if (combatLoop == null) combatLoop = GetComponent<CombatLoopController>();

            var ctx = GameRuntimeContext.Instance;
            if (ctx != null)
            {
                ctx.Bus.Subscribe<TribulationStartedEvent>(OnTribulationStarted);
                ctx.Bus.Subscribe<TribulationLightningTelegraphEvent>(OnLightningTelegraph);
                ctx.Bus.Subscribe<TribulationCompletedEvent>(OnTribulationCompleted);
            }
        }

        private void OnDestroy()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx != null)
            {
                ctx.Bus.Unsubscribe<TribulationStartedEvent>(OnTribulationStarted);
                ctx.Bus.Unsubscribe<TribulationLightningTelegraphEvent>(OnLightningTelegraph);
                ctx.Bus.Unsubscribe<TribulationCompletedEvent>(OnTribulationCompleted);
            }
            RestoreSky();
        }

        private void Update()
        {
            float dt = GameRuntimeContext.Instance != null
                ? GameRuntimeContext.Instance.Clock.CombatDeltaTime
                : Time.deltaTime;

            if (dt <= 0f || _strikes.Count == 0) return;

            for (int i = _strikes.Count - 1; i >= 0; i--)
            {
                var s = _strikes[i];
                s.RemainingWarning -= dt;
                if (s.RemainingWarning <= 0f)
                {
                    ExecuteLightningStrike(s);
                    if (s.TelegraphGo != null) Destroy(s.TelegraphGo);
                    _strikes.RemoveAt(i);
                }
            }
        }

        private void OnTribulationStarted(TribulationStartedEvent evt)
        {
            DarkenSky();
        }

        private void OnLightningTelegraph(TribulationLightningTelegraphEvent evt)
        {
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = $"TribulationTelegraph_W{evt.WaveIndex}";
            ring.transform.position = new Vector3(evt.StrikePosition.x, 0.04f, evt.StrikePosition.z);
            ring.transform.localScale = new Vector3(evt.Radius * 2f, 0.04f, evt.Radius * 2f);
            Destroy(ring.GetComponent<Collider>());

            var renderer = ring.GetComponent<Renderer>();
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            ApplyTransparentMaterial(renderer, litShader, new Color(0.95f, 0.18f, 0.28f, 0.32f), new Color(0.95f, 0.18f, 0.28f) * 1.4f);

            _strikes.Add(new ActiveStrike
            {
                TelegraphGo = ring,
                Position = evt.StrikePosition,
                Radius = evt.Radius,
                RemainingWarning = evt.WarningDuration,
                Damage = evt.Damage
            });
        }

        private void OnTribulationCompleted(TribulationCompletedEvent evt)
        {
            RestoreSky();
        }

        private void ExecuteLightningStrike(ActiveStrike strike)
        {
            SpawnLightningBeam(strike.Position, strike.Radius);
            ActionCombatSystem combat = combatLoop != null ? combatLoop.CombatSystem : null;
            if (combat == null) return;

            Collider[] hits = Physics.OverlapSphere(strike.Position, strike.Radius, ~0, QueryTriggerInteraction.Collide);
            var hitEntities = new HashSet<EntityId>();

            for (int i = 0; i < hits.Length; i++)
            {
                var hurtbox = hits[i].GetComponent<HurtboxTarget>();
                if (hurtbox == null || !hurtbox.EntityId.IsValid) continue;
                if (!hitEntities.Add(hurtbox.EntityId)) continue;

                float dist = Vector3.Distance(hurtbox.WorldCenter, strike.Position);
                float ratio = Mathf.Clamp01(dist / Mathf.Max(0.1f, strike.Radius));

                combat.SubmitHitReport(new HitReport
                {
                    AttackerId = EntityId.Invalid,
                    TargetId = hurtbox.EntityId,
                    TechniqueId = "tribulation_lightning",
                    ResolvedStats = new ResolvedTechniqueStats
                    {
                        DamageMultiplier = 1f,
                        DamageNature = DamageNature.DirectHit
                    },
                    BaseDamage = strike.Damage,
                    CenterDistanceRatio = ratio,
                    Nature = DamageNature.DirectHit,
                    HitPoint = hurtbox.WorldCenter,
                    KnockbackDirection = Vector3.zero
                });
            }
        }

        private void DarkenSky()
        {
            if (_skyDarkened) return;
            _skyDarkened = true;
            _savedAmbientIntensity = RenderSettings.ambientIntensity;
            RenderSettings.ambientIntensity = 0.25f;

            _mainLight = FindFirstObjectByType<Light>();
            if (_mainLight != null)
            {
                _savedLightIntensity = _mainLight.intensity;
                _mainLight.intensity = _savedLightIntensity * 0.25f;
            }
        }

        private void RestoreSky()
        {
            if (!_skyDarkened) return;
            _skyDarkened = false;
            RenderSettings.ambientIntensity = _savedAmbientIntensity;
            if (_mainLight != null)
            {
                _mainLight.intensity = _savedLightIntensity;
            }
        }

        private static void SpawnLightningBeam(Vector3 position, float radius)
        {
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "Tribulation_LightningBeam";
            beam.transform.position = position + Vector3.up * 15f;
            beam.transform.localScale = new Vector3(Mathf.Max(0.4f, radius * 0.35f), 15f, Mathf.Max(0.4f, radius * 0.35f));
            Destroy(beam.GetComponent<Collider>());

            var r = beam.GetComponent<Renderer>();
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            ApplyTransparentMaterial(r, litShader, new Color(0.75f, 0.55f, 1.0f, 0.55f), new Color(0.75f, 0.55f, 1.0f) * 3.0f);

            Destroy(beam, 0.18f);
        }

        private static void ApplyTransparentMaterial(Renderer r, Shader shader, Color baseColor, Color emission)
        {
            if (r == null || shader == null) return;
            var mat = new Material(shader);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            mat.color = baseColor;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            r.material = mat;
        }
    }
}
