using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ShroudedRuins.Data;
using UnityEngine;

namespace ShroudedRuins.Core
{
    [Serializable]
    public class PlayerProfileRecord
    {
        public string PlayerId = "local_player";
        public string OriginId = string.Empty;
        public string ConstitutionId = string.Empty;
        public EraRealm CurrentEra = EraRealm.DaHuang;
        public string CurrentNodeId = string.Empty;
        public float LifespanRemainingYears = 100f;
        public int ReincarnationCount;
        public float SamsaraMastery;
        public string LastUpdatedUtc = string.Empty;
    }

    [Serializable]
    public class PlayerCombatStatsRecord
    {
        public float MaxHealth = 200f;
        public float CurrentHealth = 200f;
        public float MaxQi = 100f;
        public float CurrentQi = 100f;
        public float Defense = 10f;
        public float DaoPurity = 100f;
        public float Impurities;
    }

    [Serializable]
    public class PlayerCultivationRecord
    {
        public CultivationPathType Path;
        public int RealmLevel;
        public string RealmName = string.Empty;
        public float CurrentExp;
    }

    [Serializable]
    public class PlayerDatabaseRecord
    {
        public PlayerProfileRecord Profile = new PlayerProfileRecord();
        public PlayerCombatStatsRecord CombatStats = new PlayerCombatStatsRecord();
        public List<PlayerCultivationRecord> CultivationPaths = new List<PlayerCultivationRecord>();
        public List<LearnedTechniqueState> LearnedTechniques = new List<LearnedTechniqueState>();
        public List<string> OwnedTreasures = new List<string>();
        public List<ItemCountEntry> InventoryItems = new List<ItemCountEntry>();
        public List<string> KarmaFlags = new List<string>();
        public List<NpcAffinityEntry> NpcAffinities = new List<NpcAffinityEntry>();
        public List<string> UnlockedAchievements = new List<string>();
    }

    /// <summary>
    /// Dedicated JSON database storing all player state across 8 structured tables.
    /// </summary>
    public sealed class PlayerDatabase
    {
        public const string DatabaseFileName = "PlayerDatabase.json";
        private readonly string _directory;

        public string DatabaseFilePath => Path.Combine(_directory, DatabaseFileName);

        public PlayerDatabase(string directory = null)
        {
            _directory = string.IsNullOrEmpty(directory) ? Application.persistentDataPath : directory;
        }

