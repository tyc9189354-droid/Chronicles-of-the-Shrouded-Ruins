using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ShroudedRuins.View.Editor
{
    /// <summary>
    /// Automatically configures imported Mixamo Humanoid FBX & Quaternius Monster FBX rigs.
    /// </summary>
    public sealed class ExternalModelAutoConfigurator : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (assetImporter is not ModelImporter importer) return;

            string normalized = assetPath.Replace('\\', '/');
            if (normalized.StartsWith("Assets/_Project/Art/Characters/", StringComparison.OrdinalIgnoreCase))
            {
                if (importer.animationType != ModelImporterAnimationType.Human)
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                }
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            }
            else if (normalized.StartsWith("Assets/_Project/Art/Monsters/", StringComparison.OrdinalIgnoreCase))
            {
                if (importer.animationType == ModelImporterAnimationType.None)
                {
                    importer.animationType = ModelImporterAnimationType.Generic;
                }
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            }
        }
    }

    /// <summary>
    /// Scans, upgrades URP materials, builds AnimatorControllers, and binds
    /// Adobe Mixamo, Quaternius, Unity Asset Store free packs, and Free Game VFX Collection (URP).
    /// </summary>
    public sealed class ExternalAssetIntegratorWindow : EditorWindow
    {
        private Vector2 _scroll;
        private int _characterCount;
        private int _monsterCount;
        private int _vfxCount;
        private int _upgradedMaterialCount;
        private string _lastStatus = "尚未掃描。請先匯入資源或點擊下方「一鍵掃描並套用」。";

        [MenuItem("ShroudedRuins/External Asset Integrator (Mixamo / Quaternius / Asset Store)")]
        public static void ShowWindow()
        {
            var win = GetWindow<ExternalAssetIntegratorWindow>("外部美術資源整合器");
            win.minSize = new Vector2(540f, 520f);
            win.RefreshCounts();
        }

        private void OnEnable()
        {
            ExternalAssetIntegrator.EnsureArtDirectories();
            RefreshCounts();
        }

        private void RefreshCounts()
        {
            _characterCount = ExternalAssetIntegrator.FindAllCharacterPrefabs().Count;
            _monsterCount = ExternalAssetIntegrator.FindAllMonsterPrefabs().Count;
            _vfxCount = ExternalAssetIntegrator.FindAllVfxPrefabs().Count;
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("遮天墟紀｜外部 3D 模型與 URP 特效自動整合工具", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "本工具會自動偵測匯入至專案的 Adobe Mixamo、Quaternius、Unity Asset Store 免費包與 Free Game VFX Collection (URP)，" +
                "自動轉換粉紅材質為 URP、建立 Humanoid 動畫控制器，並直接綁定至遊戲的 WildBeastSpawner、Vfx3DPoolManager 與場景角色。",
                MessageType.Info);

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("目前專案已偵測到的外部資源數量", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"• 人型角色 / NPC 模型（Mixamo / Asset Store）: {_characterCount} 個");
            EditorGUILayout.LabelField($"• 凶獸 / 怪物模型（Quaternius / Asset Store）: {_monsterCount} 個");
            EditorGUILayout.LabelField($"• URP 粒子特效 Prefab（Free Game VFX / Cartoon FX）: {_vfxCount} 個");

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("步驟 1：取得免費外部資源（需於瀏覽器／Unity 帳號登入下載）", EditorStyles.boldLabel);

            DrawLinkRow("Adobe Mixamo（主角／NPC 骨架與動作 → 放入 Assets/_Project/Art/Characters/Player.fbx）",
                "開啟 Mixamo", "https://www.mixamo.com/");
            DrawLinkRow("Quaternius Ultimate Monsters（CC0 50 隻凶獸 → 放入 Assets/_Project/Art/Monsters/）",
                "開啟 Quaternius", "https://quaternius.com/packs/ultimatemonsters.html");
            DrawLinkRow("Free Game VFX Collection (URP)（Asset Store 免費 URP 特效包）",
                "搜尋 Asset Store", "https://assetstore.unity.com/?q=Free%20Game%20VFX%20Collection%20URP&orderBy=1");
            DrawLinkRow("Cartoon FX Remaster Free / RPG Monster Duo / Mini Legion / Modular Hero",
                "開啟 Asset Store", "https://assetstore.unity.com/?q=RPG%20Monster%20Duo%20Mini%20Legion&orderBy=1");

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("步驟 2：一鍵整合進遊戲", EditorStyles.boldLabel);

            if (GUILayout.Button("1. 一鍵轉換 URP 材質、生成動畫控制器並綁定至目前場景", GUILayout.Height(36)))
            {
                _upgradedMaterialCount = ExternalAssetIntegrator.UpgradeImportedMaterialsToUrp();
                ExternalAssetIntegrator.EnsureDefaultHumanoidAnimatorController();
                int boundCount = ExternalAssetIntegrator.ApplyAllToActiveScene();
                RefreshCounts();
                _lastStatus = $"完成！已升級 {_upgradedMaterialCount} 個材質為 URP，並綁定 {boundCount} 項資源至目前場景。";
            }

            if (GUILayout.Button("2. 重新建構完整 P4 大世界場景（套用所有已匯入模型與特效）", GUILayout.Height(32)))
            {
                ExternalAssetIntegrator.UpgradeImportedMaterialsToUrp();
                ExternalAssetIntegrator.EnsureDefaultHumanoidAnimatorController();
                P4WorldSceneBuilder.BuildFullWorldScene();
                RefreshCounts();
                _lastStatus = "已重新建構完整 P4 世界場景，並自動掛載所有偵測到的 Mixamo / Quaternius / VFX 資源！";
            }

            if (GUILayout.Button("重新整理偵測狀態"))
            {
                RefreshCounts();
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.HelpBox(_lastStatus, MessageType.None);
            EditorGUILayout.EndScrollView();
        }

        private static void DrawLinkRow(string label, string buttonText, string url)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(label, EditorStyles.wordWrappedLabel);
            if (GUILayout.Button(buttonText, GUILayout.Width(120)))
            {
                Application.OpenURL(url);
            }
            EditorGUILayout.EndHorizontal();
        }
    }

    /// <summary>
    /// Shared discovery, URP material upgrade, AnimatorController builder, and scene binder.
    /// </summary>
    public static class ExternalAssetIntegrator
    {
        public const string CharactersDir = "Assets/_Project/Art/Characters";
        public const string MonstersDir = "Assets/_Project/Art/Monsters";
        public const string VfxDir = "Assets/_Project/Art/VFX";
        public const string DefaultControllerPath = "Assets/_Project/Art/Characters/DefaultHumanoidController.controller";

        private static readonly string[] ExternalRootKeywords =
        {
            "Assets/_Project/Art",
            "TerrainSampleAssets",
            "Ancraite",
            "FreeDragons",
            "FreeGameVFX",
            "Free Game VFX",
            "Cartoon FX",
            "JMO Assets",
            "RPG Monster",
            "Mini Legion",
            "Quaternius",
            "Mixamo",
            "Blink",
            "Vefects",
            "Captivest"
        };

        public static void EnsureArtDirectories()
        {
            EnsureDir(CharactersDir);
            EnsureDir(MonstersDir);
            EnsureDir(VfxDir);
        }

        private static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }

        public static int UpgradeImportedMaterialsToUrp()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpParticles = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (urpLit == null) return 0;

            int upgraded = 0;
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets" });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!MatchesExternalRoot(path)) continue;

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == null) continue;

                string shaderName = mat.shader.name;
                if (shaderName.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal)) continue;

                if (shaderName.Contains("Particle", StringComparison.OrdinalIgnoreCase) && urpParticles != null)
                {
                    Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                    Color col = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                    mat.shader = urpParticles;
                    if (mainTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                    EditorUtility.SetDirty(mat);
                    upgraded++;
                }
                else if (shaderName == "Standard" ||
                         shaderName == "Standard (Specular setup)" ||
                         shaderName.Contains("Legacy") ||
                         shaderName.StartsWith("HDRP/", StringComparison.OrdinalIgnoreCase) ||
                         shaderName.Contains("SpeedTree", StringComparison.OrdinalIgnoreCase) ||
                         (path.Contains("TerrainSampleAssets", StringComparison.OrdinalIgnoreCase) && !shaderName.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal)))
                {
                    Texture mainTex = mat.HasProperty("_BaseColorMap") ? mat.GetTexture("_BaseColorMap")
                                    : (mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap")
                                    : (mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null));
                    Texture bumpMap = mat.HasProperty("_NormalMap") ? mat.GetTexture("_NormalMap")
                                    : (mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null);
                    Color col = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor")
                              : (mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white);
                    bool isFoliage = path.Contains("Leaf", StringComparison.OrdinalIgnoreCase) ||
                                     path.Contains("Foliage", StringComparison.OrdinalIgnoreCase) ||
                                     path.Contains("Fern", StringComparison.OrdinalIgnoreCase) ||
                                     path.Contains("Grass", StringComparison.OrdinalIgnoreCase) ||
                                     path.Contains("Bush", StringComparison.OrdinalIgnoreCase) ||
                                     path.Contains("Heather", StringComparison.OrdinalIgnoreCase) ||
                                     path.Contains("Needle", StringComparison.OrdinalIgnoreCase);

                    mat.shader = urpLit;
                    if (mainTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
                    if (bumpMap != null && mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", bumpMap);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                    if (isFoliage)
                    {
                        if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
                        if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.35f);
                        mat.EnableKeyword("_ALPHATEST_ON");
                        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // Double-sided leaves
                    }
                    EditorUtility.SetDirty(mat);
                    upgraded++;
                }
            }

            if (upgraded > 0) AssetDatabase.SaveAssets();
            return upgraded;
        }

        public static RuntimeAnimatorController EnsureDefaultHumanoidAnimatorController()
        {
            EnsureArtDirectories();
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(DefaultControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(DefaultControllerPath);
            }

            EnsureParam(controller, "Speed", AnimatorControllerParameterType.Float);
            EnsureParam(controller, "IsGrounded", AnimatorControllerParameterType.Bool);
            EnsureParam(controller, "IsFlying", AnimatorControllerParameterType.Bool);
            EnsureParam(controller, "CombatState", AnimatorControllerParameterType.Int);

            var sm = controller.layers[0].stateMachine;
            if (sm.states.Length == 0)
            {
                var idle = sm.AddState("Idle");
                var move = sm.AddState("Move");
                var attack = sm.AddState("Attack");
                sm.defaultState = idle;

                var toMove = idle.AddTransition(move);
                toMove.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
                toMove.hasExitTime = false;

                var toIdle = move.AddTransition(idle);
                toIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
                toIdle.hasExitTime = false;

                var toAttack = sm.AddAnyStateTransition(attack);
                toAttack.AddCondition(AnimatorConditionMode.Equals, 3, "CombatState");
                toAttack.hasExitTime = false;

                var backIdle = attack.AddTransition(idle);
                backIdle.AddCondition(AnimatorConditionMode.Equals, 0, "CombatState");
                backIdle.hasExitTime = true;
            }

            // Auto-assign any imported AnimationClips in Characters folder if states lack clips
            var clips = FindAnimationClipsInFolder(CharactersDir);
            if (clips.Count > 0)
            {
                foreach (var childState in sm.states)
                {
                    if (childState.state.motion != null) continue;
                    string stateName = childState.state.name;
                    AnimationClip match = FindClipByKeywords(clips,
                        stateName == "Idle" ? new[] { "idle", "stand", "breath" } :
                        stateName == "Move" ? new[] { "run", "walk", "sprint", "jog" } :
                        new[] { "attack", "slash", "punch", "cast", "combo" });
                    if (match != null) childState.state.motion = match;
                }
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        public static GameObject FindPlayerCharacterPrefab()
        {
            var direct = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharactersDir}/Player.fbx");
            if (direct != null) return direct;
            var all = FindAllCharacterPrefabs();
            return all.Count > 0 ? all[0] : null;
        }

        public static GameObject FindNpcCharacterPrefab(string npcKey)
        {
            var direct = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharactersDir}/{npcKey}.fbx");
            if (direct != null) return direct;

            foreach (var prefab in FindAllCharacterPrefabs())
            {
                if (prefab.name.Contains(npcKey, StringComparison.OrdinalIgnoreCase))
                    return prefab;
            }
            return null;
        }

        public static List<GameObject> FindAllCharacterPrefabs()
        {
            var results = new List<GameObject>();
            AddPrefabsMatching(results, new[] { CharactersDir }, null);
            AddPrefabsMatching(results, new[] { "Assets" }, p =>
                (p.Contains("Mini Legion", StringComparison.OrdinalIgnoreCase) && !p.Contains("Golem", StringComparison.OrdinalIgnoreCase)) ||
                p.Contains("Modular", StringComparison.OrdinalIgnoreCase) ||
                p.Contains("Mixamo", StringComparison.OrdinalIgnoreCase));
            return results;
        }

        public static List<GameObject> FindAllMonsterPrefabs()
        {
            var results = new List<GameObject>();
            AddPrefabsMatching(results, new[] { MonstersDir }, null);
            AddPrefabsMatching(results, new[] { "Assets" }, p =>
                p.Contains("Quaternius", StringComparison.OrdinalIgnoreCase) ||
                p.Contains("RPG Monster", StringComparison.OrdinalIgnoreCase) ||
                p.Contains("Rock Golem", StringComparison.OrdinalIgnoreCase) ||
                p.Contains("FreeDragons", StringComparison.OrdinalIgnoreCase) ||
                p.Contains("Ultimate Monsters", StringComparison.OrdinalIgnoreCase));
            return results;
        }

        public static List<GameObject> FindAllVfxPrefabs()
        {
            var results = new List<GameObject>();
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.StartsWith("Assets/_Project/GeneratedWorld", StringComparison.OrdinalIgnoreCase)) continue;
                if (!path.StartsWith(VfxDir, StringComparison.OrdinalIgnoreCase) &&
                    !path.Contains("VFX", StringComparison.OrdinalIgnoreCase) &&
                    !path.Contains("Cartoon FX", StringComparison.OrdinalIgnoreCase) &&
                    !path.Contains("CFXR", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go != null && go.GetComponentInChildren<ParticleSystem>(true) != null && !results.Contains(go))
                {
                    results.Add(go);
                }
            }
            return results;
        }

        public static void FindBestVfxPrefabs(out GameObject directHit, out GameObject periodicField, out GameObject formation, out GameObject tribulation)
        {
            var all = FindAllVfxPrefabs();
            directHit = FindFirstByKeywords(all, new[] { "hit", "impact", "slash", "spark", "blood" }) ?? (all.Count > 0 ? all[0] : null);
            periodicField = FindFirstByKeywords(all, new[] { "aura", "field", "fire", "burn", "dot", "smoke" }) ?? directHit;
            formation = FindFirstByKeywords(all, new[] { "magic", "circle", "nova", "explosion", "ring", "portal" }) ?? directHit;
            tribulation = FindFirstByKeywords(all, new[] { "lightning", "thunder", "electric", "bolt", "storm" }) ?? formation;
        }

        public static int ApplyAllToActiveScene()
        {
            int bound = 0;

            var vfxPool = UnityEngine.Object.FindFirstObjectByType<Vfx3DPoolManager>();
            if (vfxPool != null)
            {
                FindBestVfxPrefabs(out var hit, out var field, out var form, out var lightning);
                var so = new SerializedObject(vfxPool);
                if (hit != null) { so.FindProperty("directHitVfxPrefab").objectReferenceValue = hit; bound++; }
                if (field != null) { so.FindProperty("periodicFieldVfxPrefab").objectReferenceValue = field; bound++; }
                if (form != null) { so.FindProperty("formationVfxPrefab").objectReferenceValue = form; bound++; }
                if (lightning != null) { so.FindProperty("tribulationLightningVfxPrefab").objectReferenceValue = lightning; bound++; }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var spawner = UnityEngine.Object.FindFirstObjectByType<WildBeastSpawner>();
            if (spawner != null)
            {
                var monsters = FindAllMonsterPrefabs();
                if (monsters.Count > 0)
                {
                    var so = new SerializedObject(spawner);
                    var arr = so.FindProperty("monsterVisualPrefabs");
                    arr.arraySize = monsters.Count;
                    for (int i = 0; i < monsters.Count; i++)
                    {
                        arr.GetArrayElementAtIndex(i).objectReferenceValue = monsters[i];
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    bound += monsters.Count;
                }
            }

            var scene = EditorSceneManager.GetActiveScene();
            if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);
            return bound;
        }

        private static bool MatchesExternalRoot(string path)
        {
            for (int i = 0; i < ExternalRootKeywords.Length; i++)
            {
                if (path.Contains(ExternalRootKeywords[i], StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static void EnsureParam(AnimatorController controller, string name, AnimatorControllerParameterType type)
        {
            foreach (var p in controller.parameters)
            {
                if (p.name == name) return;
            }
            controller.AddParameter(name, type);
        }

        private static List<AnimationClip> FindAnimationClipsInFolder(string folder)
        {
            var list = new List<AnimationClip>();
            if (!Directory.Exists(folder)) return list;
            string[] guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                    {
                        list.Add(clip);
                    }
                }
            }
            return list;
        }

        private static AnimationClip FindClipByKeywords(List<AnimationClip> clips, string[] keywords)
        {
            foreach (var clip in clips)
            {
                foreach (var kw in keywords)
                {
                    if (clip.name.Contains(kw, StringComparison.OrdinalIgnoreCase)) return clip;
                }
            }
            return null;
        }

        private static GameObject FindFirstByKeywords(List<GameObject> prefabs, string[] keywords)
        {
            foreach (var kw in keywords)
            {
                foreach (var p in prefabs)
                {
                    if (p.name.Contains(kw, StringComparison.OrdinalIgnoreCase)) return p;
                }
            }
            return null;
        }

        private static void AddPrefabsMatching(List<GameObject> output, string[] searchFolders, Func<string, bool> pathFilter)
        {
            foreach (string folder in searchFolders)
            {
                if (!Directory.Exists(folder)) continue;
                string[] guids = AssetDatabase.FindAssets("t:GameObject", new[] { folder });
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (path.StartsWith("Assets/_Project/GeneratedWorld", StringComparison.OrdinalIgnoreCase)) continue;
                    if (pathFilter != null && !pathFilter(path)) continue;
                    if (path.Contains("Demo", StringComparison.OrdinalIgnoreCase) ||
                        path.Contains("Preview", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (go != null && !output.Contains(go))
                    {
                        output.Add(go);
                    }
                }
            }
        }
    }
}
