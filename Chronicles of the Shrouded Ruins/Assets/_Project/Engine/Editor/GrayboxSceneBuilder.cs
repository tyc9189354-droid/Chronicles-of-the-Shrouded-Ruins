using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ShroudedRuins.Engine.Editor
{
    public static class GrayboxSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Graybox_Test.unity";
        private const string InputActionsPath = "Assets/SourceFiles/InputSystem/InputSystem_Actions.inputactions";

        [MenuItem("ShroudedRuins/Build P1 Graybox Test Scene")]
        public static void BuildGrayboxScene()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[GrayboxSceneBuilder] 偵測到目前處於 Play Mode，正在自動停止並於回到 Edit Mode 後建立場景...");
                EditorApplication.playModeStateChanged += OnPlayModeStateChangedForBuild;
                EditorApplication.isPlaying = false;
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // 1. Runtime Context + Combat Loop + Progression/Tribulation
            var contextGo = new GameObject("GameRuntimeContext");
            contextGo.AddComponent<GameRuntimeContext>();
            var combatLoop = contextGo.AddComponent<CombatLoopController>();
            var tribulationCtrl = contextGo.AddComponent<TribulationController>();
            SetSerializedField(tribulationCtrl, "combatLoop", combatLoop);
            contextGo.AddComponent<ProgressionLoopController>();

            // 2. Ground & Graybox Obstacles
            var envRoot = new GameObject("Graybox_Environment");
            CreateBox(envRoot.transform, "Ground", new Vector3(0f, -0.5f, 0f), new Vector3(80f, 1f, 80f), new Color(0.18f, 0.20f, 0.22f));

            // Anti-clipping test walls & pillars
            CreateBox(envRoot.transform, "Wall_North", new Vector3(0f, 3f, 15f), new Vector3(16f, 6f, 1f), new Color(0.32f, 0.30f, 0.28f));
            CreateBox(envRoot.transform, "Pillar_Left", new Vector3(-6f, 2.5f, 6f), new Vector3(2f, 5f, 2f), new Color(0.45f, 0.36f, 0.24f));
            CreateBox(envRoot.transform, "Pillar_Right", new Vector3(6f, 2.5f, 6f), new Vector3(2f, 5f, 2f), new Color(0.45f, 0.36f, 0.24f));

            // Elevated platforms for Jump & Aerial Flight testing
            CreateBox(envRoot.transform, "Platform_Low", new Vector3(10f, 1.5f, 0f), new Vector3(5f, 0.5f, 5f), new Color(0.25f, 0.42f, 0.38f));
            CreateBox(envRoot.transform, "Platform_Mid", new Vector3(16f, 4.0f, 4f), new Vector3(6f, 0.5f, 6f), new Color(0.25f, 0.42f, 0.38f));
            CreateBox(envRoot.transform, "Platform_High_Flight", new Vector3(0f, 12.0f, -12f), new Vector3(10f, 0.5f, 10f), new Color(0.55f, 0.44f, 0.20f));

            // 3. Player Character
            var player = new GameObject("Player_Graybox");
            player.transform.position = new Vector3(0f, 1.05f, 0f);

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);

            var playerVisual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            playerVisual.name = "VisualBody";
            playerVisual.transform.SetParent(player.transform, false);
            playerVisual.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            playerVisual.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
            Object.DestroyImmediate(playerVisual.GetComponent<Collider>());

            var visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visor.name = "FacingIndicator";
            visor.transform.SetParent(player.transform, false);
            visor.transform.localPosition = new Vector3(0f, 1.4f, 0.32f);
            visor.transform.localScale = new Vector3(0.35f, 0.15f, 0.25f);
            Object.DestroyImmediate(visor.GetComponent<Collider>());

            var playerTag = player.AddComponent<EntityActorTag>();
            SetSerializedField(playerTag, "isPlayer", true);

            var playerHurtbox = player.AddComponent<HurtboxTarget>();
            SetSerializedField(playerHurtbox, "actorTag", playerTag);
            player.AddComponent<HitboxDriver>();

            var motor = player.AddComponent<CharacterMotor>();
            var inputAdapter = player.AddComponent<InputIntentAdapter>();

            // 4. Main Camera -> ThirdPersonCameraRig
            Camera mainCam = Camera.main;
            GameObject camGo = mainCam != null ? mainCam.gameObject : new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var rig = camGo.AddComponent<ThirdPersonCameraRig>();
            rig.SetFollowTarget(player.transform);
            motor.SetCameraRig(rig);

            var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            SetSerializedField(inputAdapter, "inputActions", inputAsset);
            SetSerializedField(inputAdapter, "motor", motor);
            SetSerializedField(inputAdapter, "cameraRig", rig);
            SetSerializedField(inputAdapter, "combatLoop", combatLoop);
            SetSerializedField(inputAdapter, "actorTag", playerTag);

            // 5. Combat & Lock-On Test Enemy
            var dummy = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            dummy.name = "Enemy_Graybox";
            dummy.transform.position = new Vector3(0f, 1.0f, 10f);
            var dummyTag = dummy.AddComponent<EntityActorTag>();
            SetSerializedField(dummyTag, "isPlayer", false);
            var dummyHurtbox = dummy.AddComponent<HurtboxTarget>();
            SetSerializedField(dummyHurtbox, "actorTag", dummyTag);
            dummy.AddComponent<HitboxDriver>();

            // 6. Save Scene & Register in BuildSettings
            string dir = Path.GetDirectoryName(ScenePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[GrayboxSceneBuilder] Built and saved {ScenePath}");
        }

        private static void OnPlayModeStateChangedForBuild(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.playModeStateChanged -= OnPlayModeStateChangedForBuild;
                BuildGrayboxScene();
            }
        }

        private static void CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;

            var renderer = go.GetComponent<Renderer>();
            if (renderer != null && renderer.sharedMaterial != null)
            {
                var mat = new Material(renderer.sharedMaterial);
                mat.color = color;
                renderer.sharedMaterial = mat;
            }
        }

        private static void SetSerializedField(Object target, string fieldName, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop == null) return;

            if (value is bool b) prop.boolValue = b;
            else if (value is Object obj) prop.objectReferenceValue = obj;

            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
