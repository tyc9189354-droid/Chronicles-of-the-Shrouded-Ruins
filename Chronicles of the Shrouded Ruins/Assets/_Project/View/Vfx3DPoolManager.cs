using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Engine;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.View
{
    /// <summary>
    /// Object-pooled 3D VFX manager with sculpted Crescent Slash Waves, Hollow Torus Shockwaves,
    /// Multi-layer Rotating Formations, Charge Vortices, and Jagged Tribulation Lightning.
    /// </summary>
    public sealed class Vfx3DPoolManager : MonoBehaviour
    {
        private sealed class PooledBurst
        {
            public GameObject Go;
            public ParticleSystem Particles;
            public Renderer RingRenderer;
            public Transform RingTransform;
            public Transform InnerRingTransform;
            public Renderer SlashRenderer;
            public Transform SlashTransform;
            public LineRenderer ArcOrBoltLine;
            public Vector3 MoveVelocity;
            public Color BaseColor;
            public float Remaining;
            public float Duration;
            public bool IsFormation;
            public bool IsLightning;
            public bool IsSlash;
        }

        private sealed class PooledPrefabInstance
        {
            public GameObject PrefabKey;
            public GameObject Instance;
            public ParticleSystem[] Particles;
            public float Remaining;
        }

        [SerializeField] private int initialPoolSize = 14;

        [Header("External URP VFX Prefabs (Optional)")]
        [SerializeField] private GameObject directHitVfxPrefab;
        [SerializeField] private GameObject periodicFieldVfxPrefab;
        [SerializeField] private GameObject formationVfxPrefab;
        [SerializeField] private GameObject tribulationLightningVfxPrefab;

        private readonly Queue<PooledBurst> _available = new Queue<PooledBurst>();
        private readonly List<PooledBurst> _active = new List<PooledBurst>();
        private readonly Dictionary<GameObject, Queue<PooledPrefabInstance>> _prefabPools = new Dictionary<GameObject, Queue<PooledPrefabInstance>>();
        private readonly List<PooledPrefabInstance> _activePrefabs = new List<PooledPrefabInstance>();
        private readonly Dictionary<int, Transform> _actorCache = new Dictionary<int, Transform>();
        private readonly Dictionary<int, float> _chargingTimers = new Dictionary<int, float>();
        private readonly HashSet<int> _chargeBurstSpawned = new HashSet<int>();
        private readonly HashSet<int> _activeTechniqueAttackers = new HashSet<int>();
        private readonly List<int> _chargingKeysBuffer = new List<int>();
        private Shader _particleShader;
        private Shader _litShader;

        private void Awake()
        {
            _particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            for (int i = 0; i < initialPoolSize; i++)
            {
                _available.Enqueue(CreateBurstObject());
            }
        }

        private void Start()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return;
            ctx.Bus.Subscribe<HitResolvedEvent>(OnHitResolved);
            ctx.Bus.Subscribe<AttackExecutionRequestedEvent>(OnAttackExecution);
            ctx.Bus.Subscribe<CombatStateChangedEvent>(OnCombatStateChanged);
            ctx.Bus.Subscribe<FormationPlacedEvent>(OnFormationPlaced);
            ctx.Bus.Subscribe<TribulationLightningTelegraphEvent>(OnTribulationLightning);
        }

        private void OnDestroy()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return;
            ctx.Bus.Unsubscribe<HitResolvedEvent>(OnHitResolved);
            ctx.Bus.Unsubscribe<AttackExecutionRequestedEvent>(OnAttackExecution);
            ctx.Bus.Unsubscribe<CombatStateChangedEvent>(OnCombatStateChanged);
            ctx.Bus.Unsubscribe<FormationPlacedEvent>(OnFormationPlaced);
            ctx.Bus.Unsubscribe<TribulationLightningTelegraphEvent>(OnTribulationLightning);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_chargingTimers.Count > 0)
            {
                _chargingKeysBuffer.Clear();
                foreach (var kv in _chargingTimers) _chargingKeysBuffer.Add(kv.Key);
                for (int i = 0; i < _chargingKeysBuffer.Count; i++)
                {
                    int actorId = _chargingKeysBuffer[i];
                    float elapsed = _chargingTimers[actorId] + dt;
                    _chargingTimers[actorId] = elapsed;
                    if (elapsed >= 0.22f && !_chargeBurstSpawned.Contains(actorId))
                    {
                        _chargeBurstSpawned.Add(actorId);
                        Transform actor = FindActorTransform(new EntityId(actorId));
                        if (actor != null)
                        {
                            SpawnBurst(actor.position + Vector3.up * 0.25f, new Color(0.35f, 0.85f, 1.0f), 0.48f);
                        }
                    }
                }
            }

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var item = _active[i];
                item.Remaining -= dt;
                float t = 1f - Mathf.Clamp01(item.Remaining / Mathf.Max(0.01f, item.Duration));
                float maxAlpha = item.IsFormation ? 0.42f : 0.60f;
                float alpha = (1f - (t * t)) * maxAlpha;

                if (item.MoveVelocity != Vector3.zero)
                {
                    item.Go.transform.position += item.MoveVelocity * dt;
                }

                if (item.RingTransform != null)
                {
                    if (item.IsFormation)
                    {
                        item.RingTransform.localScale = new Vector3(3.1f, 3.1f, 3.1f);
                        item.RingTransform.Rotate(Vector3.up, dt * 55f, Space.Self);
                        if (item.InnerRingTransform != null)
                        {
                            item.InnerRingTransform.gameObject.SetActive(true);
                            item.InnerRingTransform.Rotate(Vector3.up, -dt * 95f, Space.Self);
                        }
                    }
                    else
                    {
                        float maxScale = item.IsLightning ? 3.8f : (item.IsSlash ? 2.1f : 2.5f);
                        float s = Mathf.Lerp(0.35f, maxScale, t);
                        item.RingTransform.localScale = new Vector3(s, s, s);
                        if (item.InnerRingTransform != null) item.InnerRingTransform.gameObject.SetActive(false);
                    }

                    if (item.RingRenderer != null && item.RingRenderer.material != null)
                    {
                        SetFadeColor(item.RingRenderer.material, item.BaseColor, alpha);
                    }
                }

                if (item.SlashTransform != null && item.SlashTransform.gameObject.activeSelf)
                {
                    float slashScale = Mathf.Lerp(0.65f, 1.85f, t);
                    item.SlashTransform.localScale = new Vector3(slashScale, 1f, slashScale);
                    if (item.SlashRenderer != null && item.SlashRenderer.material != null)
                    {
                        SetFadeColor(item.SlashRenderer.material, item.BaseColor * 1.4f, alpha);
                    }
                }

                if (item.ArcOrBoltLine != null && item.ArcOrBoltLine.enabled)
                {
                    Color c = item.ArcOrBoltLine.startColor;
                    c.a = alpha;
                    item.ArcOrBoltLine.startColor = c;
                    item.ArcOrBoltLine.endColor = c;
                }

                if (item.Remaining <= 0f)
                {
                    if (item.ArcOrBoltLine != null) item.ArcOrBoltLine.enabled = false;
                    if (item.SlashTransform != null) item.SlashTransform.gameObject.SetActive(false);
                    item.MoveVelocity = Vector3.zero;
                    item.Go.SetActive(false);
                    _active.RemoveAt(i);
                    _available.Enqueue(item);
                }
            }

            for (int i = _activePrefabs.Count - 1; i >= 0; i--)
            {
                var item = _activePrefabs[i];
                item.Remaining -= dt;
                if (item.Remaining <= 0f)
                {
                    if (item.Instance != null) item.Instance.SetActive(false);
                    _activePrefabs.RemoveAt(i);
                    if (item.PrefabKey != null && _prefabPools.TryGetValue(item.PrefabKey, out var q))
                    {
                        q.Enqueue(item);
                    }
                }
            }
        }

        private static bool IsBasicAttackId(string techniqueId)
        {
            return string.IsNullOrEmpty(techniqueId)
                || techniqueId == "tech_enemy_claw"
                || techniqueId == "tech_basic_attack"
                || techniqueId == "tech_primary_baoshu";
        }

        private static bool IsTechniqueVfxAttack(string techniqueId, ResolvedTechniqueStats stats)
        {
            return !IsBasicAttackId(techniqueId);
        }

        private void OnAttackExecution(AttackExecutionRequestedEvent evt)
        {
            if (!IsTechniqueVfxAttack(evt.TechniqueId, evt.Stats))
            {
                _activeTechniqueAttackers.Remove(evt.AttackerId.Value);
                return;
            }

            _activeTechniqueAttackers.Add(evt.AttackerId.Value);
            Transform attacker = FindActorTransform(evt.AttackerId);
            if (attacker == null) return;

            bool isOvercharged = evt.Stats.IsOvercharged;
            Color slashColor = isOvercharged
                ? new Color(0.95f, 0.28f, 0.85f)
                : new Color(1.0f, 0.78f, 0.25f);

            Vector3 spawnPos = attacker.position + Vector3.up * 1.05f + attacker.forward * 0.65f;
            Quaternion rot = attacker.rotation * Quaternion.Euler(0f, 0f, Random.Range(-28f, 28f));
            SpawnBurst(spawnPos, slashColor, 0.34f, isSlash: true, rotation: rot, velocity: attacker.forward * 6.5f);
        }

        private void OnCombatStateChanged(CombatStateChangedEvent evt)
        {
            if (evt.NewState == CombatState.Charging)
            {
                if (!IsBasicAttackId(evt.TechniqueId))
                {
                    _chargingTimers[evt.ActorId.Value] = 0f;
                    _chargeBurstSpawned.Remove(evt.ActorId.Value);
                }
                return;
            }

            _chargingTimers.Remove(evt.ActorId.Value);
            _chargeBurstSpawned.Remove(evt.ActorId.Value);
            if (evt.NewState == CombatState.Idle || evt.NewState == CombatState.Staggered)
            {
                _activeTechniqueAttackers.Remove(evt.ActorId.Value);
            }
        }

        private void OnHitResolved(HitResolvedEvent evt)
        {
            if (evt.Nature == DamageNature.DirectHit)
            {
                bool isTechniqueHit = evt.TechniqueId == "liushen_barrier_strike"
                    || _activeTechniqueAttackers.Contains(evt.AttackerId.Value);
                if (!isTechniqueHit) return;

                Vector3 dir = evt.KnockbackDirection.sqrMagnitude > 0.01f ? evt.KnockbackDirection.normalized : Vector3.forward;
                Quaternion rot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, Random.Range(-35f, 35f));
                SpawnPrefabOrFallback(directHitVfxPrefab, evt.HitPoint, new Color(1.0f, 0.55f, 0.16f), 0.75f, 0.42f, isSlash: true, rotation: rot);
            }
            else
            {
                SpawnPrefabOrFallback(periodicFieldVfxPrefab, evt.HitPoint, new Color(0.95f, 0.80f, 0.30f), 0.75f, 0.40f);
            }
        }

        private void OnFormationPlaced(FormationPlacedEvent evt)
        {
            SpawnPrefabOrFallback(formationVfxPrefab, evt.Center + Vector3.up * 0.15f, new Color(0.90f, 0.76f, 0.28f), 1.4f, Mathf.Clamp(evt.Duration, 1.5f, 6f), isFormation: true);
        }

        private void OnTribulationLightning(TribulationLightningTelegraphEvent evt)
        {
            SpawnPrefabOrFallback(tribulationLightningVfxPrefab, evt.StrikePosition, new Color(0.45f, 0.85f, 1.0f), 1.2f, 0.65f, isLightning: true);
        }

        private void SpawnPrefabOrFallback(
            GameObject prefab,
            Vector3 position,
            Color fallbackColor,
            float prefabDuration,
            float fallbackDuration,
            bool isSlash = false,
            bool isFormation = false,
            bool isLightning = false,
            Quaternion? rotation = null)
        {
            if (prefab == null)
            {
                SpawnBurst(position, fallbackColor, fallbackDuration, isSlash, isFormation, isLightning, rotation);
                return;
            }

            if (!_prefabPools.TryGetValue(prefab, out var queue))
            {
                queue = new Queue<PooledPrefabInstance>();
                _prefabPools[prefab] = queue;
            }

            PooledPrefabInstance item = queue.Count > 0 ? queue.Dequeue() : null;
            if (item == null || item.Instance == null)
            {
                var instance = Instantiate(prefab, transform);
                instance.name = $"{prefab.name}_Pooled";
                item = new PooledPrefabInstance
                {
                    PrefabKey = prefab,
                    Instance = instance,
                    Particles = instance.GetComponentsInChildren<ParticleSystem>(true)
                };
            }

            item.Instance.transform.position = position;
            item.Instance.SetActive(true);
            item.Remaining = prefabDuration;
            if (item.Particles != null)
            {
                for (int i = 0; i < item.Particles.Length; i++)
                {
                    var ps = item.Particles[i];
                    if (ps == null) continue;
                    ps.Clear(true);
                    ps.Play(true);
                }
            }

            _activePrefabs.Add(item);
        }

        public void SpawnBurst(
            Vector3 position,
            Color color,
            float duration,
            bool isSlash = false,
            bool isFormation = false,
            bool isLightning = false,
            Quaternion? rotation = null,
            Vector3 velocity = default)
        {
            PooledBurst burst = _available.Count > 0 ? _available.Dequeue() : CreateBurstObject();
            burst.Go.transform.position = position;
            burst.Go.transform.rotation = rotation ?? Quaternion.identity;
            burst.Duration = duration;
            burst.Remaining = duration;
            burst.BaseColor = color;
            burst.MoveVelocity = velocity;
            burst.IsFormation = isFormation;
            burst.IsLightning = isLightning;
            burst.IsSlash = isSlash;

            if (burst.RingRenderer != null && burst.RingRenderer.material != null)
            {
                SetFadeColor(burst.RingRenderer.material, color, isFormation ? 0.42f : 0.60f);
            }

            if (burst.SlashTransform != null)
            {
                burst.SlashTransform.gameObject.SetActive(isSlash);
                if (isSlash && burst.SlashRenderer != null && burst.SlashRenderer.material != null)
                {
                    SetFadeColor(burst.SlashRenderer.material, color * 1.5f, 0.60f);
                }
            }

            if (burst.ArcOrBoltLine != null)
            {
                if (isLightning) ConfigureLightningBolt(burst.ArcOrBoltLine, color);
                else burst.ArcOrBoltLine.enabled = false;
            }

            if (burst.Particles != null)
            {
                var main = burst.Particles.main;
                main.startColor = color * 1.4f;
                burst.Particles.Clear();
                burst.Particles.Play();
            }

            burst.Go.SetActive(true);
            _active.Add(burst);
        }

        private Transform FindActorTransform(EntityId id)
        {
            if (_actorCache.TryGetValue(id.Value, out var cached) && cached != null)
                return cached;

            var tags = FindObjectsByType<EntityActorTag>(FindObjectsSortMode.None);
            for (int i = 0; i < tags.Length; i++)
            {
                if (tags[i] == null) continue;
                _actorCache[tags[i].Id.Value] = tags[i].transform;
                if (tags[i].Id == id) return tags[i].transform;
            }
            return null;
        }

        private static void ConfigureLightningBolt(LineRenderer line, Color color)
        {
            line.enabled = true;
            line.useWorldSpace = false;
            line.positionCount = 10;
            line.startWidth = 0.35f;
            line.endWidth = 0.10f;
            line.startColor = Color.white;
            line.endColor = color * 2.5f;
            for (int i = 0; i < 10; i++)
            {
                float t = i / 9f;
                float y = Mathf.Lerp(18f, 0f, t);
                float jitter = i == 0 || i == 9 ? 0f : 1.15f;
                line.SetPosition(i, new Vector3(Random.Range(-jitter, jitter), y, Random.Range(-jitter, jitter)));
            }
        }

        private static void SetFadeColor(Material mat, Color color, float alpha)
        {
            Color c = new Color(color.r, color.g, color.b, Mathf.Clamp01(alpha));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * (2.2f * alpha));
        }

        private Material CreateAdditiveVfxMaterial()
        {
            Shader s = _particleShader ?? _litShader;
            var mat = new Material(s);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            return mat;
        }

        private PooledBurst CreateBurstObject()
        {
            var go = new GameObject("VfxBurst_Pooled");
            go.transform.SetParent(transform, false);

            // Hollow Torus Shockwave Ring (replaces solid cylinder disc)
            var ring = new GameObject("ShockwaveTorus");
            ring.transform.SetParent(go.transform, false);
            var ringMf = ring.AddComponent<MeshFilter>();
            ringMf.sharedMesh = ProceduralMeshLibrary.GetTorusRingMesh();
            var ringRenderer = ring.AddComponent<MeshRenderer>();
            ringRenderer.sharedMaterial = CreateAdditiveVfxMaterial();

            // Sculpted Crescent Slash Wave Mesh
            var slash = new GameObject("CrescentSlashWave");
            slash.transform.SetParent(go.transform, false);
            var slashMf = slash.AddComponent<MeshFilter>();
            slashMf.sharedMesh = ProceduralMeshLibrary.GetCrescentSlashMesh();
            var slashRenderer = slash.AddComponent<MeshRenderer>();
            slashRenderer.sharedMaterial = CreateAdditiveVfxMaterial();
            slash.SetActive(false);

            // Inner Rotating Diamond for Formations
            var innerRing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            innerRing.name = "InnerRuneDiamond";
            innerRing.transform.SetParent(go.transform, false);
            innerRing.transform.localScale = new Vector3(1.8f, 0.03f, 1.8f);
            innerRing.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            Destroy(innerRing.GetComponent<Collider>());
            var innerRenderer = innerRing.GetComponent<Renderer>();
            if (innerRenderer != null)
            {
                var iMat = CreateAdditiveVfxMaterial();
                SetFadeColor(iMat, new Color(0.95f, 0.78f, 0.25f), 0.40f);
                innerRenderer.material = iMat;
            }
            innerRing.SetActive(false);

            var line = go.AddComponent<LineRenderer>();
            line.enabled = false;
            if (_particleShader != null)
            {
                line.material = new Material(_particleShader);
            }

            // Stretched High-Energy Spark Particles
            var psGo = new GameObject("Sparks");
            psGo.transform.SetParent(go.transform, false);
            var ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.42f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 11.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.gravityModifier = 0.45f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 36) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;

            var psRenderer = psGo.GetComponent<ParticleSystemRenderer>();
            if (psRenderer != null)
            {
                psRenderer.renderMode = ParticleSystemRenderMode.Stretch;
                psRenderer.lengthScale = 3.2f;
                psRenderer.sharedMaterial = CreateAdditiveVfxMaterial();
            }

            go.SetActive(false);
            return new PooledBurst
            {
                Go = go,
                Particles = ps,
                RingRenderer = ringRenderer,
                RingTransform = ring.transform,
                InnerRingTransform = innerRing.transform,
                SlashRenderer = slashRenderer,
                SlashTransform = slash.transform,
                ArcOrBoltLine = line
            };
        }
    }
}
