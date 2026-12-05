using System;
using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Systems
{
    /// <summary>
    /// Hardcore Samsara (Reincarnation) system:
    /// - Death with SamsaraMastery < 1.0 => Soul dissipates (no inheritance).
    /// - Death with SamsaraMastery >= 1.0 => Reincarnates keeping Constitution, Karma, 1..3 Treasures,
    ///   and all Techniques (marking aid-dependent ones as SealedByReincarnation), resetting Origin & Realms.
    /// </summary>
    public sealed class SamsaraSystem : IDisposable
    {
        private readonly EventBus _eventBus;
        private readonly GameStateStore _stateStore;
        private readonly SaveSystem _saveSystem;
        private readonly System.Random _rng;

        private EntityId _playerId;
        private IReadOnlyDictionary<string, TechniqueSO> _techniqueCatalog;
        private IReadOnlyDictionary<string, TreasureSO> _treasureCatalog;

        public SamsaraSystem(
            EventBus eventBus,
            GameStateStore stateStore,
            SaveSystem saveSystem,
            IReadOnlyDictionary<string, TechniqueSO> techniqueCatalog = null,
            IReadOnlyDictionary<string, TreasureSO> treasureCatalog = null,
            int? seed = null)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
            _saveSystem = saveSystem ?? throw new ArgumentNullException(nameof(saveSystem));
            _techniqueCatalog = techniqueCatalog;
            _treasureCatalog = treasureCatalog;
            _rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();

            _eventBus.Subscribe<EntityDefeatedEvent>(OnEntityDefeated);
        }

        public void Dispose()
        {
            _eventBus.Unsubscribe<EntityDefeatedEvent>(OnEntityDefeated);
        }

        public void SetPlayerId(EntityId playerId) => _playerId = playerId;

        public void SetCatalogs(
            IReadOnlyDictionary<string, TechniqueSO> techniqueCatalog,
            IReadOnlyDictionary<string, TreasureSO> treasureCatalog)
        {
            _techniqueCatalog = techniqueCatalog;
            _treasureCatalog = treasureCatalog;
        }

        public void RefreshSealedTechniques()
        {
            if (_techniqueCatalog == null) return;

            var snapshot = _stateStore.Snapshot;
            var toUnseal = new List<LearnedTechniqueState>();

            foreach (var kv in snapshot.Techniques)
            {
                if (!kv.Value.SealedByReincarnation) continue;
                if (_techniqueCatalog.TryGetValue(kv.Key, out var techSO)
                    && ConditionEvaluator.CanUnsealTechnique(techSO, snapshot))
                {
                    toUnseal.Add(kv.Value);
                }
            }

            for (int i = 0; i < toUnseal.Count; i++)
            {
                var item = toUnseal[i];
                _stateStore.SetTechnique(item.TechniqueId, item.MasteryLevel, sealedByReincarnation: false);
                _eventBus.Publish(new TechniqueUnsealedEvent { TechniqueId = item.TechniqueId });
            }
        }

        private void OnEntityDefeated(EntityDefeatedEvent evt)
        {
            if (!_playerId.IsValid || evt.EntityId != _playerId) return;
            ProcessPlayerDeath();
        }

        public void ProcessPlayerDeath()
        {
            var snapshot = _stateStore.Snapshot;
            if (snapshot.SamsaraMastery < 1f)
            {
                int count = snapshot.ReincarnationCount;
                _saveSystem.DeleteRun();
                _stateStore.ResetForNewRun(keepSamsaraInheritance: false);
                _eventBus.Publish(new SoulDissipatedEvent { ReincarnationCount = count });
                return;
            }

            // Hardcore Reincarnation
            _saveSystem.SetSamsaraPending(true);

            // 1. Filter & pick 1..3 random inheritable treasures
            var eligibleTreasures = new List<string>();
            foreach (string tId in snapshot.OwnedTreasures)
            {
                if (_treasureCatalog == null || !_treasureCatalog.TryGetValue(tId, out var tSo) || tSo.CanBeInheritedInSamsara)
                {
                    eligibleTreasures.Add(tId);
                }
            }

            var inheritedTreasures = new List<string>();
            if (eligibleTreasures.Count > 0)
            {
                int targetCount = Math.Min(eligibleTreasures.Count, _rng.Next(1, 4));
                for (int i = 0; i < targetCount; i++)
                {
                    int idx = _rng.Next(eligibleTreasures.Count);
                    inheritedTreasures.Add(eligibleTreasures[idx]);
                    eligibleTreasures.RemoveAt(idx);
                }
            }

            // 2. Mark aid-dependent techniques as SealedByReincarnation
            var updatedTechniques = new List<LearnedTechniqueState>();
            int sealedCount = 0;
            foreach (var kv in snapshot.Techniques)
            {
                bool shouldSeal = false;
                if (_techniqueCatalog != null && _techniqueCatalog.TryGetValue(kv.Key, out var techSO))
                {
                    shouldSeal = techSO.ReincarnationAid != null && techSO.ReincarnationAid.RequiresAidAfterReincarnation;
                }
                if (shouldSeal) sealedCount++;

                updatedTechniques.Add(new LearnedTechniqueState
                {
                    TechniqueId = kv.Value.TechniqueId,
                    MasteryLevel = kv.Value.MasteryLevel,
                    SealedByReincarnation = shouldSeal
                });
            }

            // 3. Reset current run (keeps Constitution, Karma, Techniques) and apply filtered treasures
            _stateStore.ResetForNewRun(keepSamsaraInheritance: true);
            _stateStore.IncrementReincarnationCount();
            _stateStore.ClearTreasures();
            for (int i = 0; i < inheritedTreasures.Count; i++)
            {
                _stateStore.AddTreasure(inheritedTreasures[i]);
            }
            for (int i = 0; i < updatedTechniques.Count; i++)
            {
                var t = updatedTechniques[i];
                _stateStore.SetTechnique(t.TechniqueId, t.MasteryLevel, t.SealedByReincarnation);
            }

            // 4. Persist SamsaraSave with SamsaraPending = false and clear old RunSave
            var samsaraData = new SamsaraSaveData
            {
                SamsaraPending = false,
                ReincarnationCount = _stateStore.Snapshot.ReincarnationCount,
                InheritedConstitutionId = _stateStore.Snapshot.ConstitutionId,
                InheritedTreasureIds = inheritedTreasures,
                InheritedTechniques = updatedTechniques,
                KarmaFlags = new List<string>(_stateStore.Snapshot.KarmaFlags)
            };
            foreach (var kv in _stateStore.Snapshot.NpcAffinities)
            {
                samsaraData.NpcAffinities.Add(new NpcAffinityEntry { NpcId = kv.Key, Affinity = kv.Value });
            }

            _saveSystem.SaveSamsara(samsaraData);
            _saveSystem.DeleteRun();

            _eventBus.Publish(new OnSamsaraResetEvent
            {
                NewReincarnationCount = _stateStore.Snapshot.ReincarnationCount,
                InheritedConstitutionId = _stateStore.Snapshot.ConstitutionId,
                InheritedTreasureCount = inheritedTreasures.Count,
                SealedTechniqueCount = sealedCount
            });
        }
    }
}
