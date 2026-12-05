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
            float falloff = TechniqueParamResolver.EvaluateCenterDistanceFalloff(technique, centerDistanceRatio);
            float grossDamage = Math.Max(0f, baseDamage) * Math.Max(0.1f, chargeDamageMultiplier) * falloff;
            float mitigation = 100f / (100f + Math.Max(0f, defenderDefense));
            return Math.Max(1f, grossDamage * mitigation);
        }
    }
}
