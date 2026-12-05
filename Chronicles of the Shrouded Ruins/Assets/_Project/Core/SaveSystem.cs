using System;
using System.Collections.Generic;
using System.IO;
using ShroudedRuins.Data;
using UnityEngine;

namespace ShroudedRuins.Core
{
    [Serializable]
    public class PathRealmEntry
    {
        public CultivationPathType Path;
        public int Level;
    }

    [Serializable]
    public class ItemCountEntry
    {
        public string ItemId;
        public int Count;
    }

    [Serializable]
    public class NpcAffinityEntry
    {
        public string NpcId;
        public int Affinity;
    }

    [Serializable]
    public class RunSaveData
    {
        public string OriginId;
        public EraRealm CurrentEra;
        public string CurrentNodeId;
        public float LifespanRemainingYears;
        public float DaoPurity = 100f;
        public float Impurities;
        public float SamsaraMastery;
        public List<PathRealmEntry> PathRealms = new List<PathRealmEntry>();
        public List<ItemCountEntry> InventoryItems = new List<ItemCountEntry>();
        public List<string> UnlockedAchievements = new List<string>();
    }

    [Serializable]
    public class SamsaraSaveData
    {
        public bool SamsaraPending;
        public int ReincarnationCount;
        public string InheritedConstitutionId;
        public List<string> InheritedTreasureIds = new List<string>();
        public List<LearnedTechniqueState> InheritedTechniques = new List<LearnedTechniqueState>();
        public List<string> KarmaFlags = new List<string>();
        public List<NpcAffinityEntry> NpcAffinities = new List<NpcAffinityEntry>();
    }

    /// <summary>
    /// Dual-layer JSON persistence separating RunSave (current life) from SamsaraSave (cross-life).
    /// </summary>
    public sealed class SaveSystem
    {
        public const string RunFileName = "RunSave.json";
        public const string SamsaraFileName = "SamsaraSave.json";

        private readonly string _saveDirectory;

        public SaveSystem(string saveDirectory = null)
        {
            _saveDirectory = string.IsNullOrEmpty(saveDirectory) ? Application.persistentDataPath : saveDirectory;
        }

        public string RunFilePath => Path.Combine(_saveDirectory, RunFileName);
        public string SamsaraFilePath => Path.Combine(_saveDirectory, SamsaraFileName);

        public void SaveRun(RunSaveData data)
        {
            EnsureDirectory();
            string json = JsonUtility.ToJson(data ?? new RunSaveData(), true);
            File.WriteAllText(RunFilePath, json);
        }

        public RunSaveData LoadRun()
        {
            if (!File.Exists(RunFilePath)) return null;
            string json = File.ReadAllText(RunFilePath);
            return JsonUtility.FromJson<RunSaveData>(json);
        }

        public void DeleteRun()
        {
            if (File.Exists(RunFilePath)) File.Delete(RunFilePath);
        }

        public void SaveSamsara(SamsaraSaveData data)
        {
            EnsureDirectory();
            string json = JsonUtility.ToJson(data ?? new SamsaraSaveData(), true);
            File.WriteAllText(SamsaraFilePath, json);
        }

        public SamsaraSaveData LoadSamsara()
        {
            if (!File.Exists(SamsaraFilePath)) return null;
            string json = File.ReadAllText(SamsaraFilePath);
            return JsonUtility.FromJson<SamsaraSaveData>(json);
        }

        public void SetSamsaraPending(bool pending)
        {
            var data = LoadSamsara() ?? new SamsaraSaveData();
            data.SamsaraPending = pending;
            SaveSamsara(data);
        }

        private void EnsureDirectory()
        {
            if (!Directory.Exists(_saveDirectory))
            {
                Directory.CreateDirectory(_saveDirectory);
            }
        }
    }
}
