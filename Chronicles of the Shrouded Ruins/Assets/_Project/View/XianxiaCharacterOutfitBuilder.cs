using System;
using UnityEngine;

namespace ShroudedRuins.View
{
    public enum XianxiaHeadgearType
    {
        None,
        DaoistCrownAndHair,
        YoungProdigyTopknot,
        BambooHat
    }

    public enum XianxiaBackPropType
    {
        None,
        SpiritSwordAndHalo,
        HunterSpear,
        AuraHaloOnly
    }

    public struct XianxiaOutfitProfile
    {
        public Color RobePrimary;
        public Color RobeSecondary;
        public Color TrimGold;
        public Color SleeveColor;
        public Color UndershirtOrLegColor;
        public Color HairColor;
        public Color JadeAccentColor;
        public Color? EmissionGlow;
        public XianxiaHeadgearType Headgear;
        public XianxiaBackPropType BackProp;
        public bool HasWideSleeves;
        public bool HasShoulderPauldrons;
    }

    /// <summary>
    /// Attaches layered ancient Chinese Xianxia robes, wide sleeves, jade belts,
    /// hair crowns/bamboo hats, and back weapons onto Humanoid character rigs.
    /// </summary>
    public static class XianxiaCharacterOutfitBuilder
    {
        private const string OutfitMarkerName = "XianxiaOutfit_Root";

        public static XianxiaOutfitProfile GetPlayerProfile()
        {
            return new XianxiaOutfitProfile
            {
                RobePrimary = new Color(0.10f, 0.11f, 0.15f),          // 玄墨黑外袍
                RobeSecondary = new Color(0.18f, 0.19f, 0.24f),        // 暗鐵灰內襯
                TrimGold = new Color(0.84f, 0.66f, 0.25f),             // 古銅金滾邊與護肩
                SleeveColor = new Color(0.12f, 0.13f, 0.18f),          // 玄墨廣袖
                UndershirtOrLegColor = new Color(0.07f, 0.08f, 0.10f), // 深墨下裝
                HairColor = new Color(0.08f, 0.08f, 0.10f),            // 墨黑長髮
                JadeAccentColor = new Color(0.24f, 0.78f, 0.62f),      // 靈玉佩飾
                EmissionGlow = new Color(0.85f, 0.66f, 0.22f) * 0.42f,
                Headgear = XianxiaHeadgearType.DaoistCrownAndHair,
                BackProp = XianxiaBackPropType.None,
                HasWideSleeves = true,
                HasShoulderPauldrons = true
            };
        }

