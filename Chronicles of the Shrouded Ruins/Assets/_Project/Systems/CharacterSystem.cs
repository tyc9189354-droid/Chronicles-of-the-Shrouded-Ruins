using System;
using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;

namespace ShroudedRuins.Systems
{
    /// <summary>
    /// Manages random origin/constitution initialization, lifespan progression, and aggregated stats.
    /// </summary>
    public sealed class CharacterSystem
    {
        private readonly GameClock _clock;
        private readonly EventBus _eventBus;
        private readonly GameStateStore _stateStore;
        private readonly System.Random _rng;

        private OriginSO _activeOrigin;
        private ConstitutionSO _activeConstitution;
        private EntityId _playerId;
        private double _lastLifespanYearsChecked;
        private bool _lifespanExhausted;

        public CharacterSystem(GameClock clock, EventBus eventBus, GameStateStore stateStore, int? seed = null)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
            _rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
        }

        public void InitializeNewLife(
            EntityId playerId,
            IReadOnlyList<OriginSO> originPool,
            IReadOnlyList<ConstitutionSO> constitutionPool,
            ConstitutionSO inheritedConstitution = null)
        {
            if (originPool == null || originPool.Count == 0) throw new ArgumentException("Origin pool cannot be empty.");

            _playerId = playerId;
            _activeOrigin = originPool[_rng.Next(originPool.Count)];

            if (inheritedConstitution != null)
            {
                _activeConstitution = inheritedConstitution;
            }
            else if (constitutionPool != null && constitutionPool.Count > 0)
            {
                _activeConstitution = constitutionPool[_rng.Next(constitutionPool.Count)];
            }

            _lastLifespanYearsChecked = _clock.WorldLifespanElapsedYears;
            _lifespanExhausted = false;

            string originId = _activeOrigin != null ? _activeOrigin.Id : string.Empty;
            string constId = _activeConstitution != null ? _activeConstitution.Id : string.Empty;
            EraRealm era = _activeOrigin != null ? _activeOrigin.StartingEra : EraRealm.DaHuang;
            float lifespan = _activeOrigin != null ? _activeOrigin.BaseLifespanYears : 100f;

            _stateStore.SetIdentity(originId, constId, era, string.Empty, lifespan);
            _stateStore.ResetUnlockedPathsToEra(era);
        }

        public void TickLifespan()
        {
            if (_lifespanExhausted || !_playerId.IsValid) return;

            double currentElapsed = _clock.WorldLifespanElapsedYears;
            double deltaYears = currentElapsed - _lastLifespanYearsChecked;
            if (deltaYears <= 0d) return;

            _lastLifespanYearsChecked = currentElapsed;
            float remaining = Math.Max(0f, _stateStore.Snapshot.LifespanRemainingYears - (float)deltaYears);
            _stateStore.SetIdentity(
                _stateStore.Snapshot.OriginId,
                _stateStore.Snapshot.ConstitutionId,
                _stateStore.Snapshot.CurrentEra,
                _stateStore.Snapshot.CurrentNodeId,
                remaining);

            if (remaining <= 0f)
            {
                _lifespanExhausted = true;
                _eventBus.Publish(new EntityDefeatedEvent
                {
                    EntityId = _playerId,
                    KillerId = EntityId.Invalid
                });
            }
        }

        public float ComputeStat(float baseValue, StatType stat, IEnumerable<StatModifier> extraModifiers = null)
        {
            var allMods = new List<StatModifier>();
            if (_activeOrigin != null && _activeOrigin.BaseModifiers != null)
            {
                allMods.AddRange(_activeOrigin.BaseModifiers);
            }
            if (_activeConstitution != null && _activeConstitution.PassiveModifiers != null)
            {
                allMods.AddRange(_activeConstitution.PassiveModifiers);
            }
            if (extraModifiers != null)
            {
                allMods.AddRange(extraModifiers);
            }

            return ModifierPipeline.EvaluateStat(
                baseValue,
                stat,
                allMods,
                _stateStore.Snapshot.DaoPurity,
                _stateStore.Snapshot.Impurities);
        }
    }
}
