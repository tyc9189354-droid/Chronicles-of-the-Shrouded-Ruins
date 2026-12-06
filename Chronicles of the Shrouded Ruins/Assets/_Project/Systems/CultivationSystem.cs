using System;
using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;

namespace ShroudedRuins.Systems
{
    /// <summary>
    /// Handles dual/triple cultivation (LuanGu, MiJing, JinHua), breakthrough modes,
    /// Dao foundation purity/impurities, and Samsara technique mastery.
    /// </summary>
    public sealed class CultivationSystem
    {
        private readonly EventBus _eventBus;
        private readonly GameStateStore _stateStore;
        private readonly Dictionary<CultivationPathType, float> _pathExp = new Dictionary<CultivationPathType, float>();
        private readonly System.Random _rng;

        public float MeditationDuration { get; set; } = 3.0f;
        public float InterruptPenaltyChance { get; set; } = 0.65f;
        public float InterruptExpLossRatio { get; set; } = 0.30f;
        public float MeditationDecayFactor { get; set; } = 0.75f;
        public float MinMeditationEfficiency { get; set; } = 0.15f;

        public bool IsMeditating { get; private set; }
        public int ConsecutiveMeditationCount { get; private set; }
        public float CurrentMeditationEfficiency => Math.Max(MinMeditationEfficiency, (float)Math.Pow(MeditationDecayFactor, ConsecutiveMeditationCount));

        private CultivationPathType _meditationPath;
        private float _meditationElapsed;
        private float _meditationReward;
        private float _meditationMult;

        public CultivationSystem(EventBus eventBus, GameStateStore stateStore, int? seed = null)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
            _rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
        }

        public float GetPathExp(CultivationPathType path) => _pathExp.TryGetValue(path, out var exp) ? exp : 0f;

        public bool StartMeditation(CultivationPathType path, float expReward = 140f, float constitutionMultiplier = 1f)
        {
            if (IsMeditating) return false;
            if (!_stateStore.Snapshot.IsPathUnlocked(path)) return false;
            IsMeditating = true;
            _meditationPath = path;
            _meditationElapsed = 0f;
            _meditationReward = expReward;
            _meditationMult = constitutionMultiplier;

            _eventBus.Publish(new MeditationStateChangedEvent
            {
                IsMeditating = true,
                Progress01 = 0f,
                Path = path
            });
            return true;
        }

        public bool TickMeditation(float dt)
        {
            if (!IsMeditating || dt <= 0f) return false;

            _meditationElapsed += dt;
            float progress = Math.Clamp(_meditationElapsed / Math.Max(0.1f, MeditationDuration), 0f, 1f);

            if (_meditationElapsed >= MeditationDuration)
            {
                IsMeditating = false;
                float efficiency = CurrentMeditationEfficiency;
                float effectiveReward = _meditationReward * efficiency;
                Cultivate(_meditationPath, effectiveReward, _meditationMult);
                ConsecutiveMeditationCount++;

                _eventBus.Publish(new MeditationStateChangedEvent
                {
                    IsMeditating = false,
                    Progress01 = 1f,
                    Path = _meditationPath
                });
                _eventBus.Publish(new MeditationCompletedEvent
                {
                    Path = _meditationPath,
                    ExpGained = effectiveReward,
                    EfficiencyRatio = efficiency,
                    ConsecutiveCount = ConsecutiveMeditationCount
                });
                return true;
            }

            _eventBus.Publish(new MeditationStateChangedEvent
            {
                IsMeditating = true,
                Progress01 = progress,
                Path = _meditationPath
            });
            return false;
        }

        public bool InterruptMeditation()
        {
            if (!IsMeditating) return false;
            IsMeditating = false;

            bool applyPenalty = _rng.NextDouble() < InterruptPenaltyChance;
            float expLost = 0f;

            if (applyPenalty)
            {
                float current = GetPathExp(_meditationPath);
                if (current > 0f)
                {
                    expLost = Math.Min(current, Math.Max(25f, current * InterruptExpLossRatio));
                    _pathExp[_meditationPath] = current - expLost;
                    _stateStore.SetPathExp(_meditationPath, _pathExp[_meditationPath]);
                }
                else
                {
                    applyPenalty = false;
                }
            }

            _eventBus.Publish(new MeditationStateChangedEvent
            {
                IsMeditating = false,
                Progress01 = 0f,
                Path = _meditationPath
            });
            _eventBus.Publish(new MeditationInterruptedEvent
            {
                Path = _meditationPath,
                PenaltyApplied = applyPenalty,
                ExpLost = expLost
            });
            return true;
        }

