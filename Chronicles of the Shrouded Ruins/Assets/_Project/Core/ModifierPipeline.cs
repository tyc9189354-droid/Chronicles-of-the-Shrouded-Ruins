using System;
using System.Collections.Generic;
using ShroudedRuins.Data;

namespace ShroudedRuins.Core
{
    /// <summary>
    /// Unified stat calculation and universal center-distance damage falloff pipeline.
    /// </summary>
    public static class ModifierPipeline
    {
        public static float EvaluateStat(
            float baseValue,
            StatType stat,
            IEnumerable<StatModifier> modifiers,
            float daoPurity = 100f,
            float impurities = 0f)
        {
            float flat = 0f;
            float percentAdd = 0f;
            float percentMult = 1f;

            if (modifiers != null)
            {
                foreach (var mod in modifiers)
                {
                    if (mod.Stat != stat) continue;
                    switch (mod.Operation)
                    {
                        case ModifierOp.Flat:
                            flat += mod.Value;
                            break;
                        case ModifierOp.PercentAdd:
                            percentAdd += mod.Value;
                            break;
                        case ModifierOp.PercentMult:
                            percentMult *= (1f + mod.Value);
                            break;
                    }
                }
            }

            float raw = (baseValue + flat) * (1f + percentAdd) * percentMult;

            // Dao foundation purity/impurities slightly scales combat stats (AttackPower, MaxHealth, MaxQi).
            if (stat == StatType.AttackPower || stat == StatType.MaxHealth || stat == StatType.MaxQi)
            {
                float foundationFactor = Math.Clamp((daoPurity - impurities * 0.5f) / 100f, 0.25f, 2.0f);
                raw *= foundationFactor;
            }

            return Math.Max(0f, raw);
        }

        public static float ComputeRealmAttackPower(int realmLevel)
        {
            int lvl = Math.Max(0, realmLevel);
            return 10f + lvl * 18f + lvl * lvl * 2.5f;
        }

        public static float ComputeRealmDefense(int realmLevel)
        {
            int lvl = Math.Max(0, realmLevel);
            return 8f + lvl * 12f + lvl * lvl * 1.8f;
        }

        /// <summary>
        /// Computes final hit damage applying Universal Center-Distance Falloff for ALL attacks.
        /// </summary>
        public static float ComputeHitDamage(
            float baseDamage,
            float chargeDamageMultiplier,
            float centerDistanceRatio,
            TechniqueSO technique,
            float defenderDefense)
        {
            return ComputeHitDamage(
                baseDamage,
                chargeDamageMultiplier,
                centerDistanceRatio,
                technique,
                defenderDefense,
                attackerAttackPower: 0f,
                attackerRealmLevel: 0,
                defenderRealmLevel: 0,
                applyRealmSuppression: false);
        }

        /// <summary>
        /// Computes final hit damage with realm-scaled AttackPower, Defense, Realm-Gap Crushing, and Universal Center-Distance Falloff.
        /// </summary>
        public static float ComputeHitDamage(
            float baseDamage,
            float chargeDamageMultiplier,
            float centerDistanceRatio,
            TechniqueSO technique,
            float defenderDefense,
            float attackerAttackPower,
            int attackerRealmLevel,
            int defenderRealmLevel,
            bool applyRealmSuppression = true)
        {
            float falloff = TechniqueParamResolver.EvaluateCenterDistanceFalloff(technique, centerDistanceRatio);
            float effectiveBase = Math.Max(0f, baseDamage) + Math.Max(0f, attackerAttackPower);
            float grossDamage = effectiveBase * Math.Max(0.1f, chargeDamageMultiplier) * falloff;

            float realmMultiplier = 1f;
            if (applyRealmSuppression)
            {
                int realmDelta = attackerRealmLevel - defenderRealmLevel;
                if (realmDelta > 0)
                {
                    realmMultiplier = MathF.Pow(1.35f, Math.Min(realmDelta, 12));
                }
                else if (realmDelta < 0)
                {
                    realmMultiplier = Math.Max(0.05f, MathF.Pow(0.68f, Math.Min(-realmDelta, 12)));
                }
            }

            float mitigation = 100f / (100f + Math.Max(0f, defenderDefense));
            return Math.Max(1f, grossDamage * realmMultiplier * mitigation);
        }
    }
}
