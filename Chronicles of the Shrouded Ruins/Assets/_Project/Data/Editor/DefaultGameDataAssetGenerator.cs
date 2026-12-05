using System.Collections.Generic;
using System.IO;
using ShroudedRuins.Data;
using UnityEditor;
using UnityEngine;

namespace ShroudedRuins.Data.Editor
{
    /// <summary>
    /// Generates default ScriptableObject .asset files under Assets/_Project/Data/Assets/
    /// so all game content is modularized as editable assets rather than hardcoded fallbacks.
    /// </summary>
    public static class DefaultGameDataAssetGenerator
    {
        public const string AssetsRoot = "Assets/_Project/Data/Assets";

        [MenuItem("ShroudedRuins/Data/Generate Default Data Assets")]
        public static void GenerateAll()
        {
            EnsureFolders();

            GenerateCultivationPaths();
            GenerateOrigins();
            GenerateConstitutions();
            GenerateTechniques();
            GenerateTreasures();
            GenerateItems();
            GenerateEnemies();
            GenerateWorldNodes();
            GenerateKarmaEvents();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[DefaultGameDataAssetGenerator] 所有預設 ScriptableObject 資產已生成／更新完成。");
        }

        private static void EnsureFolders()
        {
            string[] subDirs =
            {
                "CultivationPaths", "Origins", "Constitutions", "Techniques",
                "Treasures", "Items", "Enemies", "WorldNodes", "KarmaEvents"
            };
            if (!Directory.Exists(AssetsRoot)) Directory.CreateDirectory(AssetsRoot);
            foreach (var sub in subDirs)
            {
                string full = $"{AssetsRoot}/{sub}";
                if (!Directory.Exists(full)) Directory.CreateDirectory(full);
            }
        }

        private static void GenerateCultivationPaths()
        {
            CreateOrReplace($"{AssetsRoot}/CultivationPaths/CultivationPath_LuanGu.asset", CultivationPathCatalog.CreateRuntimePath(CultivationPathType.LuanGu));
            CreateOrReplace($"{AssetsRoot}/CultivationPaths/CultivationPath_MiJing.asset", CultivationPathCatalog.CreateRuntimePath(CultivationPathType.MiJing));
            CreateOrReplace($"{AssetsRoot}/CultivationPaths/CultivationPath_JinHua.asset", CultivationPathCatalog.CreateRuntimePath(CultivationPathType.JinHua));
        }

        private static void GenerateOrigins()
        {
            CreateOrigin("Origin_ShiCun.asset", "origin_shicun", "石村遺孤", "自大荒石村走出的無名少年，根基紮實。", EraRealm.DaHuang, 100f,
                new List<StatModifier> { new StatModifier { Stat = StatType.MaxHealth, Operation = ModifierOp.Flat, Value = 20f } });
            CreateOrigin("Origin_HuangGuAristocrat.asset", "origin_beidou_aristocrat", "北斗世家旁支", "出身北斗荒古世家，自幼耳濡目染秘境修行法。", EraRealm.Beidou, 110f,
                new List<StatModifier> { new StatModifier { Stat = StatType.MaxQi, Operation = ModifierOp.Flat, Value = 25f } });
            CreateOrigin("Origin_KunLunExplorer.asset", "origin_kunlun_walker", "崑崙行者", "天地異變後踏入崑崙場域的散修，靈覺敏銳。", EraRealm.Kunlun, 105f,
                new List<StatModifier> { new StatModifier { Stat = StatType.MoveSpeed, Operation = ModifierOp.PercentAdd, Value = 0.08f } });
        }

        private static void GenerateConstitutions()
        {
            CreateConstitution("Constitution_HuangGu.asset", "const_huanggu", "荒古聖體", "肉身成聖、氣血如龍的至強體質，極境突破潛力極高。", 5, 0.95f, 0.25f,
                new List<StatModifier>
                {
                    new StatModifier { Stat = StatType.MaxHealth, Operation = ModifierOp.PercentAdd, Value = 0.25f },
                    new StatModifier { Stat = StatType.AttackPower, Operation = ModifierOp.PercentAdd, Value = 0.15f }
                });
            CreateConstitution("Constitution_ZhiZunBone.asset", "const_zhizun_bone", "天生至尊骨", "骨生大道符文，施展寶術威力倍增。", 5, 1.15f, 0.15f,
                new List<StatModifier>
                {
                    new StatModifier { Stat = StatType.AttackPower, Operation = ModifierOp.PercentAdd, Value = 0.20f },
                    new StatModifier { Stat = StatType.MaxQi, Operation = ModifierOp.PercentAdd, Value = 0.15f }
                });
            CreateConstitution("Constitution_FanTi.asset", "const_fanti", "後天凡體", "看似平凡無奇的道體，無先天枷鎖，修行平穩。", 1, 1.0f, 0.05f,
                new List<StatModifier>());
        }

