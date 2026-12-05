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
        [SerializeField] private int maxActiveBeasts = 8;
        [SerializeField] private float spawnInterval = 6f;
        [SerializeField] private float minRadiusFromVillage = 38f;
        [SerializeField] private float maxRadiusFromVillage = 140f;

        [Header("External 3D Monster Prefabs (Quaternius / RPG Monster Duo / Rock Golem)")]
        [SerializeField] private GameObject[] monsterVisualPrefabs;

        private static readonly string[] BeastNames =
        {
            "赤焰凶獸", "大荒凶狼", "青鱗莽牛", "太古遺種・狻猊幼獸", "鐵背魔猿", "紫雲翼虎"
        };

        private readonly List<GameObject> _activeBeasts = new List<GameObject>();
        private float _spawnTimer = 1.0f;
        private CombatLoopController _combatLoop;
        private Shader _litShader;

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

        private void SpawnRandomBeast()
        {
            if (_combatLoop == null) _combatLoop = FindFirstObjectByType<CombatLoopController>();

            float angle = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(minRadiusFromVillage, maxRadiusFromVillage);
            Vector3 pos = new Vector3(Mathf.Cos(angle) * dist, 1.0f, Mathf.Sin(angle) * dist);

            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                pos.y = terrain.SampleHeight(pos) + terrain.transform.position.y + 1.05f;
            }

            int realmLevel = Random.Range(1, 11); // 搬血境初期 ~ 化靈境
            string beastName = BeastNames[Random.Range(0, BeastNames.Length)];
            float scale = 0.85f + realmLevel * 0.05f;

            var beast = new GameObject($"WildBeast_{beastName}_R{realmLevel}");
            beast.transform.SetParent(transform, false);
            beast.transform.position = pos;
            beast.transform.localScale = Vector3.one * scale;

            var col = beast.AddComponent<CapsuleCollider>();
            col.height = 2.0f;
            col.radius = 0.55f;

            Color bodyColor = Color.Lerp(new Color(0.24f, 0.16f, 0.14f), new Color(0.45f, 0.12f, 0.18f), realmLevel / 10f);
            bool usedExternalModel = TryAttachExternalMonsterVisual(beast.transform);
            if (!usedExternalModel)
            {
                CreatePart(beast.transform, PrimitiveType.Cylinder, "Torso", Vector3.zero, new Vector3(1.0f, 1.0f, 0.9f), bodyColor);
                CreatePart(beast.transform, PrimitiveType.Cube, "Shoulders", new Vector3(0f, 0.6f, 0f), new Vector3(1.45f, 0.32f, 0.65f), bodyColor * 1.25f);
                CreatePart(beast.transform, PrimitiveType.Cube, "Eyes", new Vector3(0f, 0.72f, 0.44f), new Vector3(0.5f, 0.14f, 0.14f), Color.red, new Color(1f, 0.2f, 0.15f) * 3f);
            }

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