        public void Cultivate(CultivationPathType path, float expGain, float constitutionMultiplier = 1f)
        {
            if (expGain <= 0f) return;
            if (!_stateStore.Snapshot.IsPathUnlocked(path)) return;
            float purityFactor = Math.Clamp(_stateStore.Snapshot.DaoPurity / 100f, 0.5f, 1.5f);
            float totalGain = expGain * Math.Max(0.1f, constitutionMultiplier) * purityFactor;

            _pathExp.TryGetValue(path, out float current);
            _pathExp[path] = current + totalGain;
            _stateStore.SetPathExp(path, _pathExp[path]);
        }

        public void TrainSamsaraTechnique(float progressDelta01)
        {
            if (progressDelta01 <= 0f) return;
            float next = Math.Clamp(_stateStore.Snapshot.SamsaraMastery + progressDelta01, 0f, 1f);
            _stateStore.SetSamsaraMastery(next);
        }

        public bool CanAttemptBreakthrough(CultivationPathSO pathConfig, out int nextRealmLevel, out RealmTierConfig nextTier)
        {
            nextRealmLevel = 0;
            nextTier = default;
            if (pathConfig == null || pathConfig.Tiers == null) return false;

            int currentLevel = _stateStore.Snapshot.GetRealmLevel(pathConfig.PathType);
            if (currentLevel >= pathConfig.Tiers.Count) return false;

            nextTier = pathConfig.Tiers[currentLevel];
            nextRealmLevel = currentLevel + 1;
            return GetPathExp(pathConfig.PathType) >= nextTier.RequiredCultivationExp;
        }

        public void ResetMeditationDiminishingReturns()
        {
            ConsecutiveMeditationCount = 0;
        }

        /// <summary>
        /// Grants cultivation exp when fighting a higher-realm foe, proportional to combat completion (0..1).
        /// </summary>
        public float GrantHigherRealmCombatExp(
            CultivationPathType path,
            int enemyRealmLevel,
            float completionRatio01,
            float baseExpPerRealmGap = 180f,
            float constitutionMultiplier = 1f)
        {
            int playerRealm = _stateStore.Snapshot.GetRealmLevel(path);
            if (!_stateStore.Snapshot.IsPathUnlocked(path)) return 0f;
            if (enemyRealmLevel <= playerRealm || completionRatio01 <= 0f) return 0f;

            int realmGap = enemyRealmLevel - playerRealm;
            float clampedRatio = Math.Clamp(completionRatio01, 0f, 1f);
            float expGain = baseExpPerRealmGap * realmGap * clampedRatio;

            Cultivate(path, expGain, constitutionMultiplier);

            // Real combat against strong foes restores meditation insight
            if (clampedRatio >= 0.25f)
            {
                ConsecutiveMeditationCount = Math.Max(0, ConsecutiveMeditationCount - 1);
            }

            _eventBus.Publish(new CombatCultivationGainedEvent
            {
                Path = path,
                ExpGained = expGain,
                EnemyRealmLevel = enemyRealmLevel,
                PlayerRealmLevel = playerRealm,
                CompletionRatio = clampedRatio
            });
            return expGain;
        }

        public void CompleteBreakthrough(CultivationPathSO pathConfig, BreakthroughMode mode)
        {
            if (pathConfig == null) return;
            if (!CanAttemptBreakthrough(pathConfig, out int nextLevel, out var tier)) return;

            _pathExp[pathConfig.PathType] = Math.Max(0f, GetPathExp(pathConfig.PathType) - tier.RequiredCultivationExp);
            _stateStore.SetPathExp(pathConfig.PathType, _pathExp[pathConfig.PathType]);
            _stateStore.SetRealmLevel(pathConfig.PathType, nextLevel);
            ConsecutiveMeditationCount = 0;

            float purity = _stateStore.Snapshot.DaoPurity;
            float impurities = _stateStore.Snapshot.Impurities;

            switch (mode)
            {
                case BreakthroughMode.Steady:
                    purity += 2f;
                    break;
                case BreakthroughMode.ExtremeRealm:
                    purity += 12f;
                    break;
                case BreakthroughMode.ExternalForce:
                    purity = Math.Max(20f, purity - 8f);
                    impurities += 15f;
                    break;
            }

            _stateStore.SetDaoFoundation(purity, impurities);

            // Extend lifespan upon realm breakthrough
            _stateStore.SetIdentity(
                _stateStore.Snapshot.OriginId,
                _stateStore.Snapshot.ConstitutionId,
                _stateStore.Snapshot.CurrentEra,
                _stateStore.Snapshot.CurrentNodeId,
                _stateStore.Snapshot.LifespanRemainingYears + tier.LifespanBonusYears);

            _eventBus.Publish(new CultivationBreakthroughEvent
            {
                Path = pathConfig.PathType,
                NewRealmLevel = nextLevel,
                Mode = mode,
                DaoPurity = purity,
                Impurities = impurities
            });
        }

        public void ResetCultivationForReincarnation()
        {
            IsMeditating = false;
            ConsecutiveMeditationCount = 0;
            _pathExp.Clear();
        }
    }
}
