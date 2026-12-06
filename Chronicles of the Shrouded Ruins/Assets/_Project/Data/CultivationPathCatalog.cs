using System.Collections.Generic;
using UnityEngine;

namespace ShroudedRuins.Data
{
    /// <summary>
    /// Canonical realm definitions & lookup helper for LuanGu, MiJing, and JinHua with subdivided stages.
    /// </summary>
    public static class CultivationPathCatalog
    {
        public static readonly string[] LuanGuRealms =
        {
            "凡俗",
            "搬血境・初期", "搬血境・中期", "搬血境・後期", "搬血境・極境",
            "洞天境・一洞天", "洞天境・三洞天", "洞天境・六洞天", "洞天境・九洞天", "洞天境・十洞天",
            "化靈境・肉身成靈", "化靈境・再塑真我", "化靈境・洞天養靈",
            "銘紋境・初階", "銘紋境・圓滿",
            "列陣境・初階", "列陣境・圓滿",
            "尊者境・初階", "尊者境・圓滿",
            "神火境", "真一境", "聖祭境", "天神境",
            "虛道境", "斬我境", "遁一境", "至尊境",
            "真仙境", "仙王境・普通", "仙王境・絕頂", "仙王境・巨頭", "準仙帝境", "仙帝境"
        };

        /// <summary>Index in LuanGuRealms where 化靈境 begins (required for flight in DaHuang).</summary>
        public const int LuanGuHuaLingMinLevel = 10;

        public static readonly string[] MiJingRealms =
        {
            "凡俗",
            "輪海・苦海", "輪海・命泉", "輪海・神橋", "輪海・彼岸",
            "道宮・一重天", "道宮・三重天", "道宮・五重圓滿",
            "四極・初境", "四極・圓滿",
            "化龍・一變", "化龍・五變", "化龍・九變圓滿",
            "仙台一・半步大能", "仙台二・大能", "仙台三・斬道王者", "仙台四・半聖",
            "仙台五・聖人", "仙台六・聖人王", "仙台七・大聖", "仙台八・準帝", "仙台九・大帝",
            "紅塵仙", "真仙", "仙王", "準仙帝", "仙帝"
        };

        public static readonly string[] JinHuaRealms =
        {
            "凡俗",
            "覺醒境・初階", "覺醒境・圓滿",
            "枷鎖境・三道枷鎖", "枷鎖境・六道以上",
            "逍遙境", "觀想境", "餐霞境", "塑形境", "金身境",
            "亞聖境", "聖者境", "映照諸天境",
            "神祇境", "天尊境", "大能境", "宇究境",
            "仙王／大宇級", "準仙帝", "仙帝／祭道"
        };

        public static string GetRealmName(CultivationPathType path, int level)
        {
            string[] table = path switch
            {
                CultivationPathType.LuanGu => LuanGuRealms,
                CultivationPathType.MiJing => MiJingRealms,
                CultivationPathType.JinHua => JinHuaRealms,
                _ => LuanGuRealms
            };

            if (level <= 0) return table[0];
            if (level >= table.Length) return table[table.Length - 1];
            return table[level];
        }

        public static bool CanFlyInEra(EraRealm era, int luanGuLevel)
        {
            if (era == EraRealm.DaHuang)
            {
                return luanGuLevel >= LuanGuHuaLingMinLevel;
            }
            return true;
        }

        public static float GetRequiredExpForNextRealm(int currentRealmLevel)
        {
            return 300f * Mathf.Pow(1.42f, Mathf.Max(0, currentRealmLevel));
        }

        public static CultivationPathSO CreateRuntimePath(CultivationPathType pathType)
        {
            var so = ScriptableObject.CreateInstance<CultivationPathSO>();
            string[] names = pathType switch
            {
                CultivationPathType.LuanGu => LuanGuRealms,
                CultivationPathType.MiJing => MiJingRealms,
                CultivationPathType.JinHua => JinHuaRealms,
                _ => LuanGuRealms
            };

            string id = $"path_{pathType.ToString().ToLowerInvariant()}";
            string title = pathType switch
            {
                CultivationPathType.LuanGu => "亂古法（大荒）",
                CultivationPathType.MiJing => "秘境法（北斗）",
                CultivationPathType.JinHua => "進化路（崑崙）",
                _ => pathType.ToString()
            };
            so.InitializeIdentity(id, title);

            var tiers = new List<RealmTierConfig>();
            for (int i = 1; i < names.Length; i++)
            {
                tiers.Add(new RealmTierConfig
                {
                    RealmName = names[i],
                    RealmLevel = i,
                    RequiredCultivationExp = 300f * Mathf.Pow(1.42f, i - 1),
                    LifespanBonusYears = 25f * Mathf.Pow(1.45f, i - 1),
                    TribulationWaveCount = Mathf.Min(9, 2 + (i - 1) / 4),
                    TribulationDamageMultiplier = 1f + (i - 1) * 0.18f
                });
            }

            string json = JsonUtility.ToJson(new PathSerializationHelper
            {
                pathType = pathType,
                tiers = tiers
            });
            JsonUtility.FromJsonOverwrite(json, so);
            return so;
        }

        [System.Serializable]
        private class PathSerializationHelper
        {
            public CultivationPathType pathType;
            public List<RealmTierConfig> tiers;
        }
    }
}
