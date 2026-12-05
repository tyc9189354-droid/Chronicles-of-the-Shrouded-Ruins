using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Engine;
using UnityEngine;

namespace ShroudedRuins.View
{
    /// <summary>
    /// Object-pooled 3D VFX manager with ParticleSystem bursts & glowing shockwave rings.
    /// </summary>
    public sealed class Vfx3DPoolManager : MonoBehaviour
    {
        private sealed class PooledBurst
        {
            public GameObject Go;
            public ParticleSystem Particles;
            public Renderer RingRenderer;
            public Transform RingTransform;
            public float Remaining;
            public float Duration;
        }

        [SerializeField] private int initialPoolSize = 12;

        [Header("External URP VFX Prefabs (e.g. Free Game VFX Collection / Cartoon FX)")]
        [SerializeField] private GameObject directHitVfxPrefab;
        [SerializeField] private GameObject periodicFieldVfxPrefab;
        [SerializeField] private GameObject formationVfxPrefab;
        [SerializeField] private GameObject tribulationLightningVfxPrefab;

        private sealed class PooledPrefabInstance
        {
            public GameObject PrefabKey;
            public GameObject Instance;
            public ParticleSystem[] Particles;
            public float Remaining;
        }

        private readonly Queue<PooledBurst> _available = new Queue<PooledBurst>();
        private readonly List<PooledBurst> _active = new List<PooledBurst>();
        private readonly Dictionary<GameObject, Queue<PooledPrefabInstance>> _prefabPools = new Dictionary<GameObject, Queue<PooledPrefabInstance>>();
        private readonly List<PooledPrefabInstance> _activePrefabs = new List<PooledPrefabInstance>();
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
            ctx.Bus.Subscribe<FormationPlacedEvent>(OnFormationPlaced);
            ctx.Bus.Subscribe<TribulationLightningTelegraphEvent>(OnTribulationLightning);
        }

        private void OnDestroy()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return;
            ctx.Bus.Unsubscribe<HitResolvedEvent>(OnHitResolved);
            ctx.Bus.Unsubscribe<FormationPlacedEvent>(OnFormationPlaced);
            ctx.Bus.Unsubscribe<TribulationLightningTelegraphEvent>(OnTribulationLightning);
        }

        private void Update()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var item = _active[i];
                item.Remaining -= Time.deltaTime;
                float t = 1f - Mathf.Clamp01(item.Remaining / Mathf.Max(0.01f, item.Duration));
                if (item.RingTransform != null)
                {
                    float s = Mathf.Lerp(0.3f, 2.2f, t);
                    item.RingTransform.localScale = new Vector3(s, 0.03f, s);
                }

                if (item.Remaining <= 0f)
                {
                    item.Go.SetActive(false);
                    _active.RemoveAt(i);
                    _available.Enqueue(item);
                }
            }

            for (int i = _activePrefabs.Count - 1; i >= 0; i--)
            {
                var item = _activePrefabs[i];
                item.Remaining -= Time.deltaTime;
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

        private void OnHitResolved(HitResolvedEvent evt)
        {
            if (evt.Nature == DamageNature.DirectHit)
            {
                SpawnPrefabOrFallback(directHitVfxPrefab, evt.HitPoint, new Color(1.0f, 0.55f, 0.15f), 0.75f, 0.45f);
            }
            else
            {
                SpawnPrefabOrFallback(periodicFieldVfxPrefab, evt.HitPoint, new Color(0.95f, 0.80f, 0.30f), 0.75f, 0.45f);
            }
        }

        private void OnFormationPlaced(FormationPlacedEvent evt)
        {
            SpawnPrefabOrFallback(formationVfxPrefab, evt.Center + Vector3.up * 0.2f, new Color(0.85f, 0.72f, 0.25f), 1.4f, 0.6f);
        }

        private void OnTribulationLightning(TribulationLightningTelegraphEvent evt)
        {
            SpawnPrefabOrFallback(tribulationLightningVfxPrefab, evt.StrikeCenter, new Color(0.45f, 0.75f, 1.0f), 1.2f, 0.55f);
        }

        private void SpawnPrefabOrFallback(GameObject prefab, Vector3 position, Color fallbackColor, float prefabDuration, float fallbackDuration)
        {
            if (prefab == null)
            {
                SpawnBurst(position, fallbackColor, fallbackDuration);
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

        public void SpawnBurst(Vector3 position, Color color, float duration)
        {
            PooledBurst burst = _available.Count > 0 ? _available.Dequeue() : CreateBurstObject();
            burst.Go.transform.position = position;
            burst.Duration = duration;
            burst.Remaining = duration;

            if (burst.RingRenderer != null && burst.RingRenderer.material != null)
            {
                burst.RingRenderer.material.color = color;
                burst.RingRenderer.material.SetColor("_EmissionColor", color * 2.5f);
            }

            if (burst.Particles != null)
            {
                var main = burst.Particles.main;
                main.startColor = color;
                burst.Particles.Clear();
                burst.Particles.Play();
            }

            burst.Go.SetActive(true);
            _active.Add(burst);
        }

        private PooledBurst CreateBurstObject()
        {
            var go = new GameObject("VfxBurst_Pooled");
            go.transform.SetParent(transform, false);

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "ShockwaveRing";
            ring.transform.SetParent(go.transform, false);
            ring.transform.localScale = new Vector3(0.5f, 0.03f, 0.5f);
            Destroy(ring.GetComponent<Collider>());

            var ringRenderer = ring.GetComponent<Renderer>();
            if (ringRenderer != null && _litShader != null)
            {
                var mat = new Material(_litShader);
                mat.EnableKeyword("_EMISSION");
                ringRenderer.material = mat;
            }

            var psGo = new GameObject("Sparks");
            psGo.transform.SetParent(go.transform, false);
            var ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.4f;
            main.loop = false;
            main.startLifetime = 0.35f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.gravityModifier = 0.6f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;

            var psRenderer = psGo.GetComponent<ParticleSystemRenderer>();
            if (psRenderer != null && _particleShader != null)
            {
                psRenderer.material = new Material(_particleShader);
            }

            go.SetActive(false);
            return new PooledBurst
            {
                Go = go,
                Particles = ps,
                RingRenderer = ringRenderer,
                RingTransform = ring.transform
            };
        }
    }
}