        public static XianxiaOutfitProfile GetNpcProfile(string npcId, Color auraColor)
        {
            return npcId switch
            {
                "npc_shiyunfeng" => new XianxiaOutfitProfile
                {
                    RobePrimary = new Color(0.58f, 0.56f, 0.50f),          // 灰白麻布長袍
                    RobeSecondary = new Color(0.76f, 0.74f, 0.68f),        // 蒼銀內衫
                    TrimGold = new Color(0.52f, 0.44f, 0.30f),             // 古木銅邊
                    SleeveColor = new Color(0.68f, 0.66f, 0.60f),          // 灰白廣袖
                    UndershirtOrLegColor = new Color(0.26f, 0.23f, 0.19f),
                    HairColor = new Color(0.78f, 0.78f, 0.80f),            // 蒼白長髮
                    JadeAccentColor = new Color(0.45f, 0.68f, 0.48f),
                    EmissionGlow = null,
                    Headgear = XianxiaHeadgearType.BambooHat,
                    BackProp = XianxiaBackPropType.None,
                    HasWideSleeves = true,
                    HasShoulderPauldrons = false
                },
                "npc_shilinhu" => new XianxiaOutfitProfile
                {
                    RobePrimary = new Color(0.48f, 0.20f, 0.13f),          // 赤銅獵裝
                    RobeSecondary = new Color(0.64f, 0.42f, 0.22f),        // 獸皮暖棕
                    TrimGold = new Color(0.76f, 0.54f, 0.24f),
                    SleeveColor = new Color(0.52f, 0.32f, 0.20f),
                    UndershirtOrLegColor = new Color(0.22f, 0.16f, 0.13f),
                    HairColor = new Color(0.10f, 0.09f, 0.08f),
                    JadeAccentColor = new Color(0.82f, 0.44f, 0.22f),
                    EmissionGlow = new Color(0.75f, 0.35f, 0.15f) * 0.28f,
                    Headgear = XianxiaHeadgearType.YoungProdigyTopknot,
                    BackProp = XianxiaBackPropType.HunterSpear,
                    HasWideSleeves = false,
                    HasShoulderPauldrons = true
                },
                "npc_shihao" => new XianxiaOutfitProfile
                {
                    RobePrimary = new Color(0.84f, 0.62f, 0.20f),          // 至尊赤金錦袍
                    RobeSecondary = new Color(0.95f, 0.86f, 0.64f),        // 素金內襯
                    TrimGold = new Color(0.96f, 0.80f, 0.32f),             // 亮金鑲邊
                    SleeveColor = new Color(0.78f, 0.54f, 0.18f),
                    UndershirtOrLegColor = new Color(0.24f, 0.18f, 0.14f),
                    HairColor = new Color(0.08f, 0.08f, 0.10f),
                    JadeAccentColor = new Color(0.98f, 0.82f, 0.30f),
                    EmissionGlow = new Color(0.95f, 0.78f, 0.25f) * 0.55f,
                    Headgear = XianxiaHeadgearType.YoungProdigyTopknot,
                    BackProp = XianxiaBackPropType.AuraHaloOnly,
                    HasWideSleeves = true,
                    HasShoulderPauldrons = true
                },
                "npc_yefan" => new XianxiaOutfitProfile
                {
                    RobePrimary = new Color(0.14f, 0.34f, 0.74f),          // 星辰湛藍長袍
                    RobeSecondary = new Color(0.88f, 0.90f, 0.96f),        // 素白領口
                    TrimGold = new Color(0.92f, 0.76f, 0.30f),             // 聖體金邊
                    SleeveColor = new Color(0.18f, 0.40f, 0.82f),          // 湛藍廣袖
                    UndershirtOrLegColor = new Color(0.09f, 0.14f, 0.28f),
                    HairColor = new Color(0.07f, 0.08f, 0.11f),
                    JadeAccentColor = new Color(0.32f, 0.72f, 0.98f),
                    EmissionGlow = new Color(0.30f, 0.65f, 1.0f) * 0.50f,
                    Headgear = XianxiaHeadgearType.DaoistCrownAndHair,
                    BackProp = XianxiaBackPropType.AuraHaloOnly,
                    HasWideSleeves = true,
                    HasShoulderPauldrons = true
                },
                "npc_chufeng" => new XianxiaOutfitProfile
                {
                    RobePrimary = new Color(0.14f, 0.48f, 0.38f),          // 幽翠青袍
                    RobeSecondary = new Color(0.82f, 0.92f, 0.86f),        // 月白內襯
                    TrimGold = new Color(0.78f, 0.72f, 0.38f),             // 符文青金
                    SleeveColor = new Color(0.18f, 0.56f, 0.44f),          // 青翠廣袖
                    UndershirtOrLegColor = new Color(0.08f, 0.16f, 0.15f),
                    HairColor = new Color(0.08f, 0.09f, 0.10f),
                    JadeAccentColor = new Color(0.32f, 0.92f, 0.68f),
                    EmissionGlow = new Color(0.28f, 0.88f, 0.65f) * 0.50f,
                    Headgear = XianxiaHeadgearType.DaoistCrownAndHair,
                    BackProp = XianxiaBackPropType.AuraHaloOnly,
                    HasWideSleeves = true,
                    HasShoulderPauldrons = false
                },
                "npc_ermeng" => new XianxiaOutfitProfile
                {
                    RobePrimary = new Color(0.44f, 0.35f, 0.24f),          // 荒原土褐戰衣
                    RobeSecondary = new Color(0.62f, 0.50f, 0.34f),
                    TrimGold = new Color(0.64f, 0.50f, 0.28f),
                    SleeveColor = new Color(0.48f, 0.38f, 0.26f),
                    UndershirtOrLegColor = new Color(0.20f, 0.16f, 0.13f),
                    HairColor = new Color(0.12f, 0.10f, 0.08f),
                    JadeAccentColor = new Color(0.68f, 0.52f, 0.28f),
                    EmissionGlow = null,
                    Headgear = XianxiaHeadgearType.YoungProdigyTopknot,
                    BackProp = XianxiaBackPropType.None,
                    HasWideSleeves = false,
                    HasShoulderPauldrons = false
                },
                "npc_shifeijiao" => new XianxiaOutfitProfile
                {
                    RobePrimary = new Color(0.36f, 0.28f, 0.22f),          // 古銅鍛造武服
                    RobeSecondary = new Color(0.66f, 0.50f, 0.28f),
                    TrimGold = new Color(0.76f, 0.58f, 0.28f),
                    SleeveColor = new Color(0.40f, 0.30f, 0.22f),
                    UndershirtOrLegColor = new Color(0.17f, 0.14f, 0.13f),
                    HairColor = new Color(0.10f, 0.09f, 0.08f),
                    JadeAccentColor = new Color(0.74f, 0.56f, 0.28f),
                    EmissionGlow = null,
                    Headgear = XianxiaHeadgearType.YoungProdigyTopknot,
                    BackProp = XianxiaBackPropType.None,
                    HasWideSleeves = false,
                    HasShoulderPauldrons = true
                },
                _ => new XianxiaOutfitProfile
                {
                    RobePrimary = auraColor * 0.68f,
                    RobeSecondary = Color.Lerp(auraColor, Color.white, 0.45f),
                    TrimGold = new Color(0.84f, 0.68f, 0.30f),
                    SleeveColor = auraColor * 0.78f,
                    UndershirtOrLegColor = new Color(0.16f, 0.16f, 0.19f),
                    HairColor = new Color(0.08f, 0.08f, 0.10f),
                    JadeAccentColor = auraColor,
                    EmissionGlow = auraColor * 0.30f,
                    Headgear = XianxiaHeadgearType.DaoistCrownAndHair,
                    BackProp = XianxiaBackPropType.None,
                    HasWideSleeves = true,
                    HasShoulderPauldrons = false
                }
            };
        }

