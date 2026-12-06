using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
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
        [SerializeField] private int maxActiveBeasts = 26;
        [SerializeField] private int minVillageOutskirtBeasts = 12;
        [SerializeField] private int maxVillageOutskirtBeasts = 18;
        [SerializeField] private float villageOutskirtMinRadius = 38f;
        [SerializeField] private float villageOutskirtMaxRadius = 92f;
        [SerializeField] private float spawnInterval = 4f;
        [SerializeField] private float minRadiusFromVillage = 38f;
        [SerializeField] private float maxRadiusFromVillage = 320f;

        [Header("Dual-Sided Ecology Ratios (GEMINI.md Section 8)")]
        [SerializeField] [Range(0f, 1f)] private float friendlyHighIqBeastRatio = 0.28f;
        [SerializeField] private int maxActiveEvilNpcs = 4;

        [Header("External 3D Monster Prefabs (Quaternius / RPG Monster Duo / Rock Golem)")]
        [SerializeField] private GameObject[] monsterVisualPrefabs;

        private static readonly string[] ForestLakeBeasts = { "靈湖玄龜", "青鱗莽牛", "蒼林狻猊" };
        private static readonly string[] VolcanicLavaBeasts = { "熔岩炎獸", "赤焰凶獸", "火山鐵猿" };
        private static readonly string[] GlacialSnowBeasts = { "雪原冰狼", "太古雪猿", "冰原翼虎" };
        private static readonly string[] DesertRuinBeasts = { "荒漠石傀儡", "沙海魔蠍", "大荒凶狼" };
        private static readonly string[] CentralValleyBeasts = { "大荒凶狼", "青鱗莽牛", "太古遺種・狻猊幼獸" };
        private static readonly string[] EvilNpcTitles = { "血煞邪修", "禁區走狗", "大荒劫掠者", "叛道散修" };

        private static bool IsHighIntelligenceSpecies(string beastName)
        {
            return beastName == "靈湖玄龜"
                   || beastName == "蒼林狻猊"
                   || beastName == "太古雪猿"
                   || beastName == "太古遺種・狻猊幼獸";
        }

        private static string PickBiomeBeastName(Vector3 pos)
        {
            if (pos.z > 130f) return GlacialSnowBeasts[Random.Range(0, GlacialSnowBeasts.Length)];
            if (pos.z < -70f) return DesertRuinBeasts[Random.Range(0, DesertRuinBeasts.Length)];
            if (pos.x < -40f) return VolcanicLavaBeasts[Random.Range(0, VolcanicLavaBeasts.Length)];
            if (pos.x > 40f) return ForestLakeBeasts[Random.Range(0, ForestLakeBeasts.Length)];
            return CentralValleyBeasts[Random.Range(0, CentralValleyBeasts.Length)];
        }

        private readonly List<GameObject> _activeBeasts = new List<GameObject>();
        private readonly List<GameObject> _activeEvilNpcs = new List<GameObject>();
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

            // Spawn initial batch: 12~18 beasts around Stone Village outskirts + 4 deeper wilderness beasts
            for (int i = 0; i < minVillageOutskirtBeasts; i++)
            {
                SpawnRandomBeast(forceVillageOutskirts: true);
            }
            for (int i = 0; i < 4; i++)
            {
                SpawnRandomBeast(forceVillageOutskirts: false);
            }
            for (int i = 0; i < 2; i++)
            {
                SpawnMaliciousWildernessNpc();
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
            for (int i = _activeEvilNpcs.Count - 1; i >= 0; i--)
            {
                if (_activeEvilNpcs[i] == null) _activeEvilNpcs.RemoveAt(i);
            }

            if (_activeBeasts.Count >= maxActiveBeasts
                && CountVillageOutskirtBeasts() >= minVillageOutskirtBeasts
                && _activeEvilNpcs.Count >= maxActiveEvilNpcs) return;

            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f)
            {
                _spawnTimer = spawnInterval;
                int outskirtCount = CountVillageOutskirtBeasts();
                if (outskirtCount < minVillageOutskirtBeasts)
                {
                    SpawnRandomBeast(forceVillageOutskirts: true);
                }
                else if (_activeEvilNpcs.Count < maxActiveEvilNpcs && Random.value < 0.30f)
                {
                    SpawnMaliciousWildernessNpc();
                }
                else if (_activeBeasts.Count < maxActiveBeasts)
                {
                    bool needOutskirt = outskirtCount < maxVillageOutskirtBeasts && Random.value < 0.65f;
                    SpawnRandomBeast(forceVillageOutskirts: needOutskirt);
                }
            }
        }

        private int CountVillageOutskirtBeasts()
        {
            int count = 0;
            for (int i = 0; i < _activeBeasts.Count; i++)
            {
                var go = _activeBeasts[i];
                if (go == null) continue;
                float d = new Vector2(go.transform.position.x, go.transform.position.z).magnitude;
                if (d <= villageOutskirtMaxRadius + 8f) count++;
            }
            return count;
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

        private void SpawnRandomBeast(bool forceVillageOutskirts = false)
        {
            if (_combatLoop == null) _combatLoop = FindFirstObjectByType<CombatLoopController>();

            float angle = Random.Range(0f, Mathf.PI * 2f);
            float dist = forceVillageOutskirts
                ? Random.Range(villageOutskirtMinRadius, villageOutskirtMaxRadius)
                : Random.Range(villageOutskirtMaxRadius + 8f, maxRadiusFromVillage);
            Vector3 pos = new Vector3(Mathf.Cos(angle) * dist, 1.0f, Mathf.Sin(angle) * dist);

            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                pos.y = terrain.SampleHeight(pos) + terrain.transform.position.y + 1.05f;
            }

            int realmLevel = ComputeSpawnRealmLevel(pos);
            string beastName = PickBiomeBeastName(pos);
            bool isHighIq = IsHighIntelligenceSpecies(beastName);
            bool isFriendly = isHighIq && Random.value < friendlyHighIqBeastRatio;
            BeastIntelligenceTier iqTier = isHighIq ? BeastIntelligenceTier.HighIntelligence : BeastIntelligenceTier.Feral;
            DispositionAlignment disposition = isFriendly ? DispositionAlignment.Friendly : DispositionAlignment.Malicious;
            float scale = 0.85f + realmLevel * 0.05f;

            var beast = new GameObject(isFriendly ? $"FriendlyBeast_{beastName}_R{realmLevel}" : $"WildBeast_{beastName}_R{realmLevel}");
            beast.transform.SetParent(transform, false);
            beast.transform.localScale = Vector3.one * scale;

            var col = beast.AddComponent<CapsuleCollider>();
            col.height = 2.0f;
            col.radius = 0.55f;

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
            tag.ConfigureActor(ActorRole.Beast, realmLevel, string.Empty, isFriendly ? $"{beastName}・友善" : beastName);
            tag.ConfigureEcology(disposition, iqTier);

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

        private void SpawnMaliciousWildernessNpc()
        {
            if (_combatLoop == null) _combatLoop = FindFirstObjectByType<CombatLoopController>();

            float angle = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(46f, 115f);
            Vector3 pos = new Vector3(Mathf.Cos(angle) * dist, 0.2f, Mathf.Sin(angle) * dist);

            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                pos.y = terrain.SampleHeight(pos) + terrain.transform.position.y + 0.1f;
            }

            int realmLevel = Mathf.Clamp(ComputeSpawnRealmLevel(pos) + 1, 1, 5);
            string title = EvilNpcTitles[Random.Range(0, EvilNpcTitles.Length)];
            string npcKey = $"npc_evil_{System.Guid.NewGuid().ToString("N").Substring(0, 6)}";

            var npc = new GameObject($"MaliciousNPC_{title}_{npcKey}");
            npc.transform.SetParent(transform, false);
            npc.transform.position = pos;

            var col = npc.AddComponent<CapsuleCollider>();
            col.height = 1.9f;
            col.radius = 0.42f;
            col.center = new Vector3(0f, 0.95f, 0f);

            ProceduralModelFactory.BuildStylizedHumanoid(
                npc.transform,
                $"Procedural_{npcKey}",
                HumanoidStyle.HunterBronze,
                new Color(0.28f, 0.08f, 0.12f),
                new Color(0.65f, 0.16f, 0.18f),
                _litShader,
                withAuraRing: false);

            var tag = npc.AddComponent<EntityActorTag>();
            tag.ConfigureActor(ActorRole.Npc, realmLevel, npcKey, title);
            tag.ConfigureEcology(DispositionAlignment.Malicious, BeastIntelligenceTier.HighIntelligence);

            npc.AddComponent<HurtboxTarget>();
            npc.AddComponent<HitboxDriver>();
            npc.AddComponent<EnemyOverheadTag>();

            _combatLoop?.RegisterDynamicNpc(tag);
            _activeEvilNpcs.Add(npc);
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
