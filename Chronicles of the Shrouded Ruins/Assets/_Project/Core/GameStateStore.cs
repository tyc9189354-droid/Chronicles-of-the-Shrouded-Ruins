using System;
using System.Collections.Generic;
using ShroudedRuins.Data;

namespace ShroudedRuins.Core
{
    public interface IConditionContext
    {
        int GetRealmLevel(CultivationPathType path);
        int GetMaxRealmLevel();
        bool HasCultivationPath(CultivationPathType path);
        bool HasTreasure(string treasureId);
        int GetItemCount(string itemId);
        bool HasKarmaFlag(string flag);
        int GetNpcAffinity(string npcId);
        float GetWorldMetric(WorldMetricType metric);
    }

    [Serializable]
    public struct LearnedTechniqueState
    {
        public string TechniqueId;
        public int MasteryLevel;
        public bool SealedByReincarnation;
    }

    /// <summary>
    /// Read-only state snapshot exposed to View and ConditionEvaluator.
    /// </summary>
    public sealed class GameStateSnapshot : IConditionContext
    {
        public string OriginId { get; internal set; }
        public string ConstitutionId { get; internal set; }
        public EraRealm CurrentEra { get; internal set; }
        public string CurrentNodeId { get; internal set; }
        public float LifespanRemainingYears { get; internal set; }
        public float DaoPurity { get; internal set; }
        public float Impurities { get; internal set; }
        public float SamsaraMastery { get; internal set; }
        public int ReincarnationCount { get; internal set; }

        public IReadOnlyDictionary<CultivationPathType, int> PathRealms => _pathRealms;
        public IReadOnlyDictionary<string, LearnedTechniqueState> Techniques => _techniques;
        public IReadOnlyCollection<string> OwnedTreasures => _ownedTreasures;
        public IReadOnlyDictionary<string, int> InventoryItems => _inventoryItems;
        public IReadOnlyCollection<string> KarmaFlags => _karmaFlags;
        public IReadOnlyDictionary<string, int> NpcAffinities => _npcAffinities;
        public IReadOnlyCollection<string> UnlockedAchievements => _unlockedAchievements;
        public IReadOnlyCollection<CultivationPathType> UnlockedPaths => _unlockedPaths;
        public CultivationPathType SelectedCultivationPath { get; internal set; } = CultivationPathType.LuanGu;
        public string EquippedWeaponId { get; internal set; } = string.Empty;
        public bool HasEquippedWeapon => !string.IsNullOrEmpty(EquippedWeaponId);
        public string ActiveConspiracyId { get; internal set; } = string.Empty;
        public WorldEventPhase ActiveConspiracyPhase { get; internal set; } = WorldEventPhase.Inactive;
        public string ConspiracyTargetZone { get; internal set; } = string.Empty;
        public string ConspiracyQuestGiverKey { get; internal set; } = string.Empty;
        public bool ConspiracyQuestAccepted { get; internal set; }
        public string ConspiracyOmenDescription { get; internal set; } = string.Empty;
        public float ConspiracyTimeRemaining { get; internal set; }

        internal readonly Dictionary<CultivationPathType, int> _pathRealms = new Dictionary<CultivationPathType, int>();
        internal readonly Dictionary<CultivationPathType, float> _pathExps = new Dictionary<CultivationPathType, float>();
        internal readonly HashSet<CultivationPathType> _unlockedPaths = new HashSet<CultivationPathType>();
        internal readonly Dictionary<string, LearnedTechniqueState> _techniques = new Dictionary<string, LearnedTechniqueState>();
        internal readonly HashSet<string> _ownedTreasures = new HashSet<string>();
        internal readonly Dictionary<string, int> _inventoryItems = new Dictionary<string, int>();
        internal readonly HashSet<string> _karmaFlags = new HashSet<string>();
        internal readonly Dictionary<string, int> _npcAffinities = new Dictionary<string, int>();
        internal readonly Dictionary<(EntityId, EntityId), int> _pairAffinities = new Dictionary<(EntityId, EntityId), int>();
        internal readonly HashSet<string> _unlockedAchievements = new HashSet<string>();
        internal readonly Dictionary<WorldMetricType, float> _worldMetrics = new Dictionary<WorldMetricType, float>
        {
            { WorldMetricType.VillageProsperity, 70f },
            { WorldMetricType.EvilNpcActivity, 25f },
            { WorldMetricType.IntelligentBeastTrust, 50f },
            { WorldMetricType.ForbiddenZoneAgitation, 20f },
            { WorldMetricType.BeastTidePressure, 15f },
            { WorldMetricType.VillageDefenseReadiness, 60f }
        };

