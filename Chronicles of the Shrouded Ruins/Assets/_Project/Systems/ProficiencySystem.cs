using System;
using System.Collections.Generic;
using ShroudedRuins.Core;

namespace ShroudedRuins.Systems
{
    /// <summary>
    /// Tracks technique mastery/proficiency and publishes level-up events.
    /// Does not reference other Systems directly.
    /// </summary>
    public sealed class ProficiencySystem : IDisposable
    {
        private readonly GameStateStore _stateStore;
        private readonly EventBus _eventBus;
        private readonly Dictionary<string, int> _usageCounts = new Dictionary<string, int>();
        private readonly int _usesPerLevel;

        public ProficiencySystem(GameStateStore stateStore, EventBus eventBus, int usesPerLevel = 3)
        {
            _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _usesPerLevel = Math.Max(1, usesPerLevel);

            _eventBus.Subscribe<HitResolvedEvent>(OnHitResolved);
        }

        public void Dispose()
        {
            _eventBus.Unsubscribe<HitResolvedEvent>(OnHitResolved);
        }

        public void RecordPractice(string techniqueId, int points = 1)
        {
            if (string.IsNullOrEmpty(techniqueId) || points <= 0) return;

            _usageCounts.TryGetValue(techniqueId, out int current);
            current += points;
            _usageCounts[techniqueId] = current;

            int newLevel = current / _usesPerLevel;
            var techniques = _stateStore.Snapshot.Techniques;
            int prevLevel = techniques.TryGetValue(techniqueId, out var existing) ? existing.MasteryLevel : 0;
            bool sealedFlag = existing.SealedByReincarnation;

            if (newLevel > prevLevel)
            {
                _stateStore.SetTechnique(techniqueId, newLevel, sealedFlag);
                _eventBus.Publish(new ProficiencyGainedEvent
                {
                    TechniqueId = techniqueId,
                    NewMasteryLevel = newLevel
                });
            }
        }

        private void OnHitResolved(HitResolvedEvent evt)
        {
            if (!string.IsNullOrEmpty(evt.TechniqueId))
            {
                RecordPractice(evt.TechniqueId, 1);
            }
        }
    }
}
