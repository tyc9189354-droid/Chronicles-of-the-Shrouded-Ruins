using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Engine;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.View
{
    /// <summary>
    /// Dynamically spawns random wild beasts across DaHuang hunting grounds (outside Stone Village barrier).
    /// Spawned beasts share the exact same combat rules as the player via CombatLoopController.
    /// </summary>
    public sealed class WildBeastSpawner : MonoBehaviour
    {
        [SerializeField] private int maxActiveBeasts = 14;
        [SerializeField] private float spawnInterval = 5f;
        [SerializeField] private float minRadiusFromVillage = 42f;
        [SerializeField] private float maxRadiusFromVillage = 320f;

        [Header("External 3D Monster Prefabs (Quaternius / RPG Monster Duo / Rock Golem)")]
        [SerializeField] private GameObject[] monsterVisualPrefabs;

        private static readonly string[] ForestLakeBeasts = { "靈湖玄龜", "青鱗莽牛", "蒼林狻猊" };
        private static readonly string[] VolcanicLavaBeasts = { "熔岩炎獸", "赤焰凶獸", "火山鐵猿" };
        private static readonly string[] GlacialSnowBeasts = { "雪原冰狼", "太古雪猿", "冰原翼虎" };
        private static readonly string[] DesertRuinBeasts = { "荒漠石傀儡", "沙海魔蠍", "大荒凶狼" };
        private static readonly string[] CentralValleyBeasts = { "大荒凶狼", "青鱗莽牛", "太古遺種・狻猊幼獸" };

        private static string PickBiomeBeastName(Vector3 pos)
        {
            if (pos.z > 130f) return GlacialSnowBeasts[Random.Range(0, GlacialSnowBeasts.Length)];
            if (pos.z < -70f) return DesertRuinBeasts[Random.Range(0, DesertRuinBeasts.Length)];
            if (pos.x < -40f) return VolcanicLavaBeasts[Random.Range(0, VolcanicLavaBeasts.Length)];
            if (pos.x > 40f) return ForestLakeBeasts[Random.Range(0, ForestLakeBeasts.Length)];
            return CentralValleyBeasts[Random.Range(0, CentralValleyBeasts.Length)];
        }

        private readonly List<GameObject> _activeBeasts = new List<GameObject>();
        private float _spawnTimer = 1.0f;
        private CombatLoopController _combatLoop;
        private Shader _litShader;

        private void Awake()
        {
            // Ensure any static scene-placed beasts near Stone Village (< 110m) are clamped to realmless (0)
            var existingActors = FindObjectsByType<EntityActorTag>(FindObjectsSortMode.None);
            for (int i = 0; i < existingActors.Length; i++)
            {
                var actor = existingActors[i];
                if (actor == null || actor.Role != ActorRole.Beast) continue;
                Vector2 p2 = new Vector2(actor.transform.position.x, actor.transform.position.z);
                if (p2.magnitude < 110f && actor.RealmLevel > 0)
                {
                    actor.SetRealmLevel(0);
                }
            }
        }

        private void Start()
        {
            _combatLoop = FindFirstObjectByType<CombatLoopController>();
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            var ctx = GameRuntimeContext.Instance;
            if (ctx != null)
            {
                ctx.Bus.Subscribe<EntityDefeatedEvent>(OnEntityDefeated);
            }

            // Spawn initial batch
            for (int i = 0; i < 4; i++)
            {
                SpawnRandomBeast();
            }
        }

        private void OnDestroy()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx != null)
            {
                ctx.Bus.Unsubscribe<EntityDefeatedEvent>(OnEntityDefeated);
            }
        }

        private void Update()
        {
            for (int i = _activeBeasts.Count - 1; i >= 0; i--)
            {
                if (_activeBeasts[i] == null) _activeBeasts.RemoveAt(i);
            }

            if (_activeBeasts.Count >= maxActiveBeasts) return;

            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f)
            {
                _spawnTimer = spawnInterval;
                SpawnRandomBeast();
            }
        }

        private void OnEntityDefeated(EntityDefeatedEvent evt)
        {
            for (int i = _activeBeasts.Count - 1; i >= 0; i--)
            {
                var go = _activeBeasts[i];
                if (go == null) continue;
                var tag = go.GetComponent<EntityActorTag>();
                if (tag != null && tag.Id == evt.EntityId)
                {
                    _activeBeasts.RemoveAt(i);
                    _combatLoop?.UnregisterDynamicBeast(evt.EntityId);
                    Destroy(go, 4.5f);
                    break;
                }
            }
        }

        private static readonly Vector2[] BiomeCenters =
        {
            new Vector2(145f, 115f),   // 東境・青木靈湖
            new Vector2(-165f, 120f),  // 西境・赤焰熔岩火海
            new Vector2(0f, 255f),     // 北境・太古雪原冰川
            new Vector2(0f, -200f)     // 南境・百斷山荒漠遺跡
        };

        private static int ComputeSpawnRealmLevel(Vector3 pos)
        {
            Vector2 p2 = new Vector2(pos.x, pos.z);
            float distFromVillage = p2.magnitude;

            // Strict Stone Village safe-zone cap: no strong beasts near Stone Village
            if (distFromVillage < 110f)
            {
                return 0;
            }

            float distFactor = Mathf.Clamp01((distFromVillage - 110f) / 240f);

            float minBiomeDist = float.MaxValue;
            for (int i = 0; i < BiomeCenters.Length; i++)
            {
                float d = Vector2.Distance(p2, BiomeCenters[i]);
                if (d < minBiomeDist) minBiomeDist = d;
            }
            float biomeCoreFactor = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20f, 135f, minBiomeDist));

            if (distFromVillage < 160f)
            {
                return Random.value < 0.65f ? 0 : 1;
            }

            float threat = distFactor * 0.65f + biomeCoreFactor * 0.55f;
            return Mathf.Clamp(Mathf.RoundToInt(threat * 11f) + Random.Range(-1, 2), 1, 12);
        }

        private void SpawnRandomBeast()
        {
            if (_combatLoop == null) _combatLoop = FindFirstObjectByType<CombatLoopController>();

            float angle = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(minRadiusFromVillage, maxRadiusFromVillage);
            // Low probability of spawning near Stone Village (< 95m)
            if (dist < 95f && Random.value < 0.80f)
            {
                dist = Random.Range(105f, maxRadiusFromVillage);
            }
            Vector3 pos = new Vector3(Mathf.Cos(angle) * dist, 1.0f, Mathf.Sin(angle) * dist);

            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                pos.y = terrain.SampleHeight(pos) + terrain.transform.position.y + 1.05f;
            }

            int realmLevel = ComputeSpawnRealmLevel(pos);
            string beastName = PickBiomeBeastName(pos);
            float scale = 0.85f + realmLevel * 0.05f;

            var beast = new GameObject($"WildBeast_{beastName}_R{realmLevel}");
            beast.transform.SetParent(transform, false);
            beast.transform.localScale = Vector3.one * scale;

            var col = beast.AddComponent<CapsuleCollider>();
            col.height = 2.0f;
            col.radius = 0.55f;

            Color bodyColor = Color.Lerp(new Color(0.24f, 0.16f, 0.14f), new Color(0.45f, 0.12f, 0.18f), realmLevel / 10f);
            bool usedExternalModel = TryAttachExternalMonsterVisual(beast.transform);
            if (!usedExternalModel)
            {
                ProceduralModelFactory.BuildStylizedBeast(beast.transform, beastName, realmLevel, _litShader);
            }

            if (terrain != null)
            {
                float footOffset = (usedExternalModel ? 1.0f : 0.95f) * scale;
                pos.y = terrain.SampleHeight(pos) + terrain.transform.position.y + footOffset;
            }
            beast.transform.position = pos;

            var tag = beast.AddComponent<EntityActorTag>();
            tag.ConfigureActor(ActorRole.Beast, realmLevel, string.Empty, beastName);

            beast.AddComponent<HurtboxTarget>();
            beast.AddComponent<HitboxDriver>();
            beast.AddComponent<EnemyOverheadTag>();
            if (usedExternalModel && beast.GetComponentInChildren<Animator>() != null)
            {
                beast.AddComponent<CharacterAnimatorBridge>();
            }

            _combatLoop?.RegisterDynamicBeast(tag);
            _activeBeasts.Add(beast);
        }

        private bool TryAttachExternalMonsterVisual(Transform parent)
        {
            if (monsterVisualPrefabs == null || monsterVisualPrefabs.Length == 0) return false;

            var valid = new List<GameObject>();
            for (int i = 0; i < monsterVisualPrefabs.Length; i++)
            {
                if (monsterVisualPrefabs[i] != null) valid.Add(monsterVisualPrefabs[i]);
            }
            if (valid.Count == 0) return false;

            GameObject chosen = valid[Random.Range(0, valid.Count)];
            GameObject visual = Instantiate(chosen, parent, false);
            visual.name = $"ExternalMonster_{chosen.name}";
            visual.transform.localPosition = new Vector3(0f, -1.0f, 0f);
            visual.transform.localRotation = Quaternion.identity;

            foreach (var extraCol in visual.GetComponentsInChildren<Collider>(true))
            {
                Destroy(extraCol);
            }
            return true;
        }

        private void CreatePart(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Color color, Color? emission = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());

            var r = go.GetComponent<Renderer>();
            if (r != null && _litShader != null)
            {
                var mat = new Material(_litShader);
                mat.color = color;
                if (emission.HasValue)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", emission.Value);
                }
                r.material = mat;
            }
        }
    }
}