        public int GetRealmLevel(CultivationPathType path) => _pathRealms.TryGetValue(path, out var lvl) ? lvl : 0;
        public float GetPathExp(CultivationPathType path) => _pathExps.TryGetValue(path, out var exp) ? exp : 0f;
        public bool IsPathUnlocked(CultivationPathType path) => _unlockedPaths.Count == 0 || _unlockedPaths.Contains(path);

        public int GetMaxRealmLevel()
        {
            int max = 0;
            foreach (var kv in _pathRealms)
            {
                if (kv.Value > max) max = kv.Value;
            }
            return max;
        }

        public bool HasCultivationPath(CultivationPathType path) => _pathRealms.TryGetValue(path, out var lvl) && lvl > 0;
        public bool HasTreasure(string treasureId) => !string.IsNullOrEmpty(treasureId) && _ownedTreasures.Contains(treasureId);
        public int GetItemCount(string itemId) => !string.IsNullOrEmpty(itemId) && _inventoryItems.TryGetValue(itemId, out var count) ? count : 0;
        public bool HasKarmaFlag(string flag) => !string.IsNullOrEmpty(flag) && _karmaFlags.Contains(flag);
        public int GetNpcAffinity(string npcId) => !string.IsNullOrEmpty(npcId) && _npcAffinities.TryGetValue(npcId, out var val) ? val : 0;

        public int GetPairAffinity(EntityId a, EntityId b) => _pairAffinities.TryGetValue((a, b), out var val) ? val : 0;

        public float GetWorldMetric(WorldMetricType metric) => _worldMetrics.TryGetValue(metric, out var val) ? val : 50f;
    }

    /// <summary>
    /// Single source of truth for runtime game state.
    /// </summary>
    public sealed class GameStateStore
    {
        private readonly GameStateSnapshot _state = new GameStateSnapshot();
        public GameStateSnapshot Snapshot => _state;

        public void SetIdentity(string originId, string constitutionId, EraRealm era, string nodeId, float lifespanYears)
        {
            _state.OriginId = originId;
            _state.ConstitutionId = constitutionId;
            _state.CurrentEra = era;
            _state.CurrentNodeId = nodeId;
            _state.LifespanRemainingYears = lifespanYears;
        }

        public void SetRealmLevel(CultivationPathType path, int level) => _state._pathRealms[path] = Math.Max(0, level);
        public void SetPathExp(CultivationPathType path, float exp) => _state._pathExps[path] = Math.Max(0f, exp);

        public static CultivationPathType GetEraNativePath(EraRealm era) => era switch
        {
            EraRealm.Beidou => CultivationPathType.MiJing,
            EraRealm.Kunlun => CultivationPathType.JinHua,
            _ => CultivationPathType.LuanGu
        };

        public void ResetUnlockedPathsToEra(EraRealm startingEra)
        {
            _state._unlockedPaths.Clear();
            var nativePath = GetEraNativePath(startingEra);
            _state._unlockedPaths.Add(nativePath);
            _state.SelectedCultivationPath = nativePath;
        }

        public bool UnlockCultivationPath(CultivationPathType path)
        {
            return _state._unlockedPaths.Add(path);
        }

        public bool SelectCultivationPath(CultivationPathType path)
        {
            if (!_state.IsPathUnlocked(path)) return false;
            _state.SelectedCultivationPath = path;
            return true;
        }

        public void EquipWeapon(string weaponId)
        {
            _state.EquippedWeaponId = weaponId ?? string.Empty;
        }
        public void SetDaoFoundation(float purity, float impurities)
        {
            _state.DaoPurity = Math.Max(0f, purity);
            _state.Impurities = Math.Max(0f, impurities);
        }