        private static void GenerateTechniques()
        {
            var primary = ScriptableObject.CreateInstance<TechniqueSO>();
            primary.InitializeIdentity("tech_primary_baoshu", "太古寶術・破空", "可蓄力的直接打擊寶術；過載將失去精準瞄準並伴隨中心距離傷害衰減。");
            primary.ConfigureForTest(
                new TechniqueBaseParams
                {
                    BaseDamage = 28f, BaseWindup = 0.18f, BaseActiveWindow = 0.18f, BaseRecovery = 0.28f,
                    BaseQiCost = 10f, BaseCooldown = 0.45f, BaseHitboxSize = new Vector3(2.2f, 1.8f, 2.5f),
                    DamageNature = DamageNature.DirectHit
                },
                new MasteryScalingConfig
                {
                    WindupReductionPerLevel = 0.004f, RecoveryReductionPerLevel = 0.005f,
                    QiCostReductionPerLevel = 0.2f, CooldownReductionPerLevel = 0.01f,
                    RealmReductionPerTier = 0.01f,
                    MinWindup = 0.06f, MinRecovery = 0.10f, MinQiCost = 2f, MinCooldown = 0.2f
                },
                new ChargeConfig
                {
                    SupportsCharge = true, MaxChargeDuration = 2.5f, OverchargeThreshold = 1.5f,
                    ActiveWindowBonusPerSec = 0.08f, HitboxScaleBonusPerSec = 0.45f,
                    QiCostBonusPerSec = 8f, DamageMultiplierPerSec = 0.6f,
                    OverchargeOffsetBaseRadius = 1.0f, OverchargeOffsetRadiusPerSec = 1.5f,
                    CenterDistanceMinMultiplier = 0.25f,
                    CenterDistanceFalloffCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.25f)
                });
            CreateOrReplace($"{AssetsRoot}/Techniques/Tech_PrimaryBaoShu.asset", primary);

            var formation = ScriptableObject.CreateInstance<TechniqueSO>();
            formation.InitializeIdentity("tech_formation_array", "九宮殺陣", "於戰場地面即時落點佈陣，持續造成領域傷害（不觸發受擊打斷）。");
            formation.ConfigureForTest(
                new TechniqueBaseParams
                {
                    BaseDamage = 12f, BaseWindup = 0.15f, BaseActiveWindow = 5.0f, BaseRecovery = 0.2f,
                    BaseQiCost = 20f, BaseCooldown = 3.0f, BaseHitboxSize = new Vector3(6f, 1f, 6f),
                    DamageNature = DamageNature.PeriodicField, IsFormationField = true
                },
                new MasteryScalingConfig { MinWindup = 0.05f, MinRecovery = 0.1f, MinQiCost = 5f, MinCooldown = 1f },
                new ChargeConfig { SupportsCharge = false, CenterDistanceMinMultiplier = 0.35f, CenterDistanceFalloffCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.35f) });
            CreateOrReplace($"{AssetsRoot}/Techniques/Tech_FormationArray.asset", formation);

