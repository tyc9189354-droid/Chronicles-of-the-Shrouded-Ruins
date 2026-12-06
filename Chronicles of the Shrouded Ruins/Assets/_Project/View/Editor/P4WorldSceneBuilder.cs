using System.IO;
using ShroudedRuins.Data;
using ShroudedRuins.Engine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ShroudedRuins.View.Editor
{
    public static class P4WorldSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Graybox_Test.unity";
        private const string GeneratedDir = "Assets/_Project/GeneratedWorld";
        private const string DataAssetsDir = "Assets/_Project/Data/Assets";
        private const string ArtTexturesDir = "Assets/_Project/Art/Textures";
        private const string MixamoPlayerPath = "Assets/_Project/Art/Characters/Player.fbx";
        private const string InputActionsPath = "Assets/SourceFiles/InputSystem/InputSystem_Actions.inputactions";
        private const string VolumeProfilePath = "Assets/SourceFiles/Settings/DefaultVolumeProfile.asset";

        [MenuItem("ShroudedRuins/Build Full P4 World Scene")]
        public static void BuildFullWorldScene()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[P4WorldSceneBuilder] 偵測到目前處於 Play Mode，正在自動停止並於回到 Edit Mode 後建立完整場景...");
                EditorApplication.playModeStateChanged += OnPlayModeStateChangedForBuild;
                EditorApplication.isPlaying = false;
                return;
            }

            if (!Directory.Exists(GeneratedDir)) Directory.CreateDirectory(GeneratedDir);
            if (!Directory.Exists(DataAssetsDir)) Directory.CreateDirectory(DataAssetsDir);
            ExternalAssetIntegrator.EnsureArtDirectories();
            ExternalAssetIntegrator.UpgradeImportedMaterialsToUrp();
            ExternalAssetIntegrator.EnsureDefaultHumanoidAnimatorController();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            // 0. Procedural Skybox, Atmosphere, Fog & URP Volume
            SetupAtmosphereAndVolume();

            // 1. Runtime Context & Systems Coordinators
            var contextGo = new GameObject("GameRuntimeContext");
            contextGo.AddComponent<GameRuntimeContext>();
            var combatLoop = contextGo.AddComponent<CombatLoopController>();
            SetSerializedField(combatLoop, "primaryTechnique", AssetDatabase.LoadAssetAtPath<TechniqueSO>($"{DataAssetsDir}/Techniques/Tech_PrimaryBaoShu.asset"));
            SetSerializedField(combatLoop, "formationTechnique", AssetDatabase.LoadAssetAtPath<TechniqueSO>($"{DataAssetsDir}/Techniques/Tech_FormationArray.asset"));
            SetSerializedField(combatLoop, "enemyAttackTechnique", AssetDatabase.LoadAssetAtPath<TechniqueSO>($"{DataAssetsDir}/Techniques/Tech_EnemyClaw.asset"));
            var tribulationCtrl = contextGo.AddComponent<TribulationController>();
            SetSerializedField(tribulationCtrl, "combatLoop", combatLoop);
            var progLoop = contextGo.AddComponent<ProgressionLoopController>();
            SetSerializedField(progLoop, "combatLoop", combatLoop);
            SetSerializedField(progLoop, "luanGuPath", CreateOrUpdatePathAsset(CultivationPathType.LuanGu, "CultivationPaths/CultivationPath_LuanGu.asset"));
            SetSerializedField(progLoop, "miJingPath", CreateOrUpdatePathAsset(CultivationPathType.MiJing, "CultivationPaths/CultivationPath_MiJing.asset"));
            SetSerializedField(progLoop, "jinHuaPath", CreateOrUpdatePathAsset(CultivationPathType.JinHua, "CultivationPaths/CultivationPath_JinHua.asset"));
            SetSerializedObjectArray(progLoop, "originPool", new Object[]
            {
                AssetDatabase.LoadAssetAtPath<OriginSO>($"{DataAssetsDir}/Origins/Origin_ShiCun.asset"),
                AssetDatabase.LoadAssetAtPath<OriginSO>($"{DataAssetsDir}/Origins/Origin_HuangGuAristocrat.asset"),
                AssetDatabase.LoadAssetAtPath<OriginSO>($"{DataAssetsDir}/Origins/Origin_KunLunExplorer.asset")
            });
            SetSerializedObjectArray(progLoop, "constitutionPool", new Object[]
            {
                AssetDatabase.LoadAssetAtPath<ConstitutionSO>($"{DataAssetsDir}/Constitutions/Constitution_HuangGu.asset"),
                AssetDatabase.LoadAssetAtPath<ConstitutionSO>($"{DataAssetsDir}/Constitutions/Constitution_ZhiZunBone.asset"),
                AssetDatabase.LoadAssetAtPath<ConstitutionSO>($"{DataAssetsDir}/Constitutions/Constitution_FanTi.asset")
            });
            var streamer = contextGo.AddComponent<WorldSceneStreamer>();
            SetSerializedObjectArray(streamer, "worldNodes", new Object[]
            {
                AssetDatabase.LoadAssetAtPath<WorldNodeSO>($"{DataAssetsDir}/WorldNodes/WorldNode_DaHuang.asset"),
                AssetDatabase.LoadAssetAtPath<WorldNodeSO>($"{DataAssetsDir}/WorldNodes/WorldNode_Beidou.asset"),
                AssetDatabase.LoadAssetAtPath<WorldNodeSO>($"{DataAssetsDir}/WorldNodes/WorldNode_Kunlun.asset")
            });

            // 2. View Layer Root
            var viewGo = new GameObject("ViewRoot");
            viewGo.AddComponent<HudController>();
            viewGo.AddComponent<Vfx3DPoolManager>();
            viewGo.AddComponent<SpatialAudioController>();

            // 3. Three Separate Era Worlds + River of Time Dimension (each at local origin, toggled by WorldSceneStreamer)
            var daHuangRoot = new GameObject("WorldRoot_DaHuang");
            Terrain daHuangTerrain = BuildDaHuangTerrain(daHuangRoot.transform, new Color(0.19f, 0.16f, 0.12f), new Color(0.28f, 0.23f, 0.16f));
            float daHuangFloorY = SampleTerrainY(daHuangTerrain, 0f, 0f);
            BuildAmbientParticles(daHuangRoot.transform, new Vector3(0f, daHuangFloorY + 8f, 40f), new Color(0.95f, 0.80f, 0.40f, 0.55f), new Vector3(700f, 24f, 700f));
            var daHuangAnchor = BuildDaHuangZone(daHuangRoot.transform, new Vector3(0f, daHuangFloorY, 0f), litShader, daHuangTerrain);

            // Canonical Stone Village (石村) NPCs from Perfect World
            CreateLiuShenNpc(daHuangRoot.transform, new Vector3(0f, SampleTerrainY(daHuangTerrain, 0f, 14f), 14f), litShader);
            BuildDaHuangBiomes(daHuangRoot.transform, daHuangTerrain, litShader);
            CreateCultivatorNpc(daHuangRoot.transform, "NPC_ShiYunfeng", new Vector3(-7f, SampleTerrainY(daHuangTerrain, -7f, 7f), 7f), new Color(0.72f, 0.68f, 0.58f),
                "npc_shiyunfeng", "老族長・石雲峰", "孩子，村外大荒太古遺種橫行，切記量力而行、守住石村傳承！", litShader, realmLevel: 5);
            CreateCultivatorNpc(daHuangRoot.transform, "NPC_ShiLinhu", new Vector3(5.5f, SampleTerrainY(daHuangTerrain, 5.5f, 26f), 26f), new Color(0.78f, 0.42f, 0.24f),
                "npc_shilinhu", "狩獵隊長・石林虎", "狩獵隊正要出村獵殺凶獸，可要隨我們同往大荒深處歷練？", litShader, scaleMult: 1.15f, realmLevel: 6);
            CreateCultivatorNpc(daHuangRoot.transform, "NPC_ShiHao", new Vector3(-4.5f, SampleTerrainY(daHuangTerrain, -4.5f, 4.5f), 4.5f), new Color(0.95f, 0.78f, 0.28f),
                "npc_shihao", "少年石昊（小不點）", "石村之外大荒凶險，先喝一碗獸奶再與我一同狩獵太古遺種吧！", litShader, scaleMult: 0.82f, realmLevel: 4);
            CreateCultivatorNpc(daHuangRoot.transform, "NPC_ErMeng", new Vector3(6.5f, SampleTerrainY(daHuangTerrain, 6.5f, 5f), 5f), new Color(0.65f, 0.52f, 0.35f),
                "npc_ermeng", "石村・二猛", "等我們修成搬血境極境，也要走出大荒看看外面的浩瀚天地！", litShader, scaleMult: 0.90f, realmLevel: 2);
            CreateCultivatorNpc(daHuangRoot.transform, "NPC_ShiFeijiao", new Vector3(11f, SampleTerrainY(daHuangTerrain, 11f, -3f), -3f), new Color(0.58f, 0.45f, 0.32f),
                "npc_shifeijiao", "石村・石飛蛟", "這是村裡熬煉凶獸精血的青銅古鼎，洗禮肉身最為重要。", litShader, realmLevel: 4);

            // Wild Beasts outside Stone Village in the Great Wilderness hunting grounds + Dynamic Spawner
            daHuangRoot.AddComponent<WildBeastSpawner>();
            BuildEnemyPuppet(daHuangRoot.transform, "Beast_CrimsonFlame", new Vector3(0f, SampleTerrainY(daHuangTerrain, 0f, 56f) + 1.0f, 56f), litShader, realmLevel: 0);
            BuildEnemyPuppet(daHuangRoot.transform, "Beast_WildWolf", new Vector3(28f, SampleTerrainY(daHuangTerrain, 28f, 78f) + 1.0f, 78f), litShader, realmLevel: 0);
            BuildEnemyPuppet(daHuangRoot.transform, "Beast_FriendlySpiritTurtle", new Vector3(52f, SampleTerrainY(daHuangTerrain, 52f, 68f) + 1.0f, 68f), litShader, realmLevel: 3, disposition: DispositionAlignment.Friendly, intelligenceTier: BeastIntelligenceTier.HighIntelligence, displayName: "太古遺種・青鱗玄龜");
            BuildEnemyPuppet(daHuangRoot.transform, "Beast_IronOx", new Vector3(-110f, SampleTerrainY(daHuangTerrain, -110f, 165f) + 1.0f, 165f), litShader, realmLevel: 3);
            BuildEnemyPuppet(daHuangRoot.transform, "Beast_AncientRemnant", new Vector3(145f, SampleTerrainY(daHuangTerrain, 145f, 245f) + 1.0f, 245f), litShader, realmLevel: 10);

            // Wilderness Malicious NPCs (邪修／禁區走狗 — capable of allying with hostile beasts)
            CreateCultivatorNpc(daHuangRoot.transform, "NPC_EvilBloodCultivator", new Vector3(45f, SampleTerrainY(daHuangTerrain, 45f, 52f), 52f), new Color(0.85f, 0.16f, 0.18f),
                "npc_evil_blood", "邪修・血骨散人", "桀桀……石村那株半截柳樹的秘密，很快便屬於我們！", litShader, realmLevel: 3, disposition: DispositionAlignment.Malicious);
            CreateCultivatorNpc(daHuangRoot.transform, "NPC_ForbiddenScout", new Vector3(-48f, SampleTerrainY(daHuangTerrain, -48f, 58f), 58f), new Color(0.62f, 0.12f, 0.24f),
                "npc_evil_scout", "禁區走狗・黑羽", "生命禁區的意志已降臨大荒，擋路者死！", litShader, realmLevel: 4, disposition: DispositionAlignment.Malicious);

            var beidouRoot = new GameObject("WorldRoot_Beidou");
            Terrain beidouTerrain = BuildSculptedTerrain(beidouRoot.transform, "Beidou", new Color(0.08f, 0.10f, 0.18f), new Color(0.14f, 0.16f, 0.26f));
            float beidouFloorY = SampleTerrainY(beidouTerrain, 0f, 0f);
            BuildAmbientParticles(beidouRoot.transform, new Vector3(0f, beidouFloorY + 6f, 0f), new Color(0.45f, 0.72f, 1.0f, 0.55f), new Vector3(320f, 18f, 320f));
            var beidouAnchor = BuildBeidouZone(beidouRoot.transform, new Vector3(0f, beidouFloorY, 0f), litShader);
            BuildBeidouBiomes(beidouRoot.transform, beidouTerrain, litShader);
            CreateCultivatorNpc(beidouRoot.transform, "NPC_YeFan", new Vector3(4.5f, SampleTerrainY(beidouTerrain, 4.5f, 4.5f), 4.5f), new Color(0.30f, 0.62f, 0.98f),
                "npc_yefan", "葉凡（荒古聖體）", "九龍拉棺而來，這北斗星域的荒古禁地深不可測……", litShader);
            beidouRoot.SetActive(false);

            var kunlunRoot = new GameObject("WorldRoot_Kunlun");
            Terrain kunlunTerrain = BuildSculptedTerrain(kunlunRoot.transform, "Kunlun", new Color(0.08f, 0.15f, 0.14f), new Color(0.12f, 0.24f, 0.22f));
            float kunlunFloorY = SampleTerrainY(kunlunTerrain, 0f, 0f);
            BuildAmbientParticles(kunlunRoot.transform, new Vector3(0f, kunlunFloorY + 6f, 0f), new Color(0.35f, 0.90f, 0.72f, 0.55f), new Vector3(320f, 18f, 320f));
            var kunlunAnchor = BuildKunlunZone(kunlunRoot.transform, new Vector3(0f, kunlunFloorY, 0f), litShader);
            BuildKunlunBiomes(kunlunRoot.transform, kunlunTerrain, litShader);
            CreateCultivatorNpc(kunlunRoot.transform, "NPC_ChuFeng", new Vector3(-4.5f, SampleTerrainY(kunlunTerrain, -4.5f, 4.5f), 4.5f), new Color(0.28f, 0.85f, 0.65f),
                "npc_chufeng", "楚風（場域宗師）", "崑崙山場域異動，小心腳下隨時浮現的古陣紋！", litShader);
            kunlunRoot.SetActive(false);

            var riverRoot = new GameObject("WorldRoot_RiverOfTime");
            var riverAnchor = BuildRiverOfTimeZone(riverRoot.transform, litShader);
            riverRoot.SetActive(false);

            SetSerializedField(streamer, "daHuangWorldRoot", daHuangRoot);
            SetSerializedField(streamer, "beidouWorldRoot", beidouRoot);
            SetSerializedField(streamer, "kunlunWorldRoot", kunlunRoot);
            SetSerializedField(streamer, "riverOfTimeWorldRoot", riverRoot);
            SetSerializedField(streamer, "daHuangAnchor", daHuangAnchor);
            SetSerializedField(streamer, "beidouAnchor", beidouAnchor);
            SetSerializedField(streamer, "kunlunAnchor", kunlunAnchor);
            SetSerializedField(streamer, "riverAnchor", riverAnchor);
            SetSerializedField(streamer, "combatLoop", combatLoop);

            // 6. Layered Player Cultivator (spawn in open courtyard in front of Stone Altar, clear of altar steps)
            var player = BuildPlayerCultivator(new Vector3(0f, SampleTerrainY(daHuangTerrain, 0f, 8.0f) + 0.25f, 8.0f), litShader, out var playerTag, out var motor, out var inputAdapter);

            // 7. Camera with URP PostProcessing
            Camera mainCam = Camera.main;
            GameObject camGo = mainCam != null ? mainCam.gameObject : new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var camData = camGo.GetComponent<UniversalAdditionalCameraData>() ?? camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            var rig = camGo.AddComponent<ThirdPersonCameraRig>();
            rig.SetFollowTarget(player.transform);
            motor.SetCameraRig(rig);

            var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            SetSerializedField(inputAdapter, "inputActions", inputAsset);
            SetSerializedField(inputAdapter, "motor", motor);
            SetSerializedField(inputAdapter, "cameraRig", rig);
            SetSerializedField(inputAdapter, "combatLoop", combatLoop);
            SetSerializedField(inputAdapter, "actorTag", playerTag);

            // 6.5 Wire any imported Mixamo / Quaternius / Free Game VFX Collection (URP) prefabs
            ExternalAssetIntegrator.ApplyAllToActiveScene();

            // 7. Save Scene (Enemy already placed in DaHuangWorldRoot)
            string dir = Path.GetDirectoryName(ScenePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[P4WorldSceneBuilder] Built sculpted Terrain & ruins P4 world scene at {ScenePath}");
        }

        private static void SetupAtmosphereAndVolume()
        {
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                var skyMat = new Material(skyShader);
                skyMat.SetColor("_SkyTint", new Color(0.65f, 0.48f, 0.30f));
                skyMat.SetColor("_GroundColor", new Color(0.16f, 0.13f, 0.10f));
                skyMat.SetFloat("_AtmosphereThickness", 1.25f);
                skyMat.SetFloat("_Exposure", 1.15f);
                AssetDatabase.CreateAsset(skyMat, $"{GeneratedDir}/WorldSkybox.mat");
                RenderSettings.skybox = skyMat;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0085f;
            RenderSettings.fogColor = new Color(0.36f, 0.27f, 0.17f);
            RenderSettings.ambientLight = new Color(0.58f, 0.46f, 0.30f);

            Light sun = Object.FindAnyObjectByType<Light>();
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(28f, -38f, 0f);
                sun.color = new Color(1.0f, 0.86f, 0.66f);
                sun.intensity = 1.45f;
            }

            var volumeGo = new GameObject("Global_URP_Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile != null) volume.sharedProfile = profile;
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }

        private static float SampleTerrainY(Terrain terrain, float x, float z)
        {
            return terrain != null ? terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y : 0f;
        }

        private static Terrain BuildDaHuangTerrain(Transform parent, Color earthColA, Color earthColB)
        {
            const int res = 513;
            const float worldSize = 1200f;
            const float maxHeight = 110f;
            Vector3 originOffset = new Vector3(-worldSize * 0.5f, 0f, -worldSize * 0.5f);

            var terrainData = new TerrainData
            {
                heightmapResolution = res,
                size = new Vector3(worldSize, maxHeight, worldSize)
            };

            Texture2D extHeightmap = LoadReadableHeightmap("Assets/All In One - Heightmaps/Heightmaps/HillsDry/T_HeightMap4k (1).png");
            float[,] heights = new float[res, res];
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    float u = x / (float)(res - 1);
                    float v = z / (float)(res - 1);
                    float wx = originOffset.x + u * worldSize;
                    float wz = originOffset.z + v * worldSize;

                    // 1. Central Stone Village basin (0, 0)
                    float villageDist = Vector2.Distance(new Vector2(wx, wz), Vector2.zero);
                    float villageMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(36f, 82f, villageDist));

                    // 2. Hunting valley & cardinal biome corridors
                    float xCorridor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(38f, 105f, Mathf.Abs(wx)));
                    float zCorridor = Mathf.Max(
                        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(180f, 250f, wz)),
                        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-30f, -85f, wz))
                    );
                    float huntingCorridor = Mathf.Max(xCorridor, zCorridor);

                    // 3. East Spirit Water Lake (+145, +115), Outer Stream (+360, -40),
                    //    West Volcanic Lava Caldera (-165, +120), Lava River (-112, +52), Outer Magma (-370, -35),
                    //    North Glacial Pool (0, +255), South Desert Ruins (0, -200)
                    float eastLakeDist = Vector2.Distance(new Vector2(wx, wz), new Vector2(145f, 115f));
                    float outerStreamDist = Vector2.Distance(new Vector2(wx, wz), new Vector2(360f, -40f));
                    float westLavaDist = Vector2.Distance(new Vector2(wx, wz), new Vector2(-165f, 120f));
                    float outerMagmaDist = Vector2.Distance(new Vector2(wx, wz), new Vector2(-370f, -35f));
                    float lavaRiverDist = DistanceToSegment(new Vector2(wx, wz), new Vector2(-85f, 12f), new Vector2(-139f, 92f));
                    float northIceDist = Vector2.Distance(new Vector2(wx, wz), new Vector2(0f, 255f));
                    float southDesertDist = Vector2.Distance(new Vector2(wx, wz), new Vector2(0f, -200f));

                    float eastMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(58f, 105f, eastLakeDist));
                    float outerStreamMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(42f, 80f, outerStreamDist));
                    float westMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(60f, 108f, westLavaDist));
                    float outerMagmaMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(40f, 78f, outerMagmaDist));
                    float lavaRiverMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18f, 38f, lavaRiverDist));
                    float northMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(48f, 92f, northIceDist));
                    float southMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(45f, 95f, southDesertDist));

                    float mask = Mathf.Min(
                        Mathf.Min(villageMask, huntingCorridor),
                        Mathf.Min(
                            Mathf.Min(Mathf.Min(eastMask, outerStreamMask), Mathf.Min(westMask, outerMagmaMask)),
                            Mathf.Min(lavaRiverMask, Mathf.Min(northMask, southMask))
                        )
                    );

                    float n1 = Mathf.PerlinNoise((wx + 500f) * 0.0085f, (wz + 500f) * 0.0085f);
                    float n2 = Mathf.PerlinNoise((wx + 1400f) * 0.026f, (wz + 1400f) * 0.026f) * 0.30f;
                    float extH = extHeightmap != null ? extHeightmap.GetPixelBilinear(u, v).grayscale : n1;
                    float terrainRelief = Mathf.Lerp(n1, extH, extHeightmap != null ? 0.78f : 0f);
                    float edgeRim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(420f, 585f, Mathf.Max(Mathf.Abs(wx), Mathf.Abs(wz))));

                    float baseH = (terrainRelief * 0.50f + n2 * 0.14f + edgeRim * 0.58f) * mask;
                    // Basin baseline 2.86m -> lake/river beds ~0.6m so water/lava planes at y=1.95..2.20 never clip terrain
                    float basinLift = 0.026f;
                    float lakeDepression = Mathf.Max(
                        Mathf.Max(
                            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(36f, 56f, eastLakeDist))) * 0.022f,
                            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(24f, 40f, outerStreamDist))) * 0.020f
                        ),
                        Mathf.Max(
                            Mathf.Max(
                                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(38f, 58f, westLavaDist))) * 0.022f,
                                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(22f, 38f, outerMagmaDist))) * 0.020f
                            ),
                            Mathf.Max(
                                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 16f, lavaRiverDist))) * 0.020f,
                                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(28f, 46f, northIceDist))) * 0.019f
                            )
                        )
                    );

                    heights[z, x] = Mathf.Clamp01(basinLift + baseH - lakeDepression);
                }
            }

            // 2-pass smoothing filter to eliminate any abrupt slope seams
            heights = SmoothHeightmap(heights, res, passes: 2);
            terrainData.SetHeights(0, 0, heights);
            AssetDatabase.CreateAsset(terrainData, $"{GeneratedDir}/Terrain_DaHuang.asset");

            // 6 Biome Textures: 0=Earth, 1=CliffRock, 2=LushGrass, 3=DesertSand, 4=GlacialSnow, 5=VolcanicAsh
            var earthTex = LoadPbrAlbedo("aerial_ground_rock") ?? CreateNoiseTexture("DaHuang_EarthTex", earthColA, earthColB, 22f);
            var earthNorm = LoadPbrNormal("aerial_ground_rock");
            var rockTex = LoadPbrAlbedo("aerial_rocks_02") ?? CreateNoiseTexture("DaHuang_RockTex", new Color(0.10f, 0.10f, 0.12f), new Color(0.19f, 0.18f, 0.20f), 32f);
            var rockNorm = LoadPbrNormal("aerial_rocks_02");
            var grassTex = LoadPbrAlbedo("aerial_grass_rock") ?? CreateNoiseTexture("DaHuang_GrassTex", new Color(0.13f, 0.22f, 0.11f), new Color(0.20f, 0.30f, 0.14f), 26f);
            var grassNorm = LoadPbrNormal("aerial_grass_rock");
            var sandTex = LoadPbrAlbedo("aerial_sand") ?? CreateNoiseTexture("DaHuang_SandTex", new Color(0.38f, 0.24f, 0.14f), new Color(0.55f, 0.36f, 0.20f), 20f);
            var sandNorm = LoadPbrNormal("aerial_sand");
            var snowTex = CreateSeamlessSnowTexture("DaHuang_SnowTex", 512);
            var volcanicTex = CreateSeamlessVolcanicTexture("DaHuang_VolcanicTex", 512);

            var layerEarth = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/TerrainSampleAssets/TerrainLayers/Grass_Soil_TerrainLayer.terrainlayer")
                             ?? new TerrainLayer { diffuseTexture = earthTex, normalMapTexture = earthNorm, diffuseRemapMax = new Color(0.82f, 0.70f, 0.52f, 1f), tileSize = new Vector2(14f, 14f) };
            var layerRock = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/TerrainSampleAssets/TerrainLayers/Rock_TerrainLayer.terrainlayer")
                            ?? new TerrainLayer { diffuseTexture = rockTex, normalMapTexture = rockNorm, diffuseRemapMax = new Color(0.52f, 0.54f, 0.60f, 1f), tileSize = new Vector2(16f, 16f) };
            var layerGrass = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/TerrainSampleAssets/TerrainLayers/Grass_Moss_TerrainLayer.terrainlayer")
                             ?? new TerrainLayer { diffuseTexture = grassTex, normalMapTexture = grassNorm, diffuseRemapMax = new Color(0.38f, 1.0f, 0.42f, 1f), tileSize = new Vector2(12f, 12f) };
            var layerSand = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/TerrainSampleAssets/TerrainLayers/Sand_TerrainLayer.terrainlayer")
                            ?? new TerrainLayer { diffuseTexture = sandTex, normalMapTexture = sandNorm, diffuseRemapMax = new Color(1.0f, 0.82f, 0.36f, 1f), tileSize = new Vector2(14f, 14f) };
            var layerSnow = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/TerrainSampleAssets/TerrainLayers/Snow_TerrainLayer.terrainlayer")
                            ?? new TerrainLayer { diffuseTexture = snowTex, normalMapTexture = sandNorm, normalScale = 0.55f, smoothness = 0.28f, diffuseRemapMax = new Color(0.96f, 0.99f, 1.0f, 1f), tileSize = new Vector2(18f, 18f) };
            var layerVolcanic = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/TerrainSampleAssets/TerrainLayers/Black_Sand_TerrainLayer.terrainlayer")
                                ?? new TerrainLayer { diffuseTexture = volcanicTex, normalMapTexture = rockNorm, normalScale = 1.25f, smoothness = 0.06f, diffuseRemapMax = new Color(0.85f, 0.78f, 0.74f, 1f), tileSize = new Vector2(16f, 16f) };
            if (!AssetDatabase.Contains(layerEarth)) AssetDatabase.CreateAsset(layerEarth, $"{GeneratedDir}/Layer_DaHuang_Earth.terrainlayer");
            if (!AssetDatabase.Contains(layerRock)) AssetDatabase.CreateAsset(layerRock, $"{GeneratedDir}/Layer_DaHuang_Rock.terrainlayer");
            if (!AssetDatabase.Contains(layerGrass)) AssetDatabase.CreateAsset(layerGrass, $"{GeneratedDir}/Layer_DaHuang_Grass.terrainlayer");
            if (!AssetDatabase.Contains(layerSand)) AssetDatabase.CreateAsset(layerSand, $"{GeneratedDir}/Layer_DaHuang_Sand.terrainlayer");
            if (!AssetDatabase.Contains(layerSnow)) AssetDatabase.CreateAsset(layerSnow, $"{GeneratedDir}/Layer_DaHuang_Snow.terrainlayer");
            if (!AssetDatabase.Contains(layerVolcanic)) AssetDatabase.CreateAsset(layerVolcanic, $"{GeneratedDir}/Layer_DaHuang_Volcanic.terrainlayer");
            terrainData.terrainLayers = new[] { layerEarth, layerRock, layerGrass, layerSand, layerSnow, layerVolcanic };

            int alphaRes = 256;
            terrainData.alphamapResolution = alphaRes;
            float[,,] splats = new float[alphaRes, alphaRes, 6];
            for (int y = 0; y < alphaRes; y++)
            {
                for (int x = 0; x < alphaRes; x++)
                {
                    float nx = x / (float)(alphaRes - 1);
                    float ny = y / (float)(alphaRes - 1);
                    float wx = originOffset.x + nx * worldSize;
                    float wz = originOffset.z + ny * worldSize;

                    float steepness = terrainData.GetSteepness(nx, ny);
                    float worldH = terrainData.GetInterpolatedHeight(nx, ny);
                    float rockWeight = Mathf.Clamp01((steepness - 13f) / 20f);
                    float alpineSnow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(22f, 38f, worldH));

                    float warpX = wx
                        + (Mathf.PerlinNoise((wx + 900f) * 0.007f, (wz + 900f) * 0.007f) - 0.5f) * 85f
                        + (Mathf.PerlinNoise((wx + 2100f) * 0.022f, (wz + 2100f) * 0.022f) - 0.5f) * 28f;
                    float warpZ = wz
                        + (Mathf.PerlinNoise((wx + 1700f) * 0.007f, (wz + 1700f) * 0.007f) - 0.5f) * 85f
                        + (Mathf.PerlinNoise((wx + 3100f) * 0.022f, (wz + 3100f) * 0.022f) - 0.5f) * 28f;

                    float northSnow = Mathf.Max(alpineSnow * 0.85f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(95f, 185f, warpZ)));
                    float southDesert = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-55f, -145f, warpZ)) * (1f - alpineSnow * 0.7f);
                    float eastForest = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18f, 82f, warpX)) * (1f - northSnow) * (1f - southDesert);
                    float westVolcanic = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-18f, -82f, warpX)) * (1f - northSnow) * (1f - southDesert);
                    float valleyPatch = Mathf.PerlinNoise((wx + 400f) * 0.025f, (wz + 400f) * 0.025f);
                    float villageGrass = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20f, 62f, Vector2.Distance(new Vector2(wx, wz), Vector2.zero)))) * Mathf.Lerp(0.55f, 0.9f, valleyPatch);

                    float wGrass = Mathf.Max(villageGrass, eastForest) * (1f - rockWeight * 0.75f);
                    float wSand = southDesert * (1f - rockWeight * 0.7f);
                    float wSnow = northSnow * (1f - rockWeight * 0.45f);
                    float wVolc = westVolcanic * (1f - rockWeight * 0.4f);
                    float wEarth = Mathf.Max(0f, 1f - rockWeight - wGrass - wSand - wSnow - wVolc);
                    float sum = Mathf.Max(0.0001f, wEarth + rockWeight + wGrass + wSand + wSnow + wVolc);

                    splats[y, x, 0] = wEarth / sum;
                    splats[y, x, 1] = rockWeight / sum;
                    splats[y, x, 2] = wGrass / sum;
                    splats[y, x, 3] = wSand / sum;
                    splats[y, x, 4] = wSnow / sum;
                    splats[y, x, 5] = wVolc / sum;
                }
            }
            terrainData.SetAlphamaps(0, 0, splats);
            PopulateTerrainDetails(terrainData, worldSize, villageSafeRadius: 34f, minWaterHeight: 2.35f);

            var terrainGo = Terrain.CreateTerrainGameObject(terrainData);
            terrainGo.name = "Terrain_DaHuang";
            terrainGo.transform.SetParent(parent, false);
            terrainGo.transform.position = originOffset;
            var terrain = terrainGo.GetComponent<Terrain>();
            if (terrain != null) terrain.detailObjectDistance = 140f;
            return terrain;
        }

        private static Texture2D LoadReadableHeightmap(string assetPath)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (tex == null) return null;
            if (!tex.isReadable)
            {
                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer != null)
                {
                    importer.isReadable = true;
                    importer.SaveAndReimport();
                    tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                }
            }
            return tex;
        }

        private static void PopulateTerrainDetails(TerrainData terrainData, float worldSize, float villageSafeRadius, float minWaterHeight)
        {
            string[] detailPaths =
            {
                "Assets/TerrainSampleAssets/Prefabs/Details/GrassDry_A.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Details/GrassDry_B.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Details/GrassDry_C.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Details/Bush_Twig.prefab"
            };

            var prototypes = new System.Collections.Generic.List<DetailPrototype>();
            foreach (var p in detailPaths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (prefab == null) continue;
                prototypes.Add(new DetailPrototype
                {
                    prototype = prefab,
                    usePrototypeMesh = true,
                    renderMode = DetailRenderMode.VertexLit,
                    minWidth = 0.7f,
                    maxWidth = 1.4f,
                    minHeight = 0.6f,
                    maxHeight = 1.3f,
                    noiseSpread = 0.25f,
                    healthyColor = new Color(0.85f, 0.88f, 0.70f),
                    dryColor = new Color(0.75f, 0.65f, 0.42f)
                });
            }
            if (prototypes.Count == 0) return;

            int detailRes = 256;
            terrainData.SetDetailResolution(detailRes, 16);
            terrainData.detailPrototypes = prototypes.ToArray();

            var rng = new System.Random(2026);
            float half = worldSize * 0.5f;
            for (int layer = 0; layer < prototypes.Count; layer++)
            {
                int[,] map = new int[detailRes, detailRes];
                int maxDensity = layer == 3 ? 2 : 5;
                float spawnChance = layer == 3 ? 0.14f : 0.48f;
                for (int y = 0; y < detailRes; y++)
                {
                    for (int x = 0; x < detailRes; x++)
                    {
                        float nx = x / (float)(detailRes - 1);
                        float ny = y / (float)(detailRes - 1);
                        float wx = -half + nx * worldSize;
                        float wz = -half + ny * worldSize;
                        if (wx * wx + wz * wz < villageSafeRadius * villageSafeRadius) continue;
                        if (terrainData.GetSteepness(nx, ny) > 22f) continue;
                        if (terrainData.GetInterpolatedHeight(nx, ny) < minWaterHeight) continue;
                        if (rng.NextDouble() < spawnChance)
                        {
                            map[y, x] = rng.Next(1, maxDensity + 1);
                        }
                    }
                }
                terrainData.SetDetailLayer(0, 0, layer, map);
            }
        }

        private static float[,] SmoothHeightmap(float[,] src, int res, int passes)
        {
            float[,] cur = src;
            for (int p = 0; p < passes; p++)
            {
                float[,] dst = new float[res, res];
                for (int z = 0; z < res; z++)
                {
                    for (int x = 0; x < res; x++)
                    {
                        float sum = 0f;
                        int count = 0;
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nz = z + dz;
                                int nx = x + dx;
                                if (nz >= 0 && nz < res && nx >= 0 && nx < res)
                                {
                                    sum += cur[nz, nx];
                                    count++;
                                }
                            }
                        }
                        dst[z, x] = sum / count;
                    }
                }
                cur = dst;
            }
            return cur;
        }

        private static GameObject[] LoadEnvPrefabs(params string[] paths)
        {
            var list = new System.Collections.Generic.List<GameObject>();
            for (int i = 0; i < paths.Length; i++)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                if (go != null) list.Add(go);
            }
            return list.ToArray();
        }

        private static bool TrySpawnEnvPrefab(Transform parent, GameObject[] pool, System.Random rng, string name, Vector3 pos, float scale)
        {
            if (pool == null || pool.Length == 0) return false;
            var prefab = pool[rng.Next(pool.Length)];
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = name;
            inst.transform.SetParent(parent, false);
            inst.transform.position = pos;
            inst.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            inst.transform.localScale = Vector3.one * scale;
            return true;
        }

        private static void BuildDaHuangBiomes(Transform parent, Terrain terrain, Shader litShader)
        {
            var biomesRoot = new GameObject("DaHuang_Biomes").transform;
            biomesRoot.SetParent(parent, false);
            var rng = new System.Random(101);

            var forestTrees = LoadEnvPrefabs(
                "Assets/TerrainSampleAssets/Prefabs/Trees/Conifer/Conifer.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Trees/Pines/Pine_A/Pine_A.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Trees/Pines/Pine_B/Pine_B.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Trees/Cypress/Cypress.prefab");
            var mossRocks = LoadEnvPrefabs(
                "Assets/TerrainSampleAssets/Prefabs/Rocks/Rock_Overgrown_A.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Rocks/Rock_Overgrown_B.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Bush_A.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Fern_A.prefab");
            var volcanicRocks = LoadEnvPrefabs(
                "Assets/TerrainSampleAssets/Prefabs/Rocks/Rock_A_01.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Rocks/Rock_C_01.prefab",
                "Assets/TerrainSampleAssets/Prefabs/BushDry_A.prefab");
            var desertRocks = LoadEnvPrefabs(
                "Assets/Ancraite/LimestoneRocks/URP/Prefabs/SM_RockV6.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Rocks/Rock_D.prefab",
                "Assets/TerrainSampleAssets/Prefabs/BushDry_B.prefab");
            var snowTrees = LoadEnvPrefabs(
                "Assets/TerrainSampleAssets/Prefabs/Trees/Pines/Pine_C/Pine_C.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Trees/Pines/Pine_D/Pine_D.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Rocks/Rock_B_01.prefab");

            // Water & Lava landmarks + Manual Relics (sized strictly inside carved lakebeds to prevent terrain clipping)
            CreateWaterSurface(biomesRoot, "DaHuang_SpiritWaterLake", new Vector3(145f, 2.15f, 115f), new Vector2(76f, 68f), litShader, isFrozen: false);
            CreateWaterSurface(biomesRoot, "DaHuang_OuterStreamPool", new Vector3(360f, 2.15f, -40f), new Vector2(54f, 44f), litShader, isFrozen: false);
            BuildAmbientParticles(biomesRoot, new Vector3(145f, 3.5f, 115f), new Color(0.35f, 0.82f, 1.0f, 0.45f), new Vector3(95f, 6f, 85f));
            CreateLitBox(biomesRoot, "SpiritLake_CenterAltar", new Vector3(145f, 2.2f, 115f), new Vector3(8f, 1.2f, 8f), new Color(0.28f, 0.34f, 0.36f), litShader, new Color(0.25f, 0.85f, 0.75f) * 0.9f);
            CreateManualPickup(biomesRoot, "Pickup_Manual_MiJing_Relic", new Vector3(145f, 3.6f, 115f),
                CultivationPathType.MiJing, "item_manual_mijing", "《秘境法・輪海殘卷》", new Color(0.35f, 0.78f, 1.0f), litShader);

            CreateLavaSurface(biomesRoot, "DaHuang_LavaLake", new Vector3(-165f, 2.00f, 120f), new Vector2(82f, 72f), litShader, yaw: 0f, tickDamage: 14f);
            CreateLavaSurface(biomesRoot, "DaHuang_LavaRiver", new Vector3(-112f, 1.95f, 52f), new Vector2(18f, 84f), litShader, yaw: 34f, tickDamage: 12f);
            CreateLavaSurface(biomesRoot, "DaHuang_OuterMagmaPool", new Vector3(-370f, 2.05f, -35f), new Vector2(50f, 40f), litShader, yaw: -18f, tickDamage: 15f);
            BuildAmbientParticles(biomesRoot, new Vector3(-165f, 4.5f, 120f), new Color(1.0f, 0.38f, 0.10f, 0.70f), new Vector3(180f, 14f, 180f));

            CreateWaterSurface(biomesRoot, "DaHuang_FrozenGlacierPool", new Vector3(0f, 2.20f, 255f), new Vector2(62f, 54f), litShader, isFrozen: true);
            BuildAmbientParticles(biomesRoot, new Vector3(0f, 6f, 255f), new Color(0.82f, 0.94f, 1.0f, 0.65f), new Vector3(450f, 18f, 320f));

            BuildAmbientParticles(biomesRoot, new Vector3(0f, 4f, -200f), new Color(0.86f, 0.66f, 0.36f, 0.45f), new Vector3(450f, 12f, 320f));
            CreateManualPickup(biomesRoot, "Pickup_Manual_JinHua_Relic", new Vector3(0f, SampleTerrainY(terrain, 0f, -200f) + 1.2f, -200f),
                CultivationPathType.JinHua, "item_manual_jinhua", "《進化路・呼吸殘卷》", new Color(0.32f, 0.92f, 0.68f), litShader);

            // Full-world 1200x1200 natural terrain-hugging biome prop scatter (-520..+520 on both X & Z)
            int idx = 0;
            for (int gz = -520; gz <= 520; gz += 44)
            {
                for (int gx = -520; gx <= 520; gx += 44)
                {
                    float x = gx + (float)(rng.NextDouble() - 0.5) * 32f;
                    float z = gz + (float)(rng.NextDouble() - 0.5) * 32f;
                    float distFromVillage = Vector2.Distance(new Vector2(x, z), Vector2.zero);
                    if (distFromVillage < 40f) continue;
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(145f, 115f)) < 56f) continue;
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(360f, -40f)) < 42f) continue;
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(-165f, 120f)) < 58f) continue;
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(-370f, -35f)) < 40f) continue;
                    if (DistanceToSegment(new Vector2(x, z), new Vector2(-85f, 12f), new Vector2(-139f, 92f)) < 20f) continue;
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(0f, 255f)) < 46f) continue;

                    float y = SampleTerrainY(terrain, x, z);
                    int variant = rng.Next(100);
                    float scale = 0.85f + (float)rng.NextDouble() * 0.9f;

                    if (z > 145f || y > 26f)
                    {
                        if (variant < 38)
                            CreateIceCrystalCluster(biomesRoot, $"IceCluster_{idx++}", new Vector3(x, y, z), scale, litShader, rng);
                        else if (variant < 76)
                        {
                            if (!TrySpawnEnvPrefab(biomesRoot, snowTrees, rng, $"SnowPine_{idx++}", new Vector3(x, y, z), scale))
                                CreateSnowPineTree(biomesRoot, $"SnowPine_{idx++}", new Vector3(x, y, z), scale, litShader);
                        }
                        else
                            CreateBoulderCluster(biomesRoot, $"FrostBoulders_{idx++}", new Vector3(x, y, z), scale, new Color(0.32f, 0.36f, 0.42f), new Color(0.86f, 0.93f, 0.99f), litShader, rng);
                    }
                    else if (z < -110f)
                    {
                        if (variant < 34)
                            CreateRuinedSandstonePillar(biomesRoot, $"DesertRuin_{idx++}", new Vector3(x, y, z), scale, litShader, rng);
                        else if (variant < 75)
                        {
                            if (!TrySpawnEnvPrefab(biomesRoot, desertRocks, rng, $"DesertRock_{idx++}", new Vector3(x, y, z), scale * 1.4f))
                                CreateBoulderCluster(biomesRoot, $"DesertRocks_{idx++}", new Vector3(x, y, z), scale, new Color(0.46f, 0.32f, 0.20f), new Color(0.58f, 0.42f, 0.24f), litShader, rng);
                        }
                        else
                            CreateDesertCactusOrDeadTree(biomesRoot, $"DesertFlora_{idx++}", new Vector3(x, y, z), scale, litShader, variant < 88);
                    }
                    else if (x < -45f)
                    {
                        if (variant < 42)
                            CreateBasaltSpireCluster(biomesRoot, $"BasaltCluster_{idx++}", new Vector3(x, y, z), scale, litShader, rng);
                        else if (variant < 78)
                        {
                            if (!TrySpawnEnvPrefab(biomesRoot, volcanicRocks, rng, $"VolcanicRock_{idx++}", new Vector3(x, y, z), scale * 1.5f))
                                CreateDesertCactusOrDeadTree(biomesRoot, $"CharredTree_{idx++}", new Vector3(x, y, z), scale * 1.15f, litShader, isCactus: false, isCharred: true);
                        }
                        else
                            CreateBoulderCluster(biomesRoot, $"VolcanicRocks_{idx++}", new Vector3(x, y, z), scale, new Color(0.14f, 0.10f, 0.10f), new Color(0.28f, 0.14f, 0.08f), litShader, rng);
                    }
                    else if (x > 45f)
                    {
                        if (variant < 55)
                        {
                            if (!TrySpawnEnvPrefab(biomesRoot, forestTrees, rng, $"ForestTree_{idx++}", new Vector3(x, y, z), scale * 1.1f))
                                CreateAncientTree(biomesRoot, $"ForestTree_{idx++}", new Vector3(x, y, z), scale * 1.15f, litShader);
                        }
                        else if (variant < 80)
                            CreateBambooCluster(biomesRoot, $"BambooGrove_{idx++}", new Vector3(x, y, z), scale, litShader, rng);
                        else
                        {
                            if (!TrySpawnEnvPrefab(biomesRoot, mossRocks, rng, $"ForestDetail_{idx++}", new Vector3(x, y, z), scale * 1.3f))
                                CreateBoulderCluster(biomesRoot, $"MossBoulders_{idx++}", new Vector3(x, y, z), scale, new Color(0.28f, 0.28f, 0.26f), new Color(0.20f, 0.36f, 0.18f), litShader, rng);
                        }
                    }
                    else if (distFromVillage > 48f && variant < 35)
                    {
                        if (!TrySpawnEnvPrefab(biomesRoot, mossRocks, rng, $"WildernessRock_{idx++}", new Vector3(x, y, z), scale * 1.2f))
                            CreateBoulderCluster(biomesRoot, $"WildernessRocks_{idx++}", new Vector3(x, y, z), scale * 0.9f, new Color(0.32f, 0.29f, 0.25f), new Color(0.26f, 0.30f, 0.20f), litShader, rng);
                    }
                }
            }

            if (!TrySpawnEnvPrefab(biomesRoot, forestTrees, rng, "VillageTree_1", new Vector3(-22f, SampleTerrainY(terrain, -22f, 16f), 16f), 1.0f))
                CreateAncientTree(biomesRoot, "VillageTree_1", new Vector3(-22f, SampleTerrainY(terrain, -22f, 16f), 16f), 1.1f, litShader);
            if (!TrySpawnEnvPrefab(biomesRoot, forestTrees, rng, "VillageTree_2", new Vector3(22f, SampleTerrainY(terrain, 22f, 15f), 15f), 0.95f))
                CreateAncientTree(biomesRoot, "VillageTree_2", new Vector3(22f, SampleTerrainY(terrain, 22f, 15f), 15f), 1.0f, litShader);
            if (!TrySpawnEnvPrefab(biomesRoot, forestTrees, rng, "VillageTree_3", new Vector3(-24f, SampleTerrainY(terrain, -24f, -16f), -16f), 1.1f))
                CreateAncientTree(biomesRoot, "VillageTree_3", new Vector3(-24f, SampleTerrainY(terrain, -24f, -16f), -16f), 1.2f, litShader);
        }

        private static void BuildBeidouBiomes(Transform parent, Terrain terrain, Shader litShader)
        {
            var root = new GameObject("Beidou_Biomes").transform;
            root.SetParent(parent, false);
            var rocks = LoadEnvPrefabs(
                "Assets/Ancraite/LimestoneRocks/URP/Prefabs/SM_RockV6.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Rocks/Rock_A_01.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Rocks/Rock_C_01.prefab");
            CreateWaterSurface(root, "Beidou_StarWaterPool", new Vector3(68f, 1.45f, 72f), new Vector2(60f, 54f), litShader, isFrozen: false);
            BuildAmbientParticles(root, new Vector3(68f, 3f, 72f), new Color(0.45f, 0.78f, 1.0f, 0.55f), new Vector3(260f, 14f, 260f));
            CreateManualPickup(root, "Pickup_Manual_LuanGu_Beidou", new Vector3(68f, 2.8f, 72f),
                CultivationPathType.LuanGu, "item_manual_luangu", "《亂古法・搬血古經》", new Color(0.95f, 0.75f, 0.25f), litShader);
            var rng = new System.Random(202);
            int idx = 0;
            for (int gz = -180; gz <= 180; gz += 45)
            {
                for (int gx = -180; gx <= 180; gx += 45)
                {
                    float x = gx + (float)(rng.NextDouble() - 0.5) * 28f;
                    float z = gz + (float)(rng.NextDouble() - 0.5) * 28f;
                    if (Vector2.Distance(new Vector2(x, z), Vector2.zero) < 34f) continue;
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(68f, 72f)) < 46f) continue;
                    float y = SampleTerrainY(terrain, x, z);
                    int rChoice = rng.Next(100);
                    if (rChoice < 45)
                    {
                        CreateStarCrystalCluster(root, $"Beidou_StarCrystal_{idx++}", new Vector3(x, y, z), 0.9f + (float)rng.NextDouble() * 0.8f, litShader, rng);
                    }
                    else if (rChoice < 80 && TrySpawnEnvPrefab(root, rocks, rng, $"Beidou_Rock_{idx++}", new Vector3(x, y, z), 1.4f + (float)rng.NextDouble() * 1.6f))
                    {
                    }
                    else
                    {
                        CreateBoulderCluster(root, $"Beidou_AbyssRocks_{idx++}", new Vector3(x, y, z), 1.0f + (float)rng.NextDouble() * 0.7f, new Color(0.12f, 0.14f, 0.24f), new Color(0.24f, 0.38f, 0.68f), litShader, rng);
                    }
                }
            }
        }

        private static void BuildKunlunBiomes(Transform parent, Terrain terrain, Shader litShader)
        {
            var root = new GameObject("Kunlun_Biomes").transform;
            root.SetParent(parent, false);
            var rocks = LoadEnvPrefabs(
                "Assets/TerrainSampleAssets/Prefabs/Rocks/Rock_B_01.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Rocks/Rock_Overgrown_C.prefab",
                "Assets/Ancraite/LimestoneRocks/URP/Prefabs/SM_RockV6.prefab");
            CreateLavaSurface(root, "Kunlun_LavaFissure", new Vector3(-75f, 1.45f, 65f), new Vector2(44f, 82f), litShader, yaw: -24f, tickDamage: 16f);
            BuildAmbientParticles(root, new Vector3(-75f, 4f, 65f), new Color(1.0f, 0.35f, 0.12f, 0.65f), new Vector3(260f, 14f, 260f));
            CreateManualPickup(root, "Pickup_Manual_MiJing_Kunlun", new Vector3(55f, SampleTerrainY(terrain, 55f, 55f) + 1.2f, 55f),
                CultivationPathType.MiJing, "item_manual_mijing", "《秘境法・輪海古經》", new Color(0.35f, 0.78f, 1.0f), litShader);
            var rng = new System.Random(303);
            int idx = 0;
            for (int gz = -180; gz <= 180; gz += 45)
            {
                for (int gx = -180; gx <= 180; gx += 45)
                {
                    float x = gx + (float)(rng.NextDouble() - 0.5) * 28f;
                    float z = gz + (float)(rng.NextDouble() - 0.5) * 28f;
                    if (Vector2.Distance(new Vector2(x, z), Vector2.zero) < 34f) continue;
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(-75f, 65f)) < 56f) continue;
                    float y = SampleTerrainY(terrain, x, z);
                    int rChoice = rng.Next(100);
                    if (rChoice < 45)
                    {
                        CreateJadeCluster(root, $"Kunlun_JadeCluster_{idx++}", new Vector3(x, y, z), 0.9f + (float)rng.NextDouble() * 0.8f, litShader, rng);
                    }
                    else if (rChoice < 80 && TrySpawnEnvPrefab(root, rocks, rng, $"Kunlun_Rock_{idx++}", new Vector3(x, y, z), 1.4f + (float)rng.NextDouble() * 1.6f))
                    {
                    }
                    else
                    {
                        CreateBambooCluster(root, $"Kunlun_SpiritBamboo_{idx++}", new Vector3(x, y, z), 1.0f + (float)rng.NextDouble() * 0.6f, litShader, rng);
                    }
                }
            }
        }

        private static void CreateManualPickup(Transform parent, string name, Vector3 pos, CultivationPathType path, string itemId, string title, Color glowColor, Shader litShader)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(0.65f, 0.95f, 0.16f);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            ApplyMat(go.GetComponent<Renderer>(), glowColor, litShader, glowColor * 2.6f);
            var pickup = go.AddComponent<WorldManualPickup>();
            pickup.Configure(path, itemId, title);
        }

        private static void CreateWaterSurface(Transform parent, string name, Vector3 pos, Vector2 size, Shader litShader, bool isFrozen)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(size.x * 0.1f, 1f, size.y * 0.1f);
            Object.DestroyImmediate(go.GetComponent<Collider>());

            var r = go.GetComponent<Renderer>();
            if (r != null && litShader != null)
            {
                var mat = new Material(litShader);
                var tex = CreateNoiseTexture($"{name}_Tex",
                    isFrozen ? new Color(0.65f, 0.86f, 0.98f) : new Color(0.08f, 0.38f, 0.56f),
                    isFrozen ? new Color(0.84f, 0.95f, 1.0f) : new Color(0.18f, 0.62f, 0.78f), 14f);
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                Color baseCol = isFrozen ? new Color(0.75f, 0.92f, 1.0f, 0.78f) : new Color(0.12f, 0.52f, 0.72f, 0.68f);
                mat.color = baseCol;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", isFrozen ? 0.92f : 0.88f);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = 3000;
                if (!isFrozen)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(0.06f, 0.24f, 0.36f));
                }
                r.sharedMaterial = mat;
            }

            if (!isFrozen)
            {
                var anim = go.AddComponent<EnvironmentSurfaceAnimator>();
                anim.Configure(new Vector2(0.025f, 0.018f), false, Color.clear);
            }
        }

        private static void CreateLavaSurface(Transform parent, string name, Vector3 pos, Vector2 size, Shader litShader, float yaw, float tickDamage)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = new Vector3(size.x * 0.1f, 1f, size.y * 0.1f);
            Object.DestroyImmediate(go.GetComponent<Collider>());

            Color lavaGlow = new Color(1.0f, 0.32f, 0.04f) * 2.4f;
            var r = go.GetComponent<Renderer>();
            if (r != null && litShader != null)
            {
                var mat = new Material(litShader);
                var tex = CreateNoiseTexture($"{name}_Tex", new Color(0.24f, 0.04f, 0.02f), new Color(1.0f, 0.45f, 0.06f), 10f);
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                mat.color = new Color(1.0f, 0.38f, 0.06f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1.0f, 0.38f, 0.06f));
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", lavaGlow);
                r.sharedMaterial = mat;
            }

            var anim = go.AddComponent<EnvironmentSurfaceAnimator>();
            anim.Configure(new Vector2(0.015f, -0.022f), true, lavaGlow);

            var hazard = go.AddComponent<EnvironmentalHazardVolume>();
            hazard.Configure(EnvironmentHazardType.LavaBurn, size.x * 0.48f, size.y * 0.48f, tickDamage);
        }

        private static void CreateAncientTree(Transform parent, string name, Vector3 pos, float scale, Shader litShader)
        {
            var tree = new GameObject(name);
            tree.transform.SetParent(parent, false);
            tree.transform.position = pos;
            tree.transform.localScale = Vector3.one * scale;

            CreatePart(tree.transform, PrimitiveType.Cylinder, "Trunk", new Vector3(0f, 2.4f, 0f), new Vector3(0.60f, 2.4f, 0.60f), new Color(0.20f, 0.14f, 0.10f), litShader);
            CreatePart(tree.transform, PrimitiveType.Sphere, "CanopyLower", new Vector3(0f, 4.4f, 0f), new Vector3(3.8f, 1.9f, 3.8f), new Color(0.11f, 0.28f, 0.13f), litShader);
            CreatePart(tree.transform, PrimitiveType.Sphere, "CanopySide", new Vector3(0.9f, 4.9f, 0.6f), new Vector3(2.5f, 1.5f, 2.5f), new Color(0.14f, 0.34f, 0.15f), litShader);
            CreatePart(tree.transform, PrimitiveType.Sphere, "CanopyUpper", new Vector3(-0.4f, 5.8f, -0.3f), new Vector3(2.4f, 1.6f, 2.4f), new Color(0.16f, 0.37f, 0.17f), litShader);
        }

        private static void CreateBambooCluster(Transform parent, string name, Vector3 pos, float scale, Shader litShader, System.Random rng)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.localScale = Vector3.one * scale;
            int stalks = 4;
            for (int i = 0; i < stalks; i++)
            {
                float ox = (float)(rng.NextDouble() - 0.5) * 1.6f;
                float oz = (float)(rng.NextDouble() - 0.5) * 1.6f;
                float h = 3.2f + (float)rng.NextDouble() * 2.4f;
                var stalk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stalk.name = $"Bamboo_{i}";
                stalk.transform.SetParent(root.transform, false);
                stalk.transform.localPosition = new Vector3(ox, h * 0.5f, oz);
                stalk.transform.localRotation = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 10f, 0f, (float)(rng.NextDouble() - 0.5) * 10f);
                stalk.transform.localScale = new Vector3(0.18f, h * 0.5f, 0.18f);
                ApplyMat(stalk.GetComponent<Renderer>(), new Color(0.18f, 0.44f, 0.18f), litShader);
            }
        }

        private static void CreateBoulderCluster(Transform parent, string name, Vector3 pos, float scale, Color baseCol, Color topCol, Shader litShader, System.Random rng)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.localScale = Vector3.one * scale;
            for (int i = 0; i < 3; i++)
            {
                float ox = (float)(rng.NextDouble() - 0.5) * 2.2f;
                float oz = (float)(rng.NextDouble() - 0.5) * 2.2f;
                float sx = 1.4f + (float)rng.NextDouble() * 1.8f;
                float sy = 0.9f + (float)rng.NextDouble() * 1.2f;
                float sz = 1.4f + (float)rng.NextDouble() * 1.6f;
                var rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                rock.name = $"Rock_{i}";
                rock.transform.SetParent(root.transform, false);
                rock.transform.localPosition = new Vector3(ox, sy * 0.32f, oz);
                rock.transform.localRotation = Quaternion.Euler((float)rng.NextDouble() * 25f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 25f);
                rock.transform.localScale = new Vector3(sx, sy, sz);
                ApplyMat(rock.GetComponent<Renderer>(), i == 0 ? topCol : baseCol, litShader);
            }
        }

        private static void CreateSnowPineTree(Transform parent, string name, Vector3 pos, float scale, Shader litShader)
        {
            var tree = new GameObject(name);
            tree.transform.SetParent(parent, false);
            tree.transform.position = pos;
            tree.transform.localScale = Vector3.one * scale;
            CreatePart(tree.transform, PrimitiveType.Cylinder, "Trunk", new Vector3(0f, 1.8f, 0f), new Vector3(0.42f, 1.8f, 0.42f), new Color(0.18f, 0.13f, 0.10f), litShader);
            CreatePart(tree.transform, PrimitiveType.Sphere, "Bough1", new Vector3(0f, 3.2f, 0f), new Vector3(3.2f, 1.1f, 3.2f), new Color(0.14f, 0.24f, 0.20f), litShader);
            CreatePart(tree.transform, PrimitiveType.Sphere, "SnowCap1", new Vector3(0f, 3.55f, 0f), new Vector3(2.9f, 0.7f, 2.9f), new Color(0.88f, 0.94f, 1.0f), litShader);
            CreatePart(tree.transform, PrimitiveType.Sphere, "Bough2", new Vector3(0f, 4.7f, 0f), new Vector3(2.2f, 1.0f, 2.2f), new Color(0.16f, 0.27f, 0.22f), litShader);
            CreatePart(tree.transform, PrimitiveType.Sphere, "SnowCap2", new Vector3(0f, 5.05f, 0f), new Vector3(1.9f, 0.7f, 1.9f), new Color(0.92f, 0.96f, 1.0f), litShader);
        }

        private static void CreateIceCrystalCluster(Transform parent, string name, Vector3 pos, float scale, Shader litShader, System.Random rng)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.localScale = Vector3.one * scale;
            for (int i = 0; i < 3; i++)
            {
                float h = 3.5f + (float)rng.NextDouble() * 5.5f;
                var shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shard.name = $"IceShard_{i}";
                shard.transform.SetParent(root.transform, false);
                shard.transform.localPosition = new Vector3((i - 1) * 0.7f, h * 0.35f, (float)(rng.NextDouble() - 0.5) * 0.8f);
                shard.transform.localRotation = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 28f, (float)rng.NextDouble() * 90f, (float)(rng.NextDouble() - 0.5) * 28f);
                shard.transform.localScale = new Vector3(0.95f, h, 0.95f);
                ApplyTransparentMat(shard.GetComponent<Renderer>(), new Color(0.65f, 0.88f, 1.0f, 0.78f), litShader, new Color(0.35f, 0.72f, 1.0f) * 0.45f);
            }
        }

        private static void CreateBasaltSpireCluster(Transform parent, string name, Vector3 pos, float scale, Shader litShader, System.Random rng)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.localScale = Vector3.one * scale;
            for (int i = 0; i < 3; i++)
            {
                float h = 3.2f + (float)rng.NextDouble() * 6.5f;
                var spire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                spire.name = $"Basalt_{i}";
                spire.transform.SetParent(root.transform, false);
                spire.transform.localPosition = new Vector3((i - 1) * 0.9f, h * 0.35f, (float)(rng.NextDouble() - 0.5) * 0.9f);
                spire.transform.localRotation = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 24f, (float)rng.NextDouble() * 180f, (float)(rng.NextDouble() - 0.5) * 24f);
                spire.transform.localScale = new Vector3(1.1f, h * 0.5f, 1.1f);
                ApplyMat(spire.GetComponent<Renderer>(), new Color(0.11f, 0.08f, 0.08f), litShader, i == 0 ? new Color(1.0f, 0.25f, 0.05f) * 0.55f : default);
            }
        }

        private static void CreateRuinedSandstonePillar(Transform parent, string name, Vector3 pos, float scale, Shader litShader, System.Random rng)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.localScale = Vector3.one * scale;
            float h = 3.6f + (float)rng.NextDouble() * 4.5f;
            var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillar.name = "BrokenPillar";
            pillar.transform.SetParent(root.transform, false);
            pillar.transform.localPosition = new Vector3(0f, h * 0.4f, 0f);
            pillar.transform.localRotation = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 18f, 0f, (float)(rng.NextDouble() - 0.5) * 18f);
            pillar.transform.localScale = new Vector3(1.4f, h * 0.5f, 1.4f);
            ApplyMat(pillar.GetComponent<Renderer>(), new Color(0.50f, 0.36f, 0.22f), litShader);
            CreatePart(root.transform, PrimitiveType.Cube, "RubbleBase", new Vector3(1.1f, 0.45f, 0.6f), new Vector3(1.8f, 0.9f, 1.4f), new Color(0.42f, 0.30f, 0.18f), litShader);
        }

        private static void CreateDesertCactusOrDeadTree(Transform parent, string name, Vector3 pos, float scale, Shader litShader, bool isCactus, bool isCharred = false)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.localScale = Vector3.one * scale;
            Color col = isCactus ? new Color(0.20f, 0.38f, 0.18f) : (isCharred ? new Color(0.08f, 0.06f, 0.06f) : new Color(0.32f, 0.24f, 0.16f));
            CreatePart(root.transform, PrimitiveType.Cylinder, "Stem", new Vector3(0f, 1.5f, 0f), new Vector3(0.45f, 1.5f, 0.45f), col, litShader);
            var armL = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            armL.transform.SetParent(root.transform, false);
            armL.transform.localPosition = new Vector3(-0.55f, 1.9f, 0f);
            armL.transform.localRotation = Quaternion.Euler(0f, 0f, 38f);
            armL.transform.localScale = new Vector3(0.28f, 0.75f, 0.28f);
            ApplyMat(armL.GetComponent<Renderer>(), col, litShader);
            var armR = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            armR.transform.SetParent(root.transform, false);
            armR.transform.localPosition = new Vector3(0.55f, 2.2f, 0f);
            armR.transform.localRotation = Quaternion.Euler(0f, 0f, -35f);
            armR.transform.localScale = new Vector3(0.26f, 0.65f, 0.26f);
            ApplyMat(armR.GetComponent<Renderer>(), col, litShader);
        }

        private static void CreateStarCrystalCluster(Transform parent, string name, Vector3 pos, float scale, Shader litShader, System.Random rng)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.localScale = Vector3.one * scale;
            for (int i = 0; i < 3; i++)
            {
                float h = 3.5f + (float)rng.NextDouble() * 5.0f;
                var shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shard.transform.SetParent(root.transform, false);
                shard.transform.localPosition = new Vector3((i - 1) * 0.75f, h * 0.35f, (float)(rng.NextDouble() - 0.5) * 0.7f);
                shard.transform.localRotation = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 26f, (float)rng.NextDouble() * 120f, (float)(rng.NextDouble() - 0.5) * 26f);
                shard.transform.localScale = new Vector3(0.85f, h, 0.85f);
                ApplyMat(shard.GetComponent<Renderer>(), new Color(0.16f, 0.22f, 0.42f), litShader, new Color(0.32f, 0.58f, 0.95f) * 0.65f);
            }
        }

        private static void CreateJadeCluster(Transform parent, string name, Vector3 pos, float scale, Shader litShader, System.Random rng)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.localScale = Vector3.one * scale;
            for (int i = 0; i < 3; i++)
            {
                float h = 3.2f + (float)rng.NextDouble() * 5.0f;
                var jade = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                jade.transform.SetParent(root.transform, false);
                jade.transform.localPosition = new Vector3((i - 1) * 0.75f, h * 0.35f, (float)(rng.NextDouble() - 0.5) * 0.7f);
                jade.transform.localRotation = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 22f, (float)rng.NextDouble() * 90f, (float)(rng.NextDouble() - 0.5) * 22f);
                jade.transform.localScale = new Vector3(0.95f, h * 0.5f, 0.95f);
                ApplyMat(jade.GetComponent<Renderer>(), new Color(0.14f, 0.32f, 0.28f), litShader, new Color(0.28f, 0.85f, 0.65f) * 0.65f);
            }
        }

        private static Terrain BuildSculptedTerrain(Transform parent, string eraKey, Color earthColA, Color earthColB)
        {
            const int res = 257;
            const float worldSize = 400f;
            const float maxHeight = 65f;
            Vector3 originOffset = new Vector3(-worldSize * 0.5f, 0f, -worldSize * 0.5f);

            var terrainData = new TerrainData
            {
                heightmapResolution = res,
                size = new Vector3(worldSize, maxHeight, worldSize)
            };

            string extMapPath = eraKey == "Beidou"
                ? "Assets/All In One - Heightmaps/Heightmaps/CanyonsV1/T_HeightMap4k.png"
                : "Assets/All In One - Heightmaps/Heightmaps/CanyonsV2/T_HeightMap4k.png";
            Texture2D extHeightmap = LoadReadableHeightmap(extMapPath);

            float seedOffset = eraKey == "Beidou" ? 800f : (eraKey == "Kunlun" ? 1600f : 200f);
            float[,] heights = new float[res, res];
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    float u = x / (float)(res - 1);
                    float v = z / (float)(res - 1);
                    float wx = originOffset.x + u * worldSize;
                    float wz = originOffset.z + v * worldSize;

                    float dist = Vector2.Distance(new Vector2(wx, wz), Vector2.zero);
                    float basinMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(24f, 55f, dist));
                    float featureMask = 1f;
                    float featureDepression = 0f;

                    if (eraKey == "Beidou")
                    {
                        float poolDist = Vector2.Distance(new Vector2(wx, wz), new Vector2(68f, 72f));
                        featureMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(46f, 82f, poolDist));
                        featureDepression = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(26f, 44f, poolDist))) * 0.024f;
                    }
                    else if (eraKey == "Kunlun")
                    {
                        float fissureDist = DistanceToSegment(new Vector2(wx, wz), new Vector2(-93f, 25f), new Vector2(-57f, 105f));
                        featureMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(28f, 54f, fissureDist));
                        featureDepression = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18f, 28f, fissureDist))) * 0.024f;
                    }

                    float combinedMask = Mathf.Min(basinMask, featureMask);
                    float n1 = Mathf.PerlinNoise((wx + seedOffset) * 0.016f, (wz + seedOffset) * 0.016f);
                    float extH = extHeightmap != null ? extHeightmap.GetPixelBilinear(u, v).grayscale : n1;
                    float relief = Mathf.Lerp(n1, extH, extHeightmap != null ? 0.72f : 0f);
                    float edgeRim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(120f, 195f, dist));

                    heights[z, x] = Mathf.Clamp01(0.032f + (relief * 0.48f + edgeRim * 0.52f) * combinedMask - featureDepression);
                }
            }
            heights = SmoothHeightmap(heights, res, passes: 2);
            terrainData.SetHeights(0, 0, heights);
            AssetDatabase.CreateAsset(terrainData, $"{GeneratedDir}/Terrain_{eraKey}.asset");

            var earthTex = LoadPbrAlbedo("aerial_ground_rock") ?? CreateNoiseTexture($"{eraKey}_EarthTex", earthColA, earthColB, 14f);
            var earthNorm = LoadPbrNormal("aerial_ground_rock");
            var rockTex = LoadPbrAlbedo("aerial_rocks_02") ?? CreateNoiseTexture($"{eraKey}_RockTex", new Color(0.10f, 0.10f, 0.12f), new Color(0.18f, 0.18f, 0.21f), 26f);
            var rockNorm = LoadPbrNormal("aerial_rocks_02");

            var layerEarth = new TerrainLayer { diffuseTexture = earthTex, normalMapTexture = earthNorm, diffuseRemapMax = earthColB * 2.5f, tileSize = new Vector2(12f, 12f) };
            var layerRock = new TerrainLayer { diffuseTexture = rockTex, normalMapTexture = rockNorm, diffuseRemapMax = earthColA * 2.2f, tileSize = new Vector2(14f, 14f) };
            AssetDatabase.CreateAsset(layerEarth, $"{GeneratedDir}/Layer_{eraKey}_Earth.terrainlayer");
            AssetDatabase.CreateAsset(layerRock, $"{GeneratedDir}/Layer_{eraKey}_Rock.terrainlayer");
            terrainData.terrainLayers = new[] { layerEarth, layerRock };

            int alphaRes = 128;
            terrainData.alphamapResolution = alphaRes;
            float[,,] splats = new float[alphaRes, alphaRes, 2];
            for (int y = 0; y < alphaRes; y++)
            {
                for (int x = 0; x < alphaRes; x++)
                {
                    float steepness = terrainData.GetSteepness(x / (float)(alphaRes - 1), y / (float)(alphaRes - 1));
                    float rockWeight = Mathf.Clamp01((steepness - 12f) / 22f);
                    splats[y, x, 0] = 1f - rockWeight;
                    splats[y, x, 1] = rockWeight;
                }
            }
            terrainData.SetAlphamaps(0, 0, splats);
            PopulateTerrainDetails(terrainData, worldSize, villageSafeRadius: 24f, minWaterHeight: 1.5f);

            var terrainGo = Terrain.CreateTerrainGameObject(terrainData);
            terrainGo.name = $"Terrain_{eraKey}";
            terrainGo.transform.SetParent(parent, false);
            terrainGo.transform.position = originOffset;
            var terrain = terrainGo.GetComponent<Terrain>();
            if (terrain != null) terrain.detailObjectDistance = 120f;
            return terrain;
        }

        private static Transform BuildRiverOfTimeZone(Transform parent, Shader litShader)
        {
            // Glowing River of Time bridge & temporal pillars
            CreateLitBox(parent, "River_BridgeDeck", new Vector3(0f, -0.25f, 12f), new Vector3(8f, 0.5f, 44f), new Color(0.18f, 0.16f, 0.36f), litShader, new Color(0.35f, 0.30f, 0.85f) * 1.4f);
            for (int i = -3; i <= 5; i++)
            {
                float z = i * 5f;
                CreateLitBox(parent, $"TimePillar_L_{i}", new Vector3(-5.5f, 4f, z), new Vector3(0.8f, 8f, 0.8f), new Color(0.75f, 0.65f, 0.25f), litShader, new Color(0.95f, 0.78f, 0.35f) * 2.2f);
                CreateLitBox(parent, $"TimePillar_R_{i}", new Vector3(5.5f, 4f, z), new Vector3(0.8f, 8f, 0.8f), new Color(0.35f, 0.55f, 0.95f), litShader, new Color(0.45f, 0.68f, 1.0f) * 2.2f);
            }
            BuildAmbientParticles(parent, new Vector3(0f, 3f, 12f), new Color(0.65f, 0.60f, 1.0f, 0.7f), new Vector3(30f, 10f, 50f));

            var anchor = new GameObject("River_SpawnAnchor").transform;
            anchor.SetParent(parent, false);
            anchor.position = new Vector3(0f, 0.5f, 0f);
            return anchor;
        }

        private static float SeamlessFbm(float u, float v, float baseFreq, int octaves, float seed)
        {
            float sum = 0f;
            float amp = 0.5f;
            float norm = 0f;
            float freq = baseFreq;
            for (int o = 0; o < octaves; o++)
            {
                // 4D torus-mapped Perlin approximation via seamless 2D blend
                float n00 = Mathf.PerlinNoise(u * freq + seed, v * freq + seed);
                float n10 = Mathf.PerlinNoise((u - 1f) * freq + seed, v * freq + seed);
                float n01 = Mathf.PerlinNoise(u * freq + seed, (v - 1f) * freq + seed);
                float n11 = Mathf.PerlinNoise((u - 1f) * freq + seed, (v - 1f) * freq + seed);
                float nx0 = Mathf.Lerp(n00, n10, u);
                float nx1 = Mathf.Lerp(n01, n11, u);
                sum += Mathf.Lerp(nx0, nx1, v) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2f;
                seed += 37.3f;
            }
            return sum / norm;
        }

        private static Texture2D CreateSeamlessSnowTexture(string name, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color deepShadow = new Color(0.72f, 0.82f, 0.92f);
            Color midSnow = new Color(0.89f, 0.94f, 0.98f);
            Color crestWhite = new Color(0.98f, 0.99f, 1.0f);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float drift = SeamlessFbm(u, v + SeamlessFbm(u, v, 3f, 2, 11f) * 0.12f, 5f, 4, 23f);
                    float grain = SeamlessFbm(u, v, 24f, 2, 91f);
                    float t = Mathf.Clamp01(drift * 0.8f + grain * 0.2f);
                    Color c = t < 0.45f
                        ? Color.Lerp(deepShadow, midSnow, t / 0.45f)
                        : Color.Lerp(midSnow, crestWhite, (t - 0.45f) / 0.55f);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.Apply();
            AssetDatabase.CreateAsset(tex, $"{GeneratedDir}/{name}.asset");
            return tex;
        }

        private static Texture2D CreateSeamlessVolcanicTexture(string name, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color ashDark = new Color(0.08f, 0.07f, 0.07f);
            Color basaltMid = new Color(0.18f, 0.15f, 0.14f);
            Color cinderDust = new Color(0.26f, 0.20f, 0.17f);
            Color emberCrack = new Color(0.45f, 0.13f, 0.04f);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float baseNoise = SeamlessFbm(u, v, 6f, 4, 41f);
                    float grit = SeamlessFbm(u, v, 28f, 2, 107f);
                    float ridge = 1f - Mathf.Abs(SeamlessFbm(u, v, 8f, 3, 73f) * 2f - 1f);
                    float crackMask = Mathf.SmoothStep(0.86f, 0.97f, ridge);

                    Color rockCol = baseNoise < 0.55f
                        ? Color.Lerp(ashDark, basaltMid, baseNoise / 0.55f)
                        : Color.Lerp(basaltMid, cinderDust, (baseNoise - 0.55f) / 0.45f);
                    rockCol = Color.Lerp(rockCol, ashDark, (1f - grit) * 0.25f);
                    Color finalCol = Color.Lerp(rockCol, emberCrack, crackMask * 0.72f);
                    tex.SetPixel(x, y, finalCol);
                }
            }
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.Apply();
            AssetDatabase.CreateAsset(tex, $"{GeneratedDir}/{name}.asset");
            return tex;
        }

        private static Texture2D CreateNoiseTexture(string name, Color colA, Color colB, float scale)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float n = SeamlessFbm(u, v, Mathf.Max(2f, Mathf.Round(scale * 0.4f)), 3, 17f);
                    tex.SetPixel(x, y, Color.Lerp(colA, colB, n));
                }
            }
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.Apply();
            AssetDatabase.CreateAsset(tex, $"{GeneratedDir}/{name}.asset");
            return tex;
        }

        private static void BuildAmbientParticles(Transform parent, Vector3 pos, Color particleColor, Vector3 boxScale)
        {
            var go = new GameObject("Ambient_SpiritMotes");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.maxParticles = 320;
            main.startLifetime = 6f;
            main.startSpeed = 0.4f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startColor = particleColor;

            var emission = ps.emission;
            emission.rateOverTime = 45f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxScale;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (renderer != null && pShader != null)
            {
                renderer.material = new Material(pShader);
            }
        }

        private static Transform BuildDaHuangZone(Transform parent, Vector3 center, Shader litShader, Terrain terrain = null)
        {
            var zone = new GameObject("Zone_DaHuang").transform;
            zone.SetParent(parent, false);

            // Multi-tier Stepped Stone Altar
            CreateLitBox(zone, "Altar_Tier1", center + new Vector3(0f, 0.15f, 0f), new Vector3(12f, 0.3f, 12f), new Color(0.22f, 0.19f, 0.15f), litShader);
            CreateLitBox(zone, "Altar_Tier2", center + new Vector3(0f, 0.32f, 0f), new Vector3(8f, 0.12f, 8f), new Color(0.28f, 0.24f, 0.18f), litShader);
            CreateLitBox(zone, "Altar_GoldRim", center + new Vector3(0f, 0.39f, 0f), new Vector3(5.5f, 0.04f, 5.5f), new Color(0.75f, 0.58f, 0.22f), litShader, new Color(0.9f, 0.68f, 0.22f) * 0.9f);

            // Stone Village Gate (North Exit to Great Wilderness Hunting Grounds)
            CreateLitBox(zone, "Gate_Pillar_L", center + new Vector3(-5.2f, 3.8f, 28f), new Vector3(1.4f, 7.6f, 1.4f), new Color(0.22f, 0.19f, 0.17f), litShader);
            CreateLitBox(zone, "Gate_Pillar_R", center + new Vector3(5.2f, 3.8f, 28f), new Vector3(1.4f, 7.6f, 1.4f), new Color(0.22f, 0.19f, 0.17f), litShader);
            CreateLitBox(zone, "Gate_Beam_Top", center + new Vector3(0f, 7.3f, 28f), new Vector3(14f, 1.1f, 1.8f), new Color(0.25f, 0.21f, 0.17f), litShader);
            CreateLitBox(zone, "Gate_RunePlaque", center + new Vector3(0f, 6.0f, 28f), new Vector3(3.6f, 0.8f, 1.55f), new Color(0.85f, 0.65f, 0.22f), litShader, new Color(1.0f, 0.75f, 0.25f) * 1.8f);

            // Stone Village Perimeter Palisade Fence (circular enclosure with opening only at the North Gate)
            BuildStoneVillagePalisade(zone, center, radius: 28.5f, gateHalfWidth: 4.6f, litShader, terrain);

            // Stone Village Houses (snapped to local terrain height)
            CreateStoneHouse(zone, "StoneHouse_01", new Vector3(center.x - 16f, terrain != null ? SampleTerrainY(terrain, center.x - 16f, center.z + 6f) : center.y, center.z + 6f), 20f, litShader);
            CreateStoneHouse(zone, "StoneHouse_02", new Vector3(center.x - 18f, terrain != null ? SampleTerrainY(terrain, center.x - 18f, center.z - 10f) : center.y, center.z - 10f), 65f, litShader);
            CreateStoneHouse(zone, "StoneHouse_03", new Vector3(center.x + 16f, terrain != null ? SampleTerrainY(terrain, center.x + 16f, center.z + 8f) : center.y, center.z + 8f), -25f, litShader);
            CreateStoneHouse(zone, "StoneHouse_04", new Vector3(center.x + 18f, terrain != null ? SampleTerrainY(terrain, center.x + 18f, center.z - 9f) : center.y, center.z - 9f), -70f, litShader);
            CreateStoneHouse(zone, "StoneHouse_05", new Vector3(center.x - 10f, terrain != null ? SampleTerrainY(terrain, center.x - 10f, center.z - 20f) : center.y, center.z - 20f), 10f, litShader);
            CreateStoneHouse(zone, "StoneHouse_06", new Vector3(center.x + 11f, terrain != null ? SampleTerrainY(terrain, center.x + 11f, center.z - 19f) : center.y, center.z - 19f), -15f, litShader);

            // Bronze Cauldron
            CreateLitBox(zone, "BronzeCauldron_Base", center + new Vector3(12f, 0.9f, -1f), new Vector3(2.2f, 1.8f, 2.2f), new Color(0.26f, 0.20f, 0.12f), litShader, new Color(0.8f, 0.35f, 0.1f) * 0.5f);

            // Giant Broken Ancient Sword Landmark (Outskirts)
            float swordGroundY = terrain != null ? SampleTerrainY(terrain, center.x - 38f, center.z + 48f) : center.y;
            var sword = CreateLitBoxReturn(zone, "Giant_BrokenSword", new Vector3(center.x - 38f, swordGroundY + 6.5f, center.z + 48f), new Vector3(0.7f, 15f, 2.6f), new Color(0.28f, 0.26f, 0.25f), litShader, new Color(0.8f, 0.55f, 0.2f) * 0.5f);
            sword.transform.rotation = Quaternion.Euler(12f, 25f, -15f);

            // Ancient Ruins Pillars in Hunting Grounds
            float pillar1GroundY = terrain != null ? SampleTerrainY(terrain, center.x + 40f, center.z + 65f) : center.y;
            float pillar2GroundY = terrain != null ? SampleTerrainY(terrain, center.x - 42f, center.z + 105f) : center.y;
            CreateLitBox(zone, "Ruins_Pillar_1", new Vector3(center.x + 40f, pillar1GroundY + 5f, center.z + 65f), new Vector3(2.2f, 10f, 2.2f), new Color(0.22f, 0.20f, 0.18f), litShader);
            CreateLitBox(zone, "Ruins_Pillar_2", new Vector3(center.x - 42f, pillar2GroundY + 5f, center.z + 105f), new Vector3(2.2f, 10f, 2.2f), new Color(0.22f, 0.20f, 0.18f), litShader);

            // 6 Rune Monolith Pillars around altar
            for (int i = 0; i < 6; i++)
            {
                float rad = i * Mathf.PI * 2f / 6f;
                Vector3 pPos = center + new Vector3(Mathf.Cos(rad) * 11.5f, 3f, Mathf.Sin(rad) * 11.5f);
                CreateLitBox(zone, $"Monolith_{i}", pPos, new Vector3(1.3f, 6f, 1.3f), new Color(0.20f, 0.18f, 0.16f), litShader);
                CreateLitBox(zone, $"Monolith_Rune_{i}", pPos + Vector3.up * 1.2f, new Vector3(1.42f, 0.25f, 1.42f), new Color(0.9f, 0.7f, 0.25f), litShader, new Color(1.0f, 0.75f, 0.25f) * 2.2f);
            }

            // Floating Sky Island for Flight Trial
            CreateLitBox(zone, "FloatingIsland_Core", center + new Vector3(0f, 13f, -15f), new Vector3(10f, 1.2f, 10f), new Color(0.24f, 0.20f, 0.16f), litShader);
            CreateLitBox(zone, "FloatingIsland_Rim", center + new Vector3(0f, 13.65f, -15f), new Vector3(8f, 0.15f, 8f), new Color(0.85f, 0.65f, 0.22f), litShader, new Color(0.95f, 0.75f, 0.25f) * 1.2f);

            var anchor = new GameObject("DaHuang_SpawnAnchor").transform;
            anchor.SetParent(zone, false);
            anchor.position = new Vector3(center.x, terrain != null ? SampleTerrainY(terrain, center.x, center.z + 8.0f) + 0.25f : center.y + 0.25f, center.z + 8.0f);
            return anchor;
        }

        private static void BuildStoneVillagePalisade(Transform parent, Vector3 center, float radius, float gateHalfWidth, Shader litShader, Terrain terrain)
        {
            var palisadeRoot = new GameObject("StoneVillage_Palisade").transform;
            palisadeRoot.SetParent(parent, false);

            Material barkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/TerrainSampleAssets/Prefabs/Trees/Conifer/Materials/Conifer_Bark.mat");
            Color woodColor = new Color(0.28f, 0.20f, 0.13f);
            Color lashColor = new Color(0.22f, 0.19f, 0.16f);

            int postCount = 108;
            Vector3? prevPostPos = null;

            for (int i = 0; i <= postCount; i++)
            {
                float angle = (i % postCount) * (Mathf.PI * 2f / postCount);
                float x = center.x + Mathf.Cos(angle) * radius;
                float z = center.z + Mathf.Sin(angle) * radius;

                // Leave only the North Village Gate open (between Gate_Pillar_L and Gate_Pillar_R)
                bool isGateOpening = z > center.z + 18f && Mathf.Abs(x - center.x) < gateHalfWidth;
                if (isGateOpening)
                {
                    prevPostPos = null;
                    continue;
                }

                float groundY = terrain != null ? SampleTerrainY(terrain, x, z) : center.y;
                Vector3 postBase = new Vector3(x, groundY, z);

                if (i < postCount)
                {
                    float postHeight = 2.65f + (i % 3) * 0.18f;
                    var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    post.name = $"Palisade_Post_{i}";
                    post.transform.SetParent(palisadeRoot, false);
                    post.transform.position = postBase + Vector3.up * (postHeight * 0.5f - 0.15f);
                    post.transform.localScale = new Vector3(0.32f, postHeight * 0.5f, 0.32f);
                    var postRenderer = post.GetComponent<Renderer>();
                    if (barkMat != null && postRenderer != null)
                    {
                        var mat = new Material(barkMat);
                        mat.shader = litShader ?? mat.shader;
                        mat.color = woodColor;
                        postRenderer.sharedMaterial = mat;
                    }
                    else
                    {
                        ApplyMat(postRenderer, woodColor, litShader);
                    }
                }

                if (prevPostPos.HasValue)
                {
                    Vector3 a = prevPostPos.Value;
                    Vector3 b = postBase;
                    Vector3 delta = b - a;
                    float segLen = delta.magnitude;
                    if (segLen > 0.05f && segLen < 4.0f)
                    {
                        Vector3 mid = (a + b) * 0.5f;
                        Quaternion rot = Quaternion.LookRotation(delta.normalized, Vector3.up);

                        for (int r = 0; r < 2; r++)
                        {
                            float railY = r == 0 ? 0.95f : 1.95f;
                            var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            rail.name = $"Palisade_Rail_{i}_{r}";
                            rail.transform.SetParent(palisadeRoot, false);
                            rail.transform.position = mid + Vector3.up * railY;
                            rail.transform.rotation = rot;
                            rail.transform.localScale = new Vector3(0.16f, 0.18f, segLen + 0.12f);
                            ApplyMat(rail.GetComponent<Renderer>(), lashColor, litShader);
                        }
                    }
                }

                prevPostPos = postBase;
            }
        }

        private static Transform BuildBeidouZone(Transform parent, Vector3 center, Shader litShader)
        {
            var zone = new GameObject("Zone_Beidou").transform;
            zone.SetParent(parent, false);

            CreateLitBox(zone, "BronzeAltar", center + new Vector3(0f, 0.15f, 0f), new Vector3(12f, 0.3f, 12f), new Color(0.16f, 0.14f, 0.12f), litShader);

            for (int i = 0; i < 9; i++)
            {
                float rad = i * Mathf.PI * 2f / 9f;
                Vector3 orbPos = center + new Vector3(Mathf.Cos(rad) * 10.5f, 4.5f + (i % 2) * 1.8f, Mathf.Sin(rad) * 10.5f);
                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = $"Beidou_StarOrb_{i}";
                orb.transform.SetParent(zone, false);
                orb.transform.position = orbPos;
                orb.transform.localScale = Vector3.one * 1.0f;
                ApplyMat(orb.GetComponent<Renderer>(), new Color(0.3f, 0.6f, 1f), litShader, new Color(0.35f, 0.65f, 1f) * 2.8f);
            }

            var anchor = new GameObject("Beidou_SpawnAnchor").transform;
            anchor.SetParent(zone, false);
            anchor.position = center + new Vector3(0f, 0.5f, 0f);
            return anchor;
        }

        private static Transform BuildKunlunZone(Transform parent, Vector3 center, Shader litShader)
        {
            var zone = new GameObject("Zone_Kunlun").transform;
            zone.SetParent(parent, false);

            CreateLitBox(zone, "Kunlun_Altar", center + new Vector3(0f, 0.15f, 0f), new Vector3(12f, 0.3f, 12f), new Color(0.10f, 0.16f, 0.15f), litShader);
            for (int i = 0; i < 4; i++)
            {
                float rad = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                Vector3 cPos = center + new Vector3(Mathf.Cos(rad) * 9.5f, 3.5f, Mathf.Sin(rad) * 9.5f);
                CreateLitBox(zone, $"Kunlun_Crystal_{i}", cPos, new Vector3(1.3f, 5.5f, 1.3f), new Color(0.15f, 0.65f, 0.55f), litShader, new Color(0.2f, 0.85f, 0.68f) * 2.0f);
            }

            var anchor = new GameObject("Kunlun_SpawnAnchor").transform;
            anchor.SetParent(zone, false);
            anchor.position = center + new Vector3(0f, 0.5f, 0f);
            return anchor;
        }

        private static GameObject BuildPlayerCultivator(
            Vector3 pos, Shader litShader,
            out EntityActorTag playerTag, out CharacterMotor motor, out InputIntentAdapter inputAdapter)
        {
            var player = new GameObject("Player_Graybox");
            player.transform.position = pos;

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.85f;
            cc.radius = 0.36f;
            cc.center = new Vector3(0f, 0.92f, 0f);

            // Use Starter Assets ThirdPerson Armature.fbx (with custom Cultivator Hero skin) -> fallback to Mixamo / Procedural
            var starterArmature = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Starter Assets/Runtime/ThirdPersonController/Character/Models/Armature.fbx");
            var mixamoPrefab = starterArmature ?? ExternalAssetIntegrator.FindPlayerCharacterPrefab();
            if (mixamoPrefab != null)
            {
                var modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(mixamoPrefab);
                modelInstance.name = starterArmature != null ? "StarterAssets_PlayerModel" : "Mixamo_PlayerModel";
                modelInstance.transform.SetParent(player.transform, false);
                modelInstance.transform.localPosition = Vector3.zero;
                foreach (var extraCol in modelInstance.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(extraCol);
                }
                var anim = modelInstance.GetComponentInChildren<Animator>(true) ?? modelInstance.AddComponent<Animator>();
                if (anim.runtimeAnimatorController == null)
                {
                    anim.runtimeAnimatorController = ExternalAssetIntegrator.FindStarterAssetsAnimatorController()
                        ?? ExternalAssetIntegrator.EnsureDefaultHumanoidAnimatorController();
                }
                if (anim.GetComponent<CharacterAnimationEventRelay>() == null)
                {
                    anim.gameObject.AddComponent<CharacterAnimationEventRelay>();
                }
                if (starterArmature != null)
                {
                    XianxiaCharacterOutfitBuilder.ApplyOutfit(
                        modelInstance,
                        XianxiaCharacterOutfitBuilder.GetPlayerProfile(),
                        litShader);
                }
            }
            else
            {
                ProceduralModelFactory.BuildStylizedHumanoid(
                    player.transform,
                    "Procedural_CultivatorHero",
                    HumanoidStyle.CultivatorHero,
                    new Color(0.11f, 0.11f, 0.14f),
                    new Color(0.85f, 0.68f, 0.26f),
                    litShader,
                    withAuraRing: false);
            }

            var trail = player.AddComponent<TrailRenderer>();
            trail.time = 0.28f;
            trail.startWidth = 0.25f;
            trail.endWidth = 0.02f;
            Shader trailShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? litShader;
            if (trailShader != null)
            {
                var tMat = new Material(trailShader);
                tMat.color = new Color(0.90f, 0.72f, 0.28f, 0.6f);
                trail.material = tMat;
            }

            playerTag = player.AddComponent<EntityActorTag>();
            SetSerializedField(playerTag, "isPlayer", true);

            var playerHurtbox = player.AddComponent<HurtboxTarget>();
            SetSerializedField(playerHurtbox, "actorTag", playerTag);
            player.AddComponent<HitboxDriver>();
            player.AddComponent<CharacterAnimatorBridge>();

            motor = player.AddComponent<CharacterMotor>();
            inputAdapter = player.AddComponent<InputIntentAdapter>();
            return player;
        }

        private static void CreateStoneHouse(Transform parent, string name, Vector3 pos, float yaw, Shader litShader)
        {
            var house = new GameObject(name);
            house.transform.SetParent(parent, false);
            house.transform.position = pos;
            house.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            var walls = CreateLitBoxReturn(house.transform, "Walls", pos + Vector3.up * 1.8f, new Vector3(5.5f, 3.6f, 6.5f), new Color(0.68f, 0.64f, 0.58f), litShader);
            ApplyStonePbr(walls.GetComponent<Renderer>(), new Vector2(2f, 1.5f));
            var roof = CreateLitBoxReturn(house.transform, "Roof", pos + Vector3.up * 4.0f, new Vector3(6.4f, 0.7f, 7.4f), new Color(0.32f, 0.22f, 0.14f), litShader);
            roof.transform.localRotation = Quaternion.Euler(0f, 0f, 6f);
        }

        private static Texture2D LoadPbrAlbedo(string folder)
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>($"{ArtTexturesDir}/{folder}/albedo.jpg");
        }

        private static Texture2D LoadPbrNormal(string folder)
        {
            string path = $"{ArtTexturesDir}/{folder}/normal.jpg";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void ApplyStonePbr(Renderer r, Vector2 tiling)
        {
            if (r == null || r.sharedMaterial == null) return;
            var albedo = LoadPbrAlbedo("cobblestone_02");
            var normal = LoadPbrNormal("cobblestone_02");
            if (albedo != null)
            {
                r.sharedMaterial.SetTexture("_BaseMap", albedo);
                r.sharedMaterial.SetTextureScale("_BaseMap", tiling);
            }
            if (normal != null)
            {
                r.sharedMaterial.EnableKeyword("_NORMALMAP");
                r.sharedMaterial.SetTexture("_BumpMap", normal);
                r.sharedMaterial.SetTextureScale("_BumpMap", tiling);
            }
        }

        private static void CreateLiuShenNpc(Transform parent, Vector3 pos, Shader litShader)
        {
            var npc = new GameObject("NPC_LiuShen");
            npc.transform.SetParent(parent, false);
            npc.transform.position = pos;

            var col = npc.AddComponent<CapsuleCollider>();
            col.height = 8.6f;
            col.radius = 1.45f;
            col.center = new Vector3(0f, 4.3f, 0f);

            // Tall lightning-struck half-trunk using TerrainSampleAssets bark material
            var trunkGo = new GameObject("LiuShen_LightningSplitTrunk");
            trunkGo.transform.SetParent(npc.transform, false);
            trunkGo.AddComponent<MeshFilter>().sharedMesh =
                ProceduralMeshLibrary.CreateLightningSplitTrunkMesh(18, 12, 1.55f, 0.92f, 8.6f);
            var trunkRenderer = trunkGo.AddComponent<MeshRenderer>();
            var sampleBarkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/TerrainSampleAssets/Prefabs/Trees/Conifer/Materials/Conifer_Bark.mat")
                             ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/TerrainSampleAssets/Prefabs/Trees/Cypress/Materials/Cypress_Bark.mat");
            if (sampleBarkMat != null)
            {
                var charredMat = new Material(sampleBarkMat);
                if (litShader != null && (charredMat.shader == null || !charredMat.shader.name.StartsWith("Universal Render Pipeline/", System.StringComparison.Ordinal)))
                {
                    Texture barkTex = charredMat.HasProperty("_BaseColorMap") ? charredMat.GetTexture("_BaseColorMap")
                                    : (charredMat.HasProperty("_BaseMap") ? charredMat.GetTexture("_BaseMap") : null);
                    Texture barkNorm = charredMat.HasProperty("_NormalMap") ? charredMat.GetTexture("_NormalMap")
                                     : (charredMat.HasProperty("_BumpMap") ? charredMat.GetTexture("_BumpMap") : null);
                    charredMat.shader = litShader;
                    if (barkTex != null && charredMat.HasProperty("_BaseMap")) charredMat.SetTexture("_BaseMap", barkTex);
                    if (barkNorm != null && charredMat.HasProperty("_BumpMap")) charredMat.SetTexture("_BumpMap", barkNorm);
                }
                Color darkChar = new Color(0.24f, 0.20f, 0.17f);
                charredMat.color = darkChar;
                if (charredMat.HasProperty("_BaseColor")) charredMat.SetColor("_BaseColor", darkChar);
                trunkRenderer.sharedMaterial = charredMat;
            }
            else
            {
                ApplyMat(trunkRenderer, new Color(0.14f, 0.11f, 0.09f), litShader);
            }

            // Overgrown altar rocks & ferns from TerrainSampleAssets around the roots
            var rootRocks = LoadEnvPrefabs(
                "Assets/TerrainSampleAssets/Prefabs/Rocks/Rock_Overgrown_A.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Rocks/Rock_Overgrown_B.prefab",
                "Assets/TerrainSampleAssets/Prefabs/Fern_A.prefab");
            var rootRng = new System.Random(777);
            for (int i = 0; i < 6; i++)
            {
                float a = i * (Mathf.PI * 2f / 6f);
                TrySpawnEnvPrefab(npc.transform, rootRocks, rootRng, $"LiuShen_RootStone_{i}",
                    new Vector3(Mathf.Cos(a) * 2.15f, 0f, Mathf.Sin(a) * 2.15f), 0.9f + (i % 2) * 0.35f);
            }

            // Single radiant emerald willow branch growing from the shattered side + drooping willow tendrils
            var branchRoot = new GameObject("LiuShen_EmeraldWillowBranch");
            branchRoot.transform.SetParent(npc.transform, false);
            branchRoot.transform.localPosition = new Vector3(0.85f, 5.4f, 0.3f);

            var branchLimb = CreatePart(branchRoot.transform, PrimitiveType.Cylinder, "WillowBough",
                new Vector3(1.1f, 0.45f, 0f), new Vector3(0.26f, 1.45f, 0.26f),
                new Color(0.18f, 0.48f, 0.26f), litShader, new Color(0.18f, 0.85f, 0.42f) * 0.7f);
            branchLimb.transform.localRotation = Quaternion.Euler(0f, 0f, -64f);

            var foliagePool = LoadEnvPrefabs("Assets/TerrainSampleAssets/Prefabs/Bush_A.prefab");
            if (!TrySpawnEnvPrefab(branchRoot.transform, foliagePool, rootRng, "WillowFoliageCrown", new Vector3(1.85f, 0.85f, 0f), 1.45f))
            {
                CreatePart(branchRoot.transform, PrimitiveType.Sphere, "WillowEmeraldCrown",
                    new Vector3(1.85f, 0.85f, 0f), new Vector3(2.4f, 1.5f, 2.4f),
                    new Color(0.20f, 0.82f, 0.44f), litShader, new Color(0.25f, 0.95f, 0.48f) * 1.4f);
            }

            for (int i = 0; i < 14; i++)
            {
                float ta = i * (Mathf.PI * 2f / 14f);
                float tr = 0.55f + (i % 3) * 0.38f;
                float len = 1.6f + (i % 4) * 0.45f;
                CreatePart(branchRoot.transform, PrimitiveType.Cylinder, $"WillowTendril_{i}",
                    new Vector3(1.85f + Mathf.Cos(ta) * tr, 0.65f - len * 0.5f, Mathf.Sin(ta) * tr),
                    new Vector3(0.045f, len * 0.5f, 0.045f),
                    new Color(0.24f, 0.90f, 0.48f), litShader, new Color(0.28f, 0.98f, 0.52f) * 1.9f);
            }

            // Liu Shen Village Protective Barrier visual ring (radius 30m) — Semi-transparent
            var barrierRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrierRing.name = "LiuShen_VillageBarrierRing";
            barrierRing.transform.SetParent(npc.transform, false);
            barrierRing.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            barrierRing.transform.localScale = new Vector3(60f, 0.04f, 60f);
            Object.DestroyImmediate(barrierRing.GetComponent<Collider>());
            ApplyTransparentMat(barrierRing.GetComponent<Renderer>(), new Color(0.20f, 0.80f, 0.45f, 0.18f), litShader, new Color(0.22f, 0.85f, 0.45f) * 0.45f);

            var npcTag = npc.AddComponent<EntityActorTag>();
            npcTag.ConfigureActor(ActorRole.LiuShen, 29, "npc_liushen", "祭靈・柳神");
            var hurtbox = npc.AddComponent<HurtboxTarget>();
            SetSerializedField(hurtbox, "actorTag", npcTag);
            npc.AddComponent<HitboxDriver>();
            var overhead = npc.AddComponent<EnemyOverheadTag>();
            SetSerializedField(overhead, "actorTag", npcTag);
            SetSerializedField(overhead, "offset", new Vector3(0f, 9.8f, 0f));

            var interactable = npc.AddComponent<KarmaNpcInteractable>();
            interactable.ConfigureNpc("npc_liushen", "祭靈・柳神", "大荒萬靈皆有因果，你既入石村，當守本心。若往時間長河，切莫迷失歲月。");
            SetSerializedField(interactable, "karmaEvent", AssetDatabase.LoadAssetAtPath<KarmaEventSO>($"{DataAssetsDir}/KarmaEvents/KarmaEvent_LiuShen.asset"));
        }

        private static void CreateCultivatorNpc(Transform parent, string objName, Vector3 pos, Color auraColor, string npcId, string displayName, string prompt, Shader litShader, float scaleMult = 1f, int realmLevel = 4, DispositionAlignment disposition = DispositionAlignment.Neutral)
        {
            var npc = new GameObject(objName);
            npc.transform.SetParent(parent, false);
            npc.transform.position = pos;
            npc.transform.localScale = Vector3.one * scaleMult;

            var col = npc.AddComponent<CapsuleCollider>();
            col.height = 1.8f;
            col.center = new Vector3(0f, 0.9f, 0f);

            var starterArmature = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Starter Assets/Runtime/ThirdPersonController/Character/Models/Armature.fbx");
            var npcModelPrefab = starterArmature
                                 ?? ExternalAssetIntegrator.FindNpcCharacterPrefab(npcId)
                                 ?? ExternalAssetIntegrator.FindNpcCharacterPrefab(objName);
            if (npcModelPrefab != null)
            {
                var modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(npcModelPrefab);
                modelInstance.name = starterArmature != null ? $"StarterAssets_{objName}" : $"ExternalNpc_{npcModelPrefab.name}";
                modelInstance.transform.SetParent(npc.transform, false);
                modelInstance.transform.localPosition = Vector3.zero;
                foreach (var extraCol in modelInstance.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(extraCol);
                }
                var anim = modelInstance.GetComponentInChildren<Animator>(true) ?? modelInstance.AddComponent<Animator>();
                if (anim.runtimeAnimatorController == null)
                {
                    anim.runtimeAnimatorController = ExternalAssetIntegrator.FindStarterAssetsAnimatorController()
                        ?? ExternalAssetIntegrator.EnsureDefaultHumanoidAnimatorController();
                }
                if (anim.GetComponent<CharacterAnimationEventRelay>() == null)
                {
                    anim.gameObject.AddComponent<CharacterAnimationEventRelay>();
                }
                if (starterArmature != null)
                {
                    ApplyNpcSkinByRole(modelInstance, npcId, auraColor, litShader);
                }
                npc.AddComponent<CharacterAnimatorBridge>();
            }
            else
            {
                HumanoidStyle style = npcId switch
                {
                    "npc_shiyunfeng" => HumanoidStyle.ElderBambooHat,
                    "npc_shilinhu" => HumanoidStyle.HunterBronze,
                    "npc_shihao" => HumanoidStyle.YoungProdigy,
                    "npc_yefan" => HumanoidStyle.ScholarAzure,
                    "npc_chufeng" => HumanoidStyle.CultivatorHero,
                    _ => HumanoidStyle.HunterBronze
                };
                ProceduralModelFactory.BuildStylizedHumanoid(
                    npc.transform,
                    $"Procedural_{objName}",
                    style,
                    auraColor * 0.62f,
                    Color.Lerp(auraColor, new Color(0.88f, 0.72f, 0.30f), 0.5f),
                    litShader,
                    withAuraRing: realmLevel >= 5);
            }
            CreatePart(npc.transform, PrimitiveType.Sphere, "OverheadBeacon", new Vector3(0f, 2.35f, 0f), new Vector3(0.22f, 0.22f, 0.22f), auraColor, litShader, auraColor * 2.4f);

            var npcTag = npc.AddComponent<EntityActorTag>();
            npcTag.ConfigureActor(ActorRole.Npc, realmLevel, npcId, displayName);
            npcTag.ConfigureEcology(disposition, BeastIntelligenceTier.HighIntelligence);
            if (VillageNpcWanderController.IsStoneVillageNpc(npcId))
            {
                npc.AddComponent<VillageNpcWanderController>();
            }
            var hurtbox = npc.AddComponent<HurtboxTarget>();
            SetSerializedField(hurtbox, "actorTag", npcTag);
            npc.AddComponent<HitboxDriver>();
            var overhead = npc.AddComponent<EnemyOverheadTag>();
            SetSerializedField(overhead, "actorTag", npcTag);
            SetSerializedField(overhead, "offset", new Vector3(0f, 2.9f, 0f));

            var interactable = npc.AddComponent<KarmaNpcInteractable>();
            interactable.ConfigureNpc(npcId, displayName, prompt);
            string karmaAssetName = npcId switch
            {
                "npc_shihao" => "KarmaEvent_ShiHao.asset",
                "npc_yefan" => "KarmaEvent_YeFan.asset",
                "npc_chufeng" => "KarmaEvent_ChuFeng.asset",
                _ => null
            };
            if (!string.IsNullOrEmpty(karmaAssetName))
            {
                SetSerializedField(interactable, "karmaEvent", AssetDatabase.LoadAssetAtPath<KarmaEventSO>($"{DataAssetsDir}/KarmaEvents/{karmaAssetName}"));
            }
        }

        private static void ApplyNpcSkinByRole(GameObject modelInstance, string npcId, Color auraColor, Shader litShader)
        {
            XianxiaCharacterOutfitBuilder.ApplyOutfit(
                modelInstance,
                XianxiaCharacterOutfitBuilder.GetNpcProfile(npcId, auraColor),
                litShader);
        }

        private static void BuildEnemyPuppet(Transform parent, string enemyName, Vector3 pos, Shader litShader, int realmLevel = 1, DispositionAlignment disposition = DispositionAlignment.Malicious, BeastIntelligenceTier intelligenceTier = BeastIntelligenceTier.Feral, string displayName = "")
        {
            var enemy = new GameObject(enemyName);
            enemy.transform.SetParent(parent, false);
            enemy.transform.position = pos;

            var col = enemy.AddComponent<CapsuleCollider>();
            col.height = 2.0f;
            col.radius = 0.55f;

            var monsterPrefabs = ExternalAssetIntegrator.FindAllMonsterPrefabs();
            if (monsterPrefabs.Count > 0)
            {
                var chosen = monsterPrefabs[0];
                var modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(chosen);
                modelInstance.name = $"ExternalMonster_{chosen.name}";
                modelInstance.transform.SetParent(enemy.transform, false);
                modelInstance.transform.localPosition = new Vector3(0f, -1.0f, 0f);
                foreach (var extraCol in modelInstance.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(extraCol);
                }
                if (modelInstance.GetComponentInChildren<Animator>(true) != null)
                {
                    enemy.AddComponent<CharacterAnimatorBridge>();
                }
            }
            else
            {
                ProceduralModelFactory.BuildStylizedBeast(enemy.transform, enemyName, realmLevel, litShader);
            }

            var enemyTag = enemy.AddComponent<EntityActorTag>();
            enemyTag.ConfigureActor(ActorRole.Beast, realmLevel, string.Empty, displayName);
            enemyTag.ConfigureEcology(disposition, intelligenceTier);
            var enemyHurtbox = enemy.AddComponent<HurtboxTarget>();
            SetSerializedField(enemyHurtbox, "actorTag", enemyTag);
            enemy.AddComponent<HitboxDriver>();
            var overhead = enemy.AddComponent<EnemyOverheadTag>();
            SetSerializedField(overhead, "actorTag", enemyTag);
        }

        private static GameObject CreatePart(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Color color, Shader shader, Color? emission = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            ApplyMat(go.GetComponent<Renderer>(), color, shader, emission);
            return go;
        }

        private static void CreateLitBox(Transform parent, string name, Vector3 pos, Vector3 scale, Color color, Shader shader, Color? emission = null)
        {
            CreateLitBoxReturn(parent, name, pos, scale, color, shader, emission);
        }

        private static GameObject CreateLitBoxReturn(Transform parent, string name, Vector3 pos, Vector3 scale, Color color, Shader shader, Color? emission = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            ApplyMat(go.GetComponent<Renderer>(), color, shader, emission);
            return go;
        }

        private static void ApplyTransparentMat(Renderer r, Color color, Shader shader, Color? emission = null)
        {
            if (r == null || shader == null) return;
            var mat = new Material(shader);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            mat.color = color;
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            r.sharedMaterial = mat;
        }

        private static void ApplyMat(Renderer r, Color color, Shader shader, Color? emission = null)
        {
            if (r == null || shader == null) return;
            var mat = new Material(shader);
            mat.color = color;
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            r.sharedMaterial = mat;
        }

        private static void SetSerializedField(Object target, string fieldName, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop == null) return;
            if (value is bool b) prop.boolValue = b;
            else if (value is Vector3 v3) prop.vector3Value = v3;
            else if (value is Object obj) prop.objectReferenceValue = obj;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSerializedObjectArray(Object target, string fieldName, Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop == null || !prop.isArray) return;

            var valid = new System.Collections.Generic.List<Object>();
            if (values != null)
            {
                foreach (var v in values)
                {
                    if (v != null) valid.Add(v);
                }
            }

            prop.arraySize = valid.Count;
            for (int i = 0; i < valid.Count; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = valid[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static CultivationPathSO CreateOrUpdatePathAsset(CultivationPathType pathType, string fileName)
        {
            string assetPath = $"{DataAssetsDir}/{fileName}";
            string dir = Path.GetDirectoryName(assetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            var existing = AssetDatabase.LoadAssetAtPath<CultivationPathSO>(assetPath);
            if (existing != null) AssetDatabase.DeleteAsset(assetPath);

            var so = CultivationPathCatalog.CreateRuntimePath(pathType);
            AssetDatabase.CreateAsset(so, assetPath);
            return so;
        }

        private static void OnPlayModeStateChangedForBuild(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.playModeStateChanged -= OnPlayModeStateChangedForBuild;
                BuildFullWorldScene();
            }
        }
    }
}