        public void SetSamsaraMastery(float mastery01) => _state.SamsaraMastery = Math.Clamp(mastery01, 0f, 1f);
        public void IncrementReincarnationCount() => _state.ReincarnationCount++;

        public void SetTechnique(string techniqueId, int masteryLevel, bool sealedByReincarnation)
        {
            if (string.IsNullOrEmpty(techniqueId)) return;
            _state._techniques[techniqueId] = new LearnedTechniqueState
            {
                TechniqueId = techniqueId,
                MasteryLevel = Math.Max(0, masteryLevel),
                SealedByReincarnation = sealedByReincarnation
            };
        }

        public void AddTreasure(string treasureId)
        {
            if (!string.IsNullOrEmpty(treasureId)) _state._ownedTreasures.Add(treasureId);
        }

        public void ClearTreasures() => _state._ownedTreasures.Clear();

        public void SetItemCount(string itemId, int count)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            if (count <= 0) _state._inventoryItems.Remove(itemId);
            else _state._inventoryItems[itemId] = count;
        }

        public void AddItemCount(string itemId, int delta)
        {
            if (string.IsNullOrEmpty(itemId) || delta == 0) return;
            SetItemCount(itemId, _state.GetItemCount(itemId) + delta);
        }

        public void AddKarmaFlag(string flag)
        {
            if (!string.IsNullOrEmpty(flag)) _state._karmaFlags.Add(flag);
        }

        public void SetNpcAffinity(string npcId, int affinity)
        {
            if (!string.IsNullOrEmpty(npcId)) _state._npcAffinities[npcId] = Math.Clamp(affinity, -100, 100);
        }

        public void SetPairAffinity(EntityId a, EntityId b, int affinity)
        {
            if (a.IsValid && b.IsValid && a != b)
            {
                _state._pairAffinities[(a, b)] = Math.Clamp(affinity, -100, 100);
            }
        }

        public void ModifyPairAffinity(EntityId a, EntityId b, int delta)
        {
            if (!a.IsValid || !b.IsValid || a == b) return;
            SetPairAffinity(a, b, _state.GetPairAffinity(a, b) + delta);
        }

        public float SetWorldMetric(WorldMetricType metric, float value)
        {
            float clamped = Math.Clamp(value, 0f, 100f);
            _state._worldMetrics[metric] = clamped;
            return clamped;
        }

        public float ModifyWorldMetric(WorldMetricType metric, float delta)
        {
            return SetWorldMetric(metric, _state.GetWorldMetric(metric) + delta);
        }

        public void SetActiveConspiracyState(
            string conspiracyId,
            WorldEventPhase phase,
            string targetZone,
            string questGiverKey,
            string omenDescription,
            float timeRemaining,
            bool questAccepted)
        {
            _state.ActiveConspiracyId = conspiracyId ?? string.Empty;
            _state.ActiveConspiracyPhase = phase;
            _state.ConspiracyTargetZone = targetZone ?? string.Empty;
            _state.ConspiracyQuestGiverKey = questGiverKey ?? string.Empty;
            _state.ConspiracyOmenDescription = omenDescription ?? string.Empty;
            _state.ConspiracyTimeRemaining = Math.Max(0f, timeRemaining);
            _state.ConspiracyQuestAccepted = questAccepted;
        }

        public bool UnlockAchievement(string achievementId)
        {
            return !string.IsNullOrEmpty(achievementId) && _state._unlockedAchievements.Add(achievementId);
        }

        public void ResetForNewRun(bool keepSamsaraInheritance)
        {
            _state.OriginId = string.Empty;
            _state._pathRealms.Clear();
            _state.DaoPurity = 100f;
            _state.Impurities = 0f;
            _state._inventoryItems.Clear();

            if (!keepSamsaraInheritance)
            {
                _state.ConstitutionId = string.Empty;
                _state.SamsaraMastery = 0f;
                _state.ReincarnationCount = 0;
                _state._techniques.Clear();
                _state._ownedTreasures.Clear();
                _state._karmaFlags.Clear();
                _state._npcAffinities.Clear();
            }
        }
    }
}