            var enemyClaw = ScriptableObject.CreateInstance<TechniqueSO>();
            enemyClaw.InitializeIdentity("tech_enemy_claw", "凶獸撲擊", "大荒凶獸與敵人的基礎直接打擊招式。");
            enemyClaw.ConfigureForTest(
                new TechniqueBaseParams
                {
                    BaseDamage = 15f, BaseWindup = 0.45f, BaseActiveWindow = 0.20f, BaseRecovery = 0.50f,
                    BaseQiCost = 0f, BaseCooldown = 1.5f, BaseHitboxSize = new Vector3(2.0f, 1.8f, 2.2f),
                    DamageNature = DamageNature.DirectHit
                },
                new MasteryScalingConfig(),
                new ChargeConfig { SupportsCharge = false, CenterDistanceMinMultiplier = 0.3f, CenterDistanceFalloffCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.3f) });
            CreateOrReplace($"{AssetsRoot}/Techniques/Tech_EnemyClaw.asset", enemyClaw);
        }

        private static void GenerateTreasures()
        {
            CreateTreasure("Treasure_QingTongGuDing.asset", "treasure_qingtong_ding", "萬物母氣鼎（殘片）", "可隨輪迴轉世傳承的至寶雛形。", 8, true, "");
            CreateTreasure("Treasure_ShiHaoJianTai.asset", "treasure_jiantai", "大羅劍胎", "蘊含無上劍意的殘破劍胎。", 9, true, "tech_primary_baoshu");
        }

        private static void GenerateItems()
        {
            CreateItem("Item_ShouNai.asset", "item_shounai", "太古遺種獸奶", "大荒石村特產，滋養氣血。", ItemCategory.Elixir, 99, 25f);
            CreateItem("Item_YuanShi.asset", "item_yuanshi", "純淨源石", "北斗修行硬通貨，蘊含精純靈氣。", ItemCategory.SourceStone, 999, 50f);
            CreateItem("Item_HuaFen.asset", "item_huafen", "異域奇異花粉", "崑崙進化路突破所需的催化花粉。", ItemCategory.Pollen, 99, 60f);
            CreateItem("Item_ZhenWenMedia.asset", "item_zhenwen_jade", "刻陣玉簡", "佈置高階場域陣紋所需的媒介。", ItemCategory.FormationMedium, 50, 1f);
        }

        private static void GenerateEnemies()
        {
            CreateEnemy("Enemy_XiongShou.asset", "enemy_xiongshou", "太古遺種・凶獸", 180f, 6f, 4.2f, 15f, false, new List<string> { "tech_enemy_claw" });
            CreateEnemy("Enemy_JinQuZhiZun.asset", "enemy_jinqu_zhizun", "禁區沉眠至尊", 1200f, 25f, 5.5f, 22f, true, new List<string> { "tech_enemy_claw" });
        }

        private static void GenerateWorldNodes()
        {
            CreateWorldNode("WorldNode_DaHuang.asset", "node_dahuang", "大荒古域・石村", EraRealm.DaHuang, false, new Vector3(-4f, 0f, 0f), new List<string> { "node_beidou", "node_kunlun" });
            CreateWorldNode("WorldNode_Beidou.asset", "node_beidou", "北斗星域・荒古禁地", EraRealm.Beidou, true, new Vector3(0f, 2f, 0f), new List<string> { "node_dahuang", "node_kunlun" });
            CreateWorldNode("WorldNode_Kunlun.asset", "node_kunlun", "崑崙場域・煉獄", EraRealm.Kunlun, false, new Vector3(4f, 0f, 0f), new List<string> { "node_dahuang", "node_beidou" });
        }

        private static void GenerateKarmaEvents()
        {
            CreateKarmaEvent("KarmaEvent_ShiHao.asset", "karma_npc_shihao", "少年石昊", "npc_shihao",
                new List<KarmaChoice>
                {
                    new KarmaChoice { ChoiceText = "贈予獸奶／源石結善緣", AffinityDelta = 25, GrantedKarmaFlag = "ally_npc_shihao", RewardItemId = "item_shounai" },
                    new KarmaChoice { ChoiceText = "切磋論道", AffinityDelta = 10, GrantedKarmaFlag = "spar_npc_shihao" },
                    new KarmaChoice { ChoiceText = "冷眼旁觀／奪寶", AffinityDelta = -30, GrantedKarmaFlag = "enemy_npc_shihao" }
                });
            CreateKarmaEvent("KarmaEvent_YeFan.asset", "karma_npc_yefan", "荒古聖體葉凡", "npc_yefan",
                new List<KarmaChoice>
                {
                    new KarmaChoice { ChoiceText = "共探荒古禁地", AffinityDelta = 25, GrantedKarmaFlag = "ally_npc_yefan", RewardItemId = "item_yuanshi" },
                    new KarmaChoice { ChoiceText = "問道秘境法", AffinityDelta = 10, GrantedKarmaFlag = "spar_npc_yefan" },
                    new KarmaChoice { ChoiceText = "截殺奪源", AffinityDelta = -35, GrantedKarmaFlag = "enemy_npc_yefan" }
                });
            CreateKarmaEvent("KarmaEvent_ChuFeng.asset", "karma_npc_chufeng", "崑崙行者楚風", "npc_chufeng",
                new List<KarmaChoice>
                {
                    new KarmaChoice { ChoiceText = "交換異域花粉情報", AffinityDelta = 25, GrantedKarmaFlag = "ally_npc_chufeng", RewardItemId = "item_huafen" },
                    new KarmaChoice { ChoiceText = "場域陣紋切磋", AffinityDelta = 10, GrantedKarmaFlag = "spar_npc_chufeng" },
                    new KarmaChoice { ChoiceText = "背刺奪寶", AffinityDelta = -30, GrantedKarmaFlag = "enemy_npc_chufeng" }
                });
            CreateKarmaEvent("KarmaEvent_LiuShen.asset", "karma_npc_liushen", "祭靈・柳神", "npc_liushen",
                new List<KarmaChoice>
                {
                    new KarmaChoice { ChoiceText = "虔誠敬奉柳神", AffinityDelta = 30, GrantedKarmaFlag = "ally_npc_liushen" },
                    new KarmaChoice { ChoiceText = "請教時間長河隱秘", AffinityDelta = 15, GrantedKarmaFlag = "spar_npc_liushen" },
                    new KarmaChoice { ChoiceText = "窺探焦黑柳木本源", AffinityDelta = -25, GrantedKarmaFlag = "enemy_npc_liushen" }
                });
        }

        private static void CreateOrigin(string fileName, string id, string displayName, string desc, EraRealm era, float lifespan, List<StatModifier> mods)
        {
            var so = ScriptableObject.CreateInstance<OriginSO>();
            so.InitializeIdentity(id, displayName, desc);
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new OriginHelper { startingEra = era, baseLifespanYears = lifespan, baseModifiers = mods }), so);
            CreateOrReplace($"{AssetsRoot}/Origins/{fileName}", so);
        }

        private static void CreateConstitution(string fileName, string id, string displayName, string desc, int rarity, float speedMult, float tribRes, List<StatModifier> mods)
        {
            var so = ScriptableObject.CreateInstance<ConstitutionSO>();
            so.InitializeIdentity(id, displayName, desc);
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new ConstitutionHelper { rarityTier = rarity, cultivationSpeedMultiplier = speedMult, tribulationResistance = tribRes, passiveModifiers = mods }), so);
            CreateOrReplace($"{AssetsRoot}/Constitutions/{fileName}", so);
        }

        private static void CreateTreasure(string fileName, string id, string displayName, string desc, int grade, bool inherit, string grantedTechId)
        {
            var so = ScriptableObject.CreateInstance<TreasureSO>();
            so.InitializeIdentity(id, displayName, desc);
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new TreasureHelper { grade = grade, canBeInheritedInSamsara = inherit, grantedTechniqueId = grantedTechId }), so);
            CreateOrReplace($"{AssetsRoot}/Treasures/{fileName}", so);
        }

        private static void CreateItem(string fileName, string id, string displayName, string desc, ItemCategory cat, int maxStack, float potency)
        {
            var so = ScriptableObject.CreateInstance<ItemSO>();
            so.InitializeIdentity(id, displayName, desc);
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new ItemHelper { category = cat, maxStack = maxStack, potency = potency }), so);
            CreateOrReplace($"{AssetsRoot}/Items/{fileName}", so);
        }

        private static void CreateEnemy(string fileName, string id, string displayName, float hp, float def, float speed, float aggro, bool boss, List<string> techs)
        {
            var so = ScriptableObject.CreateInstance<EnemySO>();
            so.InitializeIdentity(id, displayName);
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new EnemyHelper { maxHealth = hp, defense = def, moveSpeed = speed, aggroRadius = aggro, isSupremeBoss = boss, techniqueIds = techs }), so);
            CreateOrReplace($"{AssetsRoot}/Enemies/{fileName}", so);
        }

        private static void CreateWorldNode(string fileName, string id, string displayName, EraRealm era, bool forbidden, Vector3 mapPos, List<string> connected)
        {
            var so = ScriptableObject.CreateInstance<WorldNodeSO>();
            so.InitializeIdentity(id, displayName);
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new WorldNodeHelper { eraRealm = era, isForbiddenZone = forbidden, starMapPosition = mapPos, connectedNodeIds = connected }), so);
            CreateOrReplace($"{AssetsRoot}/WorldNodes/{fileName}", so);
        }

        private static void CreateKarmaEvent(string fileName, string id, string displayName, string npcId, List<KarmaChoice> choices)
        {
            var so = ScriptableObject.CreateInstance<KarmaEventSO>();
            so.InitializeIdentity(id, displayName);
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new KarmaHelper { npcId = npcId, choices = choices }), so);
            CreateOrReplace($"{AssetsRoot}/KarmaEvents/{fileName}", so);
        }

        private static void CreateOrReplace(string path, Object asset)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Object>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(asset, path);
        }

        [System.Serializable] private class OriginHelper { public EraRealm startingEra; public float baseLifespanYears; public List<StatModifier> baseModifiers; }
        [System.Serializable] private class ConstitutionHelper { public int rarityTier; public float cultivationSpeedMultiplier; public float tribulationResistance; public List<StatModifier> passiveModifiers; }
        [System.Serializable] private class TreasureHelper { public int grade; public bool canBeInheritedInSamsara; public string grantedTechniqueId; }
        [System.Serializable] private class ItemHelper { public ItemCategory category; public int maxStack; public float potency; }
        [System.Serializable] private class EnemyHelper { public float maxHealth; public float defense; public float moveSpeed; public float aggroRadius; public bool isSupremeBoss; public List<string> techniqueIds; }
        [System.Serializable] private class WorldNodeHelper { public EraRealm eraRealm; public bool isForbiddenZone; public Vector3 starMapPosition; public List<string> connectedNodeIds; }
        [System.Serializable] private class KarmaHelper { public string npcId; public List<KarmaChoice> choices; }
    }
}