        public PlayerDatabaseRecord SyncFromSnapshot(
            GameStateSnapshot snapshot,
            float currentHp,
            float maxHp,
            float currentQi,
            float maxQi,
            float defense = 10f,
            IReadOnlyDictionary<CultivationPathType, float> pathExps = null)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));

            var record = new PlayerDatabaseRecord
            {
                Profile = new PlayerProfileRecord
                {
                    PlayerId = "local_player",
                    OriginId = snapshot.OriginId ?? string.Empty,
                    ConstitutionId = snapshot.ConstitutionId ?? string.Empty,
                    CurrentEra = snapshot.CurrentEra,
                    CurrentNodeId = snapshot.CurrentNodeId ?? string.Empty,
                    LifespanRemainingYears = snapshot.LifespanRemainingYears,
                    ReincarnationCount = snapshot.ReincarnationCount,
                    SamsaraMastery = snapshot.SamsaraMastery,
                    LastUpdatedUtc = DateTime.UtcNow.ToString("O")
                },
                CombatStats = new PlayerCombatStatsRecord
                {
                    MaxHealth = maxHp,
                    CurrentHealth = currentHp,
                    MaxQi = maxQi,
                    CurrentQi = currentQi,
                    Defense = defense,
                    DaoPurity = snapshot.DaoPurity,
                    Impurities = snapshot.Impurities
                },
                OwnedTreasures = new List<string>(snapshot.OwnedTreasures),
                KarmaFlags = new List<string>(snapshot.KarmaFlags),
                UnlockedAchievements = new List<string>(snapshot.UnlockedAchievements)
            };

            foreach (CultivationPathType path in Enum.GetValues(typeof(CultivationPathType)))
            {
                int lvl = snapshot.GetRealmLevel(path);
                float exp = pathExps != null && pathExps.TryGetValue(path, out var e) ? e : 0f;
                record.CultivationPaths.Add(new PlayerCultivationRecord
                {
                    Path = path,
                    RealmLevel = lvl,
                    RealmName = CultivationPathCatalog.GetRealmName(path, lvl),
                    CurrentExp = exp
                });
            }

            foreach (var kv in snapshot.Techniques)
            {
                record.LearnedTechniques.Add(kv.Value);
            }

            foreach (var kv in snapshot.InventoryItems)
            {
                record.InventoryItems.Add(new ItemCountEntry { ItemId = kv.Key, Count = kv.Value });
            }

            foreach (var kv in snapshot.NpcAffinities)
            {
                record.NpcAffinities.Add(new NpcAffinityEntry { NpcId = kv.Key, Affinity = kv.Value });
            }

            Save(record);
            return record;
        }

        public void Save(PlayerDatabaseRecord record)
        {
            if (!Directory.Exists(_directory)) Directory.CreateDirectory(_directory);
            string json = JsonUtility.ToJson(record ?? new PlayerDatabaseRecord(), true);
            File.WriteAllText(DatabaseFilePath, json);
        }

        public PlayerDatabaseRecord Load()
        {
            if (!File.Exists(DatabaseFilePath)) return null;
            string json = File.ReadAllText(DatabaseFilePath);
            return JsonUtility.FromJson<PlayerDatabaseRecord>(json);
        }

        public string FormatSummaryReport()
        {
            var r = Load();
            if (r == null) return "【玩家資料庫】尚未建立資料紀錄。";

            var sb = new StringBuilder();
            sb.AppendLine($"<b>【玩家資料庫】</b> ({r.Profile.LastUpdatedUtc})");
            sb.AppendLine($"<b>1. 基本資料 (Profile)</b>：出身={r.Profile.OriginId} | 體質={r.Profile.ConstitutionId} | 紀元={r.Profile.CurrentEra} | 壽元={r.Profile.LifespanRemainingYears:0.0}年 | 輪迴={r.Profile.ReincarnationCount}世 ({r.Profile.SamsaraMastery * 100f:0}%)");
            sb.AppendLine($"<b>2. 戰鬥屬性 (CombatStats)</b>：氣血={r.CombatStats.CurrentHealth:0}/{r.CombatStats.MaxHealth:0} | 靈力={r.CombatStats.CurrentQi:0}/{r.CombatStats.MaxQi:0} | 道基純度={r.CombatStats.DaoPurity:0} | 雜質={r.CombatStats.Impurities:0}");
            sb.Append("<b>3. 三法修為 (CultivationPaths)</b>：");
            for (int i = 0; i < r.CultivationPaths.Count; i++)
            {
                var c = r.CultivationPaths[i];
                sb.Append($"{c.Path}[{c.RealmName}, Exp:{c.CurrentExp:0}] ");
            }
            sb.AppendLine();
            sb.AppendLine($"<b>4. 已學功法 (LearnedTechniques)</b>：{r.LearnedTechniques.Count} 部");
            sb.AppendLine($"<b>5. 持有法寶 (OwnedTreasures)</b>：{r.OwnedTreasures.Count} 件");
            sb.AppendLine($"<b>6. 背包道具 (InventoryItems)</b>：{r.InventoryItems.Count} 種");
            sb.AppendLine($"<b>7. 因果與好感 (KarmaRecords)</b>：旗標 {r.KarmaFlags.Count} 筆 | NPC關係 {r.NpcAffinities.Count} 筆");
            sb.AppendLine($"<b>8. 成就紀錄 (UnlockedAchievements)</b>：{r.UnlockedAchievements.Count} 項");
            return sb.ToString();
        }
    }
}
