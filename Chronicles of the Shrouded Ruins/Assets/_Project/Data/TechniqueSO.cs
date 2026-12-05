using System;
using UnityEngine;

namespace ShroudedRuins.Data
{
    [Serializable]
    public struct TechniqueBaseParams
    {
        public float BaseDamage;
        public float BaseWindup;
        public float BaseActiveWindow;
        public float BaseRecovery;
        public float BaseQiCost;
        public float BaseCooldown;
        public Vector3 BaseHitboxSize;
        public DamageNature DamageNature;
        public bool IsFormationField;
    }

    [Serializable]
    public struct MasteryScalingConfig
    {
        [Tooltip("Reduction per mastery level (0..100)")]
        public float WindupReductionPerLevel;
        public float RecoveryReductionPerLevel;
        public float QiCostReductionPerLevel;
        public float CooldownReductionPerLevel;

        [Tooltip("Additional reduction per realm tier")]
        public float RealmReductionPerTier;

        [Tooltip("Minimum floors")]
        public float MinWindup;
        public float MinRecovery;
        public float MinQiCost;
        public float MinCooldown;
    }

    [Serializable]
    public struct ChargeConfig
    {
        public bool SupportsCharge;
        public float MaxChargeDuration;
        [Tooltip("Exceeding this threshold triggers overcharge inaccuracy")]
        public float OverchargeThreshold;

        [Tooltip("Growth per second of charge")]
        public float ActiveWindowBonusPerSec;
        public float HitboxScaleBonusPerSec;
        public float QiCostBonusPerSec;
        public float DamageMultiplierPerSec;

        [Tooltip("Random offset radius when overcharged")]
        public float OverchargeOffsetBaseRadius;
        public float OverchargeOffsetRadiusPerSec;

        [Range(0.05f, 1f)]
        [Tooltip("Minimum damage multiplier at the outer edge of the hitbox (center = 1.0)")]
        public float CenterDistanceMinMultiplier;
        public AnimationCurve CenterDistanceFalloffCurve;
    }

    [Serializable]
    public class ReincarnationAidCondition
    {
        public bool RequiresAidAfterReincarnation;
        public ConditionDefinition UnlockCondition = new ConditionDefinition();
    }

    [CreateAssetMenu(fileName = "Technique_", menuName = "ShroudedRuins/Data/Technique")]
    public class TechniqueSO : IdentifiableSO
    {
        [SerializeField] private TechniqueBaseParams baseParams = new TechniqueBaseParams
        {
            BaseDamage = 20f,
            BaseWindup = 0.35f,
            BaseActiveWindow = 0.2f,
            BaseRecovery = 0.4f,
            BaseQiCost = 15f,
            BaseCooldown = 1.2f,
            BaseHitboxSize = new Vector3(1.5f, 1.5f, 2f),
            DamageNature = DamageNature.DirectHit
        };

        [SerializeField] private MasteryScalingConfig masteryScaling = new MasteryScalingConfig
        {
            WindupReductionPerLevel = 0.002f,
            RecoveryReductionPerLevel = 0.0025f,
            QiCostReductionPerLevel = 0.08f,
            CooldownReductionPerLevel = 0.006f,
            RealmReductionPerTier = 0.01f,
            MinWindup = 0.08f,
            MinRecovery = 0.10f,
            MinQiCost = 2f,
            MinCooldown = 0.25f
        };

        [SerializeField] private ChargeConfig chargeConfig = new ChargeConfig
        {
            SupportsCharge = true,
            MaxChargeDuration = 3.0f,
            OverchargeThreshold = 2.0f,
            ActiveWindowBonusPerSec = 0.1f,
            HitboxScaleBonusPerSec = 0.35f,
            QiCostBonusPerSec = 10f,
            DamageMultiplierPerSec = 0.4f,
            OverchargeOffsetBaseRadius = 0.8f,
            OverchargeOffsetRadiusPerSec = 1.2f,
            CenterDistanceMinMultiplier = 0.25f,
            CenterDistanceFalloffCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.25f)
        };

        [SerializeField] private ReincarnationAidCondition reincarnationAid = new ReincarnationAidCondition();

        public TechniqueBaseParams BaseParams => baseParams;
        public MasteryScalingConfig MasteryScaling => masteryScaling;
        public ChargeConfig Charge => chargeConfig;
        public ReincarnationAidCondition ReincarnationAid => reincarnationAid;

        /// <summary>
        /// Helper for unit tests and programmatic configuration.
        /// </summary>
        public void ConfigureForTest(
            TechniqueBaseParams @base,
            MasteryScalingConfig mastery,
            ChargeConfig charge,
            ReincarnationAidCondition aid = null)
        {
            baseParams = @base;
            masteryScaling = mastery;
            chargeConfig = charge;
            reincarnationAid = aid ?? new ReincarnationAidCondition();
        }
    }
}