        public static void ApplyOutfit(GameObject modelInstance, XianxiaOutfitProfile profile, Shader litShader = null)
        {
            if (modelInstance == null) return;
            if (litShader == null)
            {
                litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            }

            ClearExistingOutfit(modelInstance);
            RecolorBaseMesh(modelInstance, profile, litShader);

            Material clothMat = CreateUrpMaterial(litShader, profile.RobePrimary, 0.04f, 0.22f, profile.EmissionGlow * 0.35f);
            Material innerMat = CreateUrpMaterial(litShader, profile.RobeSecondary, 0.04f, 0.28f, null);
            Material goldMat = CreateUrpMaterial(litShader, profile.TrimGold, 0.82f, 0.68f, profile.EmissionGlow * 0.45f);
            Material sleeveMat = CreateUrpMaterial(litShader, profile.SleeveColor, 0.04f, 0.24f, null);
            Material hairMat = CreateUrpMaterial(litShader, profile.HairColor, 0.10f, 0.48f, null);
            Material jadeMat = CreateUrpMaterial(litShader, profile.JadeAccentColor, 0.15f, 0.82f, profile.JadeAccentColor * 0.65f);

            var anim = modelInstance.GetComponentInChildren<Animator>(true);
            Transform hipsBone = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
            Transform chestBone = anim != null && anim.isHuman ? (anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest)) : null;
            Transform headBone = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            Transform leftUpperArm = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.LeftUpperArm) : null;
            Transform rightUpperArm = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightUpperArm) : null;
            Transform leftLowerArm = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.LeftLowerArm) : null;
            Transform rightLowerArm = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightLowerArm) : null;
            Transform leftHand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.LeftHand) : null;
            Transform rightHand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;

            Transform root = modelInstance.transform;
            Transform hipsTarget = hipsBone != null ? hipsBone : root;
            Transform chestTarget = chestBone != null ? chestBone : root;
            Transform headTarget = headBone != null ? headBone : root;

            // 1. 古風交領長袍下擺（雙層裙擺 + 金邊腰帶 + 玉佩）
            BuildRobeSkirtAndBelt(root, hipsTarget, clothMat, innerMat, goldMat, jadeMat);

            // 2. 交領護胸與肩甲
            BuildTorsoCollarAndPauldrons(root, chestTarget, leftUpperArm, rightUpperArm, clothMat, innerMat, goldMat, profile.HasShoulderPauldrons);

            // 3. 廣袖（隨前臂動作自然擺動）
            if (profile.HasWideSleeves)
            {
                BuildWideSleeve(root, leftLowerArm, leftHand, sleeveMat, goldMat, "LeftWideSleeve");
                BuildWideSleeve(root, rightLowerArm, rightHand, sleeveMat, goldMat, "RightWideSleeve");
            }

            // 4. 頭冠、束髮長髮或竹編斗笠
            BuildHeadgear(root, headTarget, hairMat, goldMat, jadeMat, litShader, profile.Headgear);

            // 5. 背負法劍 / 獵矛 / 修為靈環
            BuildBackProps(root, chestTarget, goldMat, jadeMat, litShader, profile.BackProp, profile.EmissionGlow ?? profile.JadeAccentColor);
        }

        private static void ClearExistingOutfit(GameObject modelInstance)
        {
            foreach (var t in modelInstance.GetComponentsInChildren<Transform>(true))
            {
                if (t != null && (t.name.StartsWith(OutfitMarkerName, StringComparison.Ordinal) ||
                                  t.name.StartsWith("Accessory_", StringComparison.Ordinal)))
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(t.gameObject);
                    else UnityEngine.Object.DestroyImmediate(t.gameObject);
                }
            }
        }

        private static void RecolorBaseMesh(GameObject modelInstance, XianxiaOutfitProfile profile, Shader litShader)
        {
            foreach (var r in modelInstance.GetComponentsInChildren<Renderer>(true))
            {
                var oldMats = r.sharedMaterials;
                var newMats = new Material[oldMats.Length];
                for (int i = 0; i < oldMats.Length; i++)
                {
                    string matName = oldMats[i] != null ? oldMats[i].name : string.Empty;
                    Color slotColor = matName.Contains("Arm", StringComparison.OrdinalIgnoreCase) ? profile.SleeveColor
                                    : (matName.Contains("Leg", StringComparison.OrdinalIgnoreCase) ? profile.UndershirtOrLegColor : profile.RobePrimary);

                    newMats[i] = CreateUrpMaterial(litShader, slotColor, 0.08f, 0.34f, profile.EmissionGlow * 0.25f);
                }
                r.sharedMaterials = newMats;
            }
        }

        private static void BuildRobeSkirtAndBelt(
            Transform modelRoot, Transform hipsTarget,
            Material clothMat, Material innerMat, Material goldMat, Material jadeMat)
        {
            // 內襯長衫下擺（從腰部垂至小腿）
            var innerSkirt = CreateMeshPart(modelRoot, $"{OutfitMarkerName}_InnerSkirt",
                ProceduralMeshLibrary.CreateTaperedFrustumMesh(12, 0.34f, 0.19f, 0.72f),
                new Vector3(0f, 0.56f, 0f), Quaternion.identity, Vector3.one, innerMat);
            innerSkirt.transform.SetParent(hipsTarget, true);

            // 外層古風寬擺長袍（微開衩雙側片，避免奔跑穿模感）
            var outerRobeBack = CreateMeshPart(modelRoot, $"{OutfitMarkerName}_OuterRobeBack",
                ProceduralMeshLibrary.CreateTaperedFrustumMesh(10, 0.37f, 0.21f, 0.66f),
                new Vector3(0f, 0.59f, -0.02f), Quaternion.identity, new Vector3(1.04f, 1f, 0.88f), clothMat);
            outerRobeBack.transform.SetParent(hipsTarget, true);

            // 前襟垂帶（古風中縫飄帶）
            var frontSash = CreatePrimitivePart(modelRoot, PrimitiveType.Cube, $"{OutfitMarkerName}_FrontSash",
                new Vector3(0f, 0.58f, 0.20f), Quaternion.Euler(4f, 0f, 0f), new Vector3(0.11f, 0.62f, 0.025f), goldMat);
            frontSash.transform.SetParent(hipsTarget, true);

            // 腰封與古銅金帶扣
            var belt = CreateMeshPart(modelRoot, $"{OutfitMarkerName}_WaistBelt",
                ProceduralMeshLibrary.CreateTaperedFrustumMesh(14, 0.21f, 0.20f, 0.11f),
                new Vector3(0f, 0.94f, 0f), Quaternion.identity, new Vector3(1.05f, 1f, 0.92f), goldMat);
            belt.transform.SetParent(hipsTarget, true);

            // 靈玉腰佩
            var pendant = CreatePrimitivePart(modelRoot, PrimitiveType.Sphere, $"{OutfitMarkerName}_JadePendant",
                new Vector3(0.18f, 0.83f, 0.11f), Quaternion.identity, new Vector3(0.06f, 0.09f, 0.025f), jadeMat);
            pendant.transform.SetParent(hipsTarget, true);
        }

        private static void BuildTorsoCollarAndPauldrons(
            Transform modelRoot, Transform chestTarget, Transform leftUpperArm, Transform rightUpperArm,
            Material clothMat, Material innerMat, Material goldMat, bool hasPauldrons)
        {
            // 古風立領／交領護胸
            var collar = CreateMeshPart(modelRoot, $"{OutfitMarkerName}_Collar",
                ProceduralMeshLibrary.CreateTaperedFrustumMesh(12, 0.21f, 0.15f, 0.14f),
                new Vector3(0f, 1.44f, 0.01f), Quaternion.identity, new Vector3(1.02f, 1f, 0.90f), innerMat);
            collar.transform.SetParent(chestTarget, true);

            // 交領金邊斜襟
            var lapelL = CreatePrimitivePart(modelRoot, PrimitiveType.Cube, $"{OutfitMarkerName}_LapelL",
                new Vector3(-0.04f, 1.24f, 0.14f), Quaternion.Euler(0f, 0f, -24f), new Vector3(0.045f, 0.36f, 0.03f), goldMat);
            lapelL.transform.SetParent(chestTarget, true);

            var lapelR = CreatePrimitivePart(modelRoot, PrimitiveType.Cube, $"{OutfitMarkerName}_LapelR",
                new Vector3(0.04f, 1.24f, 0.145f), Quaternion.Euler(0f, 0f, 24f), new Vector3(0.045f, 0.36f, 0.03f), clothMat);
            lapelR.transform.SetParent(chestTarget, true);

            if (!hasPauldrons) return;

            // 左右古銅金肩甲（若找得到上臂骨骼則掛在肩部上方）
            AttachPauldron(modelRoot, leftUpperArm ?? chestTarget, new Vector3(-0.23f, 1.43f, 0f), Quaternion.Euler(0f, 0f, 18f), goldMat, $"{OutfitMarkerName}_PauldronL");
            AttachPauldron(modelRoot, rightUpperArm ?? chestTarget, new Vector3(0.23f, 1.43f, 0f), Quaternion.Euler(0f, 0f, -18f), goldMat, $"{OutfitMarkerName}_PauldronR");
        }

        private static void AttachPauldron(Transform modelRoot, Transform targetBone, Vector3 localPos, Quaternion localRot, Material mat, string name)
        {
            var pauldron = CreateMeshPart(modelRoot, name,
                ProceduralMeshLibrary.CreateTaperedFrustumMesh(8, 0.14f, 0.09f, 0.09f),
                localPos, localRot, new Vector3(1.1f, 1f, 0.95f), mat);
            pauldron.transform.SetParent(targetBone, true);
        }

        private static void BuildWideSleeve(
            Transform modelRoot, Transform lowerArmBone, Transform handBone,
            Material sleeveMat, Material goldMat, string name)
        {
            if (lowerArmBone == null || handBone == null) return;

            Vector3 dir = (handBone.position - lowerArmBone.position);
            float len = dir.magnitude;
            if (len < 0.05f) return;

            Vector3 mid = Vector3.Lerp(lowerArmBone.position, handBone.position, 0.55f);
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir.normalized);

            var sleeve = new GameObject($"{OutfitMarkerName}_{name}");
            sleeve.transform.position = mid;
            sleeve.transform.rotation = rot;
            sleeve.transform.localScale = Vector3.one;
            sleeve.AddComponent<MeshFilter>().sharedMesh = ProceduralMeshLibrary.CreateTaperedFrustumMesh(10, 0.085f, 0.145f, len * 0.95f);
            sleeve.AddComponent<MeshRenderer>().sharedMaterial = sleeveMat;
            sleeve.transform.SetParent(lowerArmBone, true);

            // 袖口金邊
            var cuff = new GameObject($"{OutfitMarkerName}_{name}_Cuff");
            cuff.transform.position = Vector3.Lerp(lowerArmBone.position, handBone.position, 0.95f);
            cuff.transform.rotation = rot;
            cuff.transform.localScale = Vector3.one;
            cuff.AddComponent<MeshFilter>().sharedMesh = ProceduralMeshLibrary.CreateTaperedFrustumMesh(10, 0.146f, 0.152f, 0.045f);
            cuff.AddComponent<MeshRenderer>().sharedMaterial = goldMat;
            cuff.transform.SetParent(lowerArmBone, true);
        }

        private static void BuildHeadgear(
            Transform modelRoot, Transform headTarget,
            Material hairMat, Material goldMat, Material jadeMat, Shader litShader,
            XianxiaHeadgearType headgear)
        {
            if (headgear == XianxiaHeadgearType.None) return;

            if (headgear == XianxiaHeadgearType.BambooHat)
            {
                var hat = CreateMeshPart(modelRoot, $"{OutfitMarkerName}_BambooHat",
                    ProceduralMeshLibrary.CreateConicalHatMesh(18, 0.46f, 0.21f),
                    new Vector3(0f, 1.68f, 0f), Quaternion.identity, Vector3.one,
                    CreateUrpMaterial(litShader, new Color(0.60f, 0.48f, 0.26f), 0.02f, 0.18f, null));
                hat.transform.SetParent(headTarget, true);
                return;
            }

            // 烏黑長髮基底（後腦披肩長髮）
            var backHair = CreateMeshPart(modelRoot, $"{OutfitMarkerName}_BackHair",
                ProceduralMeshLibrary.CreateTaperedFrustumMesh(8, 0.16f, 0.10f, 0.42f),
                new Vector3(0f, 1.48f, -0.10f), Quaternion.Euler(10f, 0f, 0f), new Vector3(1.1f, 1f, 0.55f), hairMat);
            backHair.transform.SetParent(headTarget, true);

            // 頭頂髮髻
            var topknot = CreatePrimitivePart(modelRoot, PrimitiveType.Sphere, $"{OutfitMarkerName}_Topknot",
                new Vector3(0f, 1.76f, -0.02f), Quaternion.identity, new Vector3(0.11f, 0.11f, 0.11f), hairMat);
            topknot.transform.SetParent(headTarget, true);

            if (headgear == XianxiaHeadgearType.DaoistCrownAndHair)
            {
                // 古風束髮玉冠 + 橫簪
                var crown = CreateMeshPart(modelRoot, $"{OutfitMarkerName}_DaoistCrown",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(8, 0.068f, 0.055f, 0.09f),
                    new Vector3(0f, 1.78f, -0.02f), Quaternion.identity, Vector3.one, goldMat);
                crown.transform.SetParent(headTarget, true);

                var hairpin = CreatePrimitivePart(modelRoot, PrimitiveType.Cylinder, $"{OutfitMarkerName}_Hairpin",
                    new Vector3(0f, 1.79f, -0.02f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.015f, 0.14f, 0.015f), jadeMat);
                hairpin.transform.SetParent(headTarget, true);
            }
            else if (headgear == XianxiaHeadgearType.YoungProdigyTopknot)
            {
                // 少年束髮金環
                var band = CreateMeshPart(modelRoot, $"{OutfitMarkerName}_TopknotBand",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(10, 0.062f, 0.062f, 0.035f),
                    new Vector3(0f, 1.74f, -0.02f), Quaternion.identity, Vector3.one, goldMat);
                band.transform.SetParent(headTarget, true);
            }
        }

        private static void BuildBackProps(
            Transform modelRoot, Transform chestTarget,
            Material goldMat, Material jadeMat, Shader litShader,
            XianxiaBackPropType backProp, Color glowColor)
        {
            if (backProp == XianxiaBackPropType.None) return;

            if (backProp == XianxiaBackPropType.SpiritSwordAndHalo)
            {
                // 背負靈劍 + 劍柄
                var sword = CreateMeshPart(modelRoot, $"{OutfitMarkerName}_BackSpiritSword",
                    ProceduralMeshLibrary.CreateSwordBladeMesh(0.10f, 0.036f, 1.18f),
                    new Vector3(-0.08f, 0.92f, -0.22f), Quaternion.Euler(0f, 0f, -24f), Vector3.one,
                    CreateUrpMaterial(litShader, new Color(0.95f, 0.85f, 0.48f), 0.85f, 0.80f, glowColor * 1.4f));
                sword.transform.SetParent(chestTarget, true);

                var hilt = CreatePrimitivePart(modelRoot, PrimitiveType.Cylinder, $"{OutfitMarkerName}_SwordHilt",
                    new Vector3(0.20f, 1.54f, -0.22f), Quaternion.Euler(0f, 0f, -24f), new Vector3(0.035f, 0.14f, 0.035f), jadeMat);
                hilt.transform.SetParent(chestTarget, true);

                AttachHalo(modelRoot, chestTarget, glowColor, litShader);
            }
            else if (backProp == XianxiaBackPropType.HunterSpear)
            {
                var spear = CreatePrimitivePart(modelRoot, PrimitiveType.Cylinder, $"{OutfitMarkerName}_BackSpear",
                    new Vector3(0f, 1.15f, -0.22f), Quaternion.Euler(0f, 0f, -20f), new Vector3(0.045f, 0.95f, 0.045f),
                    CreateUrpMaterial(litShader, new Color(0.35f, 0.22f, 0.14f), 0.05f, 0.25f, null));
                spear.transform.SetParent(chestTarget, true);
            }
            else if (backProp == XianxiaBackPropType.AuraHaloOnly)
            {
                AttachHalo(modelRoot, chestTarget, glowColor, litShader);
            }
        }

        private static void AttachHalo(Transform modelRoot, Transform chestTarget, Color glowColor, Shader litShader)
        {
            var haloMat = CreateUrpMaterial(litShader, glowColor, 0.4f, 0.7f, glowColor * 1.6f);
            var halo = CreateMeshPart(modelRoot, $"{OutfitMarkerName}_SpiritHalo",
                ProceduralMeshLibrary.GetTorusRingMesh(),
                new Vector3(0f, 1.30f, -0.27f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.46f, 0.46f, 0.46f), haloMat);
            halo.transform.SetParent(chestTarget, true);
        }

        private static GameObject CreateMeshPart(Transform modelRoot, string name, Mesh mesh, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(modelRoot, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreatePrimitivePart(Transform modelRoot, PrimitiveType type, string name, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(col);
                else UnityEngine.Object.DestroyImmediate(col);
            }
            go.transform.SetParent(modelRoot, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = mat;
            return go;
        }

        private static Material CreateUrpMaterial(Shader litShader, Color baseColor, float metallic, float smoothness, Color? emission)
        {
            var mat = new Material(litShader);
            mat.color = baseColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            return mat;
        }
    }
}
