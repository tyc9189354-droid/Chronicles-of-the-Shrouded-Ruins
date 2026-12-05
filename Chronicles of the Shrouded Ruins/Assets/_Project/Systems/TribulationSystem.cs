using System;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Systems
{
    /// <summary>
    /// Pure C# 3D Tribulation lightning sequence generator & wave scheduler.
    /// </summary>
    public sealed class TribulationSystem : IDisposable
    {
        private readonly GameClock _clock;
        private readonly EventBus _eventBus;
        private readonly System.Random _rng;

        private EntityId _playerId;
        private bool _isActive;
        private CultivationPathType _path;
        private int _targetRealmLevel;
        private BreakthroughMode _mode;
        private int _totalWaves;
        private int _currentWave;
        private float _waveTimer;
        private float _waveInterval = 1.6f;
        private float _warningDuration = 1.1f;
        private float _strikeRadius = 2.6f;
        private float _strikeDamage = 35f;

        public bool IsTribulationActive => _isActive;

        public TribulationSystem(GameClock clock, EventBus eventBus, int? seed = null)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();

            _eventBus.Subscribe<EntityDefeatedEvent>(OnEntityDefeated);
        }

        public void Dispose()
        {
            _eventBus.Unsubscribe<EntityDefeatedEvent>(OnEntityDefeated);
        }

        public void BeginTribulation(
            EntityId playerId,
            CultivationPathType path,
            int targetRealmLevel,
            BreakthroughMode mode,
            int baseWaves = 3,
            float baseDamageMultiplier = 1f)
        {
            if (_isActive || !playerId.IsValid) return;

            _playerId = playerId;
            _path = path;
            _targetRealmLevel = targetRealmLevel;
            _mode = mode;

            int waves = Math.Max(1, baseWaves);
            float dmgMult = Math.Max(0.5f, baseDamageMultiplier);

            if (mode == BreakthroughMode.ExtremeRealm)
            {
                waves += 2;
                dmgMult *= 1.35f;
            }
            else if (mode == BreakthroughMode.ExternalForce)
            {
                waves = Math.Max(1, waves - 1);
            }

            _totalWaves = waves;
            _currentWave = 0;
            _strikeDamage = 35f * dmgMult;
            _waveTimer = 0.4f;
            _isActive = true;

            _eventBus.Publish(new TribulationStartedEvent
            {
                Path = path,
                TargetRealmLevel = targetRealmLevel,
                TotalWaves = _totalWaves,
                DamageMultiplier = dmgMult
            });
        }

        public void Tick(Vector3 playerPosition)
        {
            if (!_isActive) return;

            float dt = _clock.CombatDeltaTime;
            if (dt <= 0f) return;

            _waveTimer -= dt;
            if (_waveTimer > 0f) return;

            if (_currentWave < _totalWaves)
            {
                SpawnWaveStrikes(_currentWave, playerPosition);
                _currentWave++;
                _waveTimer = _currentWave < _totalWaves ? _waveInterval : _warningDuration + 0.35f;
            }
            else
            {
                _isActive = false;
                _eventBus.Publish(new TribulationCompletedEvent
                {
                    Succeeded = true,
                    Path = _path,
                    TargetRealmLevel = _targetRealmLevel,
                    Mode = _mode
                });
            }
        }

        private void SpawnWaveStrikes(int waveIndex, Vector3 playerPosition)
        {
            // Primary strike near player to force active 3D dodging
            float angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float offsetDist = (float)(_rng.NextDouble() * 1.2);
            Vector3 strikePos = playerPosition + new Vector3(Mathf.Cos(angle) * offsetDist, 0f, Mathf.Sin(angle) * offsetDist);

            _eventBus.Publish(new TribulationLightningTelegraphEvent
            {
                WaveIndex = waveIndex,
                StrikePosition = strikePos,
                Radius = _strikeRadius,
                WarningDuration = _warningDuration,
                Damage = _strikeDamage
            });

            if (_mode == BreakthroughMode.ExtremeRealm)
            {
                float angle2 = angle + (float)Math.PI * 0.75f;
                Vector3 strikePos2 = playerPosition + new Vector3(Mathf.Cos(angle2) * 3.5f, 0f, Mathf.Sin(angle2) * 3.5f);
                _eventBus.Publish(new TribulationLightningTelegraphEvent
                {
                    WaveIndex = waveIndex,
                    StrikePosition = strikePos2,
                    Radius = _strikeRadius * 0.85f,
                    WarningDuration = _warningDuration,
                    Damage = _strikeDamage * 0.85f
                });
            }
        }

        private void OnEntityDefeated(EntityDefeatedEvent evt)
        {
            if (!_isActive || evt.EntityId != _playerId) return;

            _isActive = false;
            _eventBus.Publish(new TribulationCompletedEvent
            {
                Succeeded = false,
                Path = _path,
                TargetRealmLevel = _targetRealmLevel,
                Mode = _mode
            });
        }
    }
}
