using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Systems;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Engine
{
    /// <summary>
    /// Manages three separate Era worlds (DaHuang, Beidou, Kunlun) and the River of Time traversal dimension.
    /// </summary>
    public sealed class WorldSceneStreamer : MonoBehaviour
    {
        [Header("Separate World Roots")]
        [SerializeField] private GameObject daHuangWorldRoot;
        [SerializeField] private GameObject beidouWorldRoot;
        [SerializeField] private GameObject kunlunWorldRoot;
        [SerializeField] private GameObject riverOfTimeWorldRoot;

        [Header("Era Spawn Anchors")]
        [SerializeField] private Transform daHuangAnchor;
        [SerializeField] private Transform beidouAnchor;
        [SerializeField] private Transform kunlunAnchor;
        [SerializeField] private Transform riverAnchor;

        [Header("World Map Data Assets")]
        [SerializeField] private List<WorldNodeSO> worldNodes = new List<WorldNodeSO>();
        [SerializeField] private CombatLoopController combatLoop;

        private WorldMapSystem _worldMapSystem;
        private KarmaSystem _karmaSystem;
        private RiverOfTimeSystem _riverSystem;
        private readonly Dictionary<string, KarmaEventSO> _karmaEvents = new Dictionary<string, KarmaEventSO>();
        private readonly Dictionary<string, EraRealm> _nodeEras = new Dictionary<string, EraRealm>
        {
            { "node_dahuang", EraRealm.DaHuang },
            { "node_beidou", EraRealm.Beidou },
            { "node_kunlun", EraRealm.Kunlun }
        };

        private float _availableCultivationExp = 0f;
        private string _loadedAdditiveScene;

        public WorldMapSystem WorldMap => _worldMapSystem;
        public KarmaSystem Karma => _karmaSystem;
        public RiverOfTimeSystem RiverOfTime => _riverSystem;
        public float AvailableCultivationExp => _availableCultivationExp;

        private void Start()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return;

            if (combatLoop == null) combatLoop = GetComponent<CombatLoopController>();

            var nodes = worldNodes != null && worldNodes.Count > 0 ? worldNodes : CreateDefaultNodes();
            _worldMapSystem = new WorldMapSystem(ctx.Bus, ctx.StateStore, nodes);
            _karmaSystem = new KarmaSystem(ctx.Bus, ctx.StateStore);
            _riverSystem = new RiverOfTimeSystem(ctx.Clock, ctx.Bus, ctx.StateStore);

            ctx.StateStore.SetIdentity(
                ctx.StateStore.Snapshot.OriginId,
                ctx.StateStore.Snapshot.ConstitutionId,
                EraRealm.DaHuang,
                "node_dahuang",
                ctx.StateStore.Snapshot.LifespanRemainingYears);

            ActivateOnlyWorld(daHuangWorldRoot);
            ApplyEraAtmosphere(EraRealm.DaHuang, isRiver: false);

            ctx.Bus.Subscribe<UiTravelNodeRequestEvent>(OnUiTravelRequest);
            ctx.Bus.Subscribe<CompleteRiverCrossingRequestEvent>(OnCompleteCrossingRequest);
            ctx.Bus.Subscribe<UiKarmaChoiceRequestEvent>(OnUiKarmaChoiceRequest);
            ctx.Bus.Subscribe<WorldNodeTravelRequestedEvent>(OnTravelRequested);
            ctx.Bus.Subscribe<RiverOfTimeBacklashEvent>(OnRiverBacklash);
            ctx.Bus.Subscribe<OnSamsaraResetEvent>(OnSamsaraReset);
            ctx.Bus.Subscribe<UiRestartRunRequestEvent>(OnUiRestartRun);
            ctx.Bus.Subscribe<GameLoadedEvent>(OnGameLoaded);
        }

        private void OnDestroy()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return;
            ctx.Bus.Unsubscribe<UiTravelNodeRequestEvent>(OnUiTravelRequest);
            ctx.Bus.Unsubscribe<CompleteRiverCrossingRequestEvent>(OnCompleteCrossingRequest);
            ctx.Bus.Unsubscribe<UiKarmaChoiceRequestEvent>(OnUiKarmaChoiceRequest);
            ctx.Bus.Unsubscribe<WorldNodeTravelRequestedEvent>(OnTravelRequested);
            ctx.Bus.Unsubscribe<RiverOfTimeBacklashEvent>(OnRiverBacklash);
            ctx.Bus.Unsubscribe<OnSamsaraResetEvent>(OnSamsaraReset);
            ctx.Bus.Unsubscribe<UiRestartRunRequestEvent>(OnUiRestartRun);
            ctx.Bus.Unsubscribe<GameLoadedEvent>(OnGameLoaded);
        }

        private void Update()
        {
            _riverSystem?.Tick(ref _availableCultivationExp);

            if (Keyboard.current == null) return;

            // Press R to add River of Time traversal exp reserve (meditation & realm breakthrough handled by ProgressionLoopController)
            if (Keyboard.current.rKey.wasPressedThisFrame)
            {
                _availableCultivationExp += 120f;
            }

            // Press Enter while inside the River of Time to descend into the target Era
            if (_riverSystem != null && _riverSystem.IsInRiver && Keyboard.current.enterKey.wasPressedThisFrame)
            {
                _riverSystem.CompleteCrossing();
            }
        }

        public void RegisterKarmaEvent(KarmaEventSO evt)
        {
            if (evt != null && !string.IsNullOrEmpty(evt.Id))
            {
                _karmaEvents[evt.Id] = evt;
            }
        }

        private void OnUiTravelRequest(UiTravelNodeRequestEvent evt)
        {
            if (_riverSystem == null || !_nodeEras.TryGetValue(evt.TargetNodeId, out var targetEra)) return;
            if (GameRuntimeContext.Instance != null && GameRuntimeContext.Instance.StateStore.Snapshot.CurrentNodeId == evt.TargetNodeId)
            {
                return;
            }

            if (_riverSystem.TryEnterRiver(targetEra, evt.TargetNodeId, ref _availableCultivationExp))
            {
                ActivateOnlyWorld(riverOfTimeWorldRoot);
                TeleportPlayerTo(riverAnchor);
                ApplyEraAtmosphere(targetEra, isRiver: true);
            }
        }

        private void OnCompleteCrossingRequest(CompleteRiverCrossingRequestEvent evt)
        {
            _riverSystem?.CompleteCrossing();
        }

        private void OnUiKarmaChoiceRequest(UiKarmaChoiceRequestEvent evt)
        {
            if (_karmaEvents.TryGetValue(evt.EventId, out var so))
            {
                _karmaSystem?.ApplyChoice(so, evt.ChoiceIndex);
            }
        }

        private void OnTravelRequested(WorldNodeTravelRequestedEvent evt)
        {
            GameObject targetRoot = evt.TargetEra switch
            {
                EraRealm.DaHuang => daHuangWorldRoot,
                EraRealm.Beidou => beidouWorldRoot,
                EraRealm.Kunlun => kunlunWorldRoot,
                _ => daHuangWorldRoot
            };
            Transform anchor = evt.TargetEra switch
            {
                EraRealm.DaHuang => daHuangAnchor,
                EraRealm.Beidou => beidouAnchor,
                EraRealm.Kunlun => kunlunAnchor,
                _ => daHuangAnchor
            };

            ActivateOnlyWorld(targetRoot);
            TeleportPlayerTo(anchor);
            ApplyEraAtmosphere(evt.TargetEra, isRiver: false);

            if (!string.IsNullOrEmpty(evt.SceneName) && Application.CanStreamedLevelBeLoaded(evt.SceneName))
            {
                if (!string.IsNullOrEmpty(_loadedAdditiveScene)) SceneManager.UnloadSceneAsync(_loadedAdditiveScene);
                _loadedAdditiveScene = evt.SceneName;
                SceneManager.LoadSceneAsync(evt.SceneName, LoadSceneMode.Additive);
            }
        }

        private void OnRiverBacklash(RiverOfTimeBacklashEvent evt)
        {
            var ctx = GameRuntimeContext.Instance;
            EraRealm currentEra = ctx != null ? ctx.StateStore.Snapshot.CurrentEra : EraRealm.DaHuang;
            GameObject fallbackRoot = currentEra switch
            {
                EraRealm.DaHuang => daHuangWorldRoot,
                EraRealm.Beidou => beidouWorldRoot,
                EraRealm.Kunlun => kunlunWorldRoot,
                _ => daHuangWorldRoot
            };
            Transform fallbackAnchor = currentEra switch
            {
                EraRealm.DaHuang => daHuangAnchor,
                EraRealm.Beidou => beidouAnchor,
                EraRealm.Kunlun => kunlunAnchor,
                _ => daHuangAnchor
            };

            ActivateOnlyWorld(fallbackRoot);
            TeleportPlayerTo(fallbackAnchor);
            ApplyEraAtmosphere(currentEra, isRiver: false);

            if (combatLoop != null && combatLoop.CombatSystem != null)
            {
                var actors = FindObjectsByType<EntityActorTag>(FindObjectsSortMode.None);
                for (int i = 0; i < actors.Length; i++)
                {
                    if (!actors[i].IsPlayer) continue;
                    combatLoop.CombatSystem.SubmitHitReport(new HitReport
                    {
                        AttackerId = EntityId.Invalid,
                        TargetId = actors[i].Id,
                        TechniqueId = "river_of_time_backlash",
                        ResolvedStats = new ResolvedTechniqueStats { DamageMultiplier = 1f, DamageNature = DamageNature.DirectHit },
                        BaseDamage = evt.HealthPenalty,
                        CenterDistanceRatio = 0f,
                        Nature = DamageNature.DirectHit,
                        HitPoint = actors[i].transform.position
                    });
                    break;
                }
            }
        }

        private void OnSamsaraReset(OnSamsaraResetEvent evt)
        {
            ResetToDaHuang();
        }

        private void OnUiRestartRun(UiRestartRunRequestEvent evt)
        {
            ResetToDaHuang();
        }

        private void OnGameLoaded(GameLoadedEvent evt)
        {
            if (!evt.Success) return;
            GameObject targetRoot = evt.LoadedEra switch
            {
                EraRealm.DaHuang => daHuangWorldRoot,
                EraRealm.Beidou => beidouWorldRoot,
                EraRealm.Kunlun => kunlunWorldRoot,
                _ => daHuangWorldRoot
            };
            Transform anchor = evt.LoadedEra switch
            {
                EraRealm.DaHuang => daHuangAnchor,
                EraRealm.Beidou => beidouAnchor,
                EraRealm.Kunlun => kunlunAnchor,
                _ => daHuangAnchor
            };
            ActivateOnlyWorld(targetRoot);
            TeleportPlayerTo(anchor);
            ApplyEraAtmosphere(evt.LoadedEra, isRiver: false);
        }

        private void ResetToDaHuang()
        {
            _availableCultivationExp = 0f;
            if (!string.IsNullOrEmpty(_loadedAdditiveScene))
            {
                SceneManager.UnloadSceneAsync(_loadedAdditiveScene);
                _loadedAdditiveScene = null;
            }
            ActivateOnlyWorld(daHuangWorldRoot);
            TeleportPlayerTo(daHuangAnchor);
            ApplyEraAtmosphere(EraRealm.DaHuang, isRiver: false);
        }

        private void ActivateOnlyWorld(GameObject activeRoot)
        {
            if (daHuangWorldRoot != null) daHuangWorldRoot.SetActive(daHuangWorldRoot == activeRoot);
            if (beidouWorldRoot != null) beidouWorldRoot.SetActive(beidouWorldRoot == activeRoot);
            if (kunlunWorldRoot != null) kunlunWorldRoot.SetActive(kunlunWorldRoot == activeRoot);
            if (riverOfTimeWorldRoot != null) riverOfTimeWorldRoot.SetActive(riverOfTimeWorldRoot == activeRoot);
        }

        private static void TeleportPlayerTo(Transform anchor)
        {
            if (anchor == null) return;
            var actors = FindObjectsByType<EntityActorTag>(FindObjectsSortMode.None);
            for (int i = 0; i < actors.Length; i++)
            {
                if (!actors[i].IsPlayer) continue;
                var cc = actors[i].GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                actors[i].transform.position = anchor.position;
                if (cc != null) cc.enabled = true;
                break;
            }
        }

        private static void ApplyEraAtmosphere(EraRealm era, bool isRiver)
        {
            if (isRiver)
            {
                RenderSettings.ambientLight = new Color(0.38f, 0.36f, 0.55f);
                RenderSettings.fogColor = new Color(0.14f, 0.12f, 0.28f);
                if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_SkyTint"))
                    RenderSettings.skybox.SetColor("_SkyTint", new Color(0.35f, 0.28f, 0.65f));
                return;
            }

            RenderSettings.ambientLight = era switch
            {
                EraRealm.DaHuang => new Color(0.58f, 0.46f, 0.30f),
                EraRealm.Beidou => new Color(0.20f, 0.26f, 0.48f),
                EraRealm.Kunlun => new Color(0.26f, 0.45f, 0.42f),
                _ => Color.gray
            };
            RenderSettings.fogColor = era switch
            {
                EraRealm.DaHuang => new Color(0.36f, 0.27f, 0.17f),
                EraRealm.Beidou => new Color(0.06f, 0.09f, 0.18f),
                EraRealm.Kunlun => new Color(0.10f, 0.20f, 0.18f),
                _ => Color.gray
            };
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_SkyTint"))
            {
                Color skyTint = era switch
                {
                    EraRealm.DaHuang => new Color(0.65f, 0.48f, 0.30f),
                    EraRealm.Beidou => new Color(0.12f, 0.18f, 0.38f),
                    EraRealm.Kunlun => new Color(0.22f, 0.45f, 0.42f),
                    _ => Color.gray
                };
                RenderSettings.skybox.SetColor("_SkyTint", skyTint);
            }
        }

        private static List<WorldNodeSO> CreateDefaultNodes()
        {
            var daHuang = ScriptableObject.CreateInstance<WorldNodeSO>();
            daHuang.InitializeIdentity("node_dahuang", "大荒古域・石村");
            JsonUtility.FromJsonOverwrite(@"{""eraRealm"":0,""sceneName"":"""",""connectedNodeIds"":[""node_beidou"",""node_kunlun""]}", daHuang);

            var beidou = ScriptableObject.CreateInstance<WorldNodeSO>();
            beidou.InitializeIdentity("node_beidou", "北斗星域・荒古禁地");
            JsonUtility.FromJsonOverwrite(@"{""eraRealm"":1,""sceneName"":"""",""isForbiddenZone"":true,""connectedNodeIds"":[""node_dahuang"",""node_kunlun""]}", beidou);

            var kunlun = ScriptableObject.CreateInstance<WorldNodeSO>();
            kunlun.InitializeIdentity("node_kunlun", "崑崙場域・煉獄");
            JsonUtility.FromJsonOverwrite(@"{""eraRealm"":2,""sceneName"":"""",""connectedNodeIds"":[""node_dahuang"",""node_beidou""]}", kunlun);

            return new List<WorldNodeSO> { daHuang, beidou, kunlun };
        }
    }
}
