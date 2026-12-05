using System;
using ShroudedRuins.Data;
using UnityEngine;

namespace ShroudedRuins.Core
{
    public struct ResolvedTechniqueStats
    {
        public float Windup;
        public float ActiveWindow;
        public float Recovery;
        public float QiCost;
        public float Cooldown;
        public Vector3 HitboxSize;
        public float DamageMultiplier;
        public bool IsOvercharged;
        public float OverchargeOffsetRadius;
        public DamageNature DamageNature;
    }

    /// <summary>
    /// Stateless calculator resolving TechniqueSO + Realm + Mastery + ChargeTime into runtime stats.
    /// </summary>
    public static class TechniqueParamResolver
    {
        public static ResolvedTechniqueStats Resolve(
            TechniqueSO technique,
            int realmTier,
            int masteryLevel,
            float chargeDuration = 0f)
        {
            if (technique == null)
            {
                throw new ArgumentNullException(nameof(technique));
            }

            var b = technique.BaseParams;
            var m = technique.MasteryScaling;
            var c = technique.Charge;

            int safeRealm = Math.Max(0, realmTier);
            int safeMastery = Math.Max(0, masteryLevel);

            float realmReduction = safeRealm * m.RealmReductionPerTier;

            float windup = Math.Max(m.MinWindup, b.BaseWindup - safeMastery * m.WindupReductionPerLevel - realmReduction);
            float recovery = Math.Max(m.MinRecovery, b.BaseRecovery - safeMastery * m.RecoveryReductionPerLevel - realmReduction);
            float baseQiCost = Math.Max(m.MinQiCost, b.BaseQiCost - safeMastery * m.QiCostReductionPerLevel);
            float cooldown = Math.Max(m.MinCooldown, b.BaseCooldown - safeMastery * m.CooldownReductionPerLevel - realmReduction);

            float activeWindow = b.BaseActiveWindow;
            Vector3 hitboxSize = b.BaseHitboxSize;
            float qiCost = baseQiCost;
            float damageMultiplier = 1f;
            bool isOvercharged = false;
            float overchargeOffsetRadius = 0f;

            if (c.SupportsCharge && chargeDuration > 0f)
            {
                float clampedCharge = Math.Min(chargeDuration, Math.Max(0f, c.MaxChargeDuration));

                activeWindow += clampedCharge * c.ActiveWindowBonusPerSec;
                float scaleFactor = 1f + clampedCharge * c.HitboxScaleBonusPerSec;
                hitboxSize = b.BaseHitboxSize * scaleFactor;
                qiCost += clampedCharge * c.QiCostBonusPerSec;
                damageMultiplier += clampedCharge * c.DamageMultiplierPerSec;

                if (c.OverchargeThreshold > 0f && chargeDuration > c.OverchargeThreshold)
                {
                    isOvercharged = true;
                    float overTime = Math.Max(0f, clampedCharge - c.OverchargeThreshold);
                    overchargeOffsetRadius = c.OverchargeOffsetBaseRadius + overTime * c.OverchargeOffsetRadiusPerSec;
                }
            }

            return new ResolvedTechniqueStats
            {
                Windup = windup,
                ActiveWindow = activeWindow,
                Recovery = recovery,
                QiCost = qiCost,
                Cooldown = cooldown,
                HitboxSize = hitboxSize,
                DamageMultiplier = damageMultiplier,
                IsOvercharged = isOvercharged,
                OverchargeOffsetRadius = overchargeOffsetRadius,
                DamageNature = b.DamageNature
            };
        }

        /// <summary>
        /// Evaluates damage falloff based on normalized distance from Hitbox center [0..1].
        /// 0 = exact center (1.0x), 1 = outer edge (CenterDistanceMinMultiplier).
        /// </summary>
        public static float EvaluateCenterDistanceFalloff(TechniqueSO technique, float normalizedDistanceFromCenter)
        {
            float clampedDist = Math.Clamp(normalizedDistanceFromCenter, 0f, 1f);
            if (technique == null)
            {
                return 1f - clampedDist * 0.75f;
            }

            var charge = technique.Charge;
            float minMult = Math.Clamp(charge.CenterDistanceMinMultiplier, 0.05f, 1f);

            if (charge.CenterDistanceFalloffCurve != null && charge.CenterDistanceFalloffCurve.length > 0)
            {
                float evaluated = charge.CenterDistanceFalloffCurve.Evaluate(clampedDist);
                return Math.Clamp(evaluated, minMult, 1f);
            }

            return Mathf.Lerp(1f, minMult, clampedDist);
        }
    }
}
