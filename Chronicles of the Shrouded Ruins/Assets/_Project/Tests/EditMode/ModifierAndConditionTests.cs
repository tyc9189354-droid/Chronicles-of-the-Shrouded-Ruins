using System.Collections.Generic;
using NUnit.Framework;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using UnityEngine;

namespace ShroudedRuins.Tests.EditMode
{
    public class ModifierAndConditionTests
    {
        [Test]
        public void ModifierPipeline_EvaluatesFlatPercentAndDaoFoundation()
        {
            var mods = new List<StatModifier>
            {
                new StatModifier(StatType.AttackPower, ModifierOp.Flat, 20f, "treasure"),
                new StatModifier(StatType.AttackPower, ModifierOp.PercentAdd, 0.50f, "constitution"),
                new StatModifier(StatType.AttackPower, ModifierOp.PercentMult, 0.20f, "field")
            };

            // (100 + 20) * 1.5 * 1.2 = 216; with 100 purity & 0 impurities => factor 1.0 => 216
            float pureAtk = ModifierPipeline.EvaluateStat(100f, StatType.AttackPower, mods, daoPurity: 100f, impurities: 0f);
            Assert.AreEqual(216f, pureAtk, 0.01f);

            // With 120 purity & 0 impurities => factor 1.2 => 259.2
            float extremeAtk = ModifierPipeline.EvaluateStat(100f, StatType.AttackPower, mods, daoPurity: 120f, impurities: 0f);
            Assert.AreEqual(259.2f, extremeAtk, 0.01f);
        }

        [Test]
        public void ConditionEvaluator_HandlesSealedByReincarnationUnsealing()
        {
            var store = new GameStateStore();
            store.ResetForNewRun(keepSamsaraInheritance: false);

            var tech = ScriptableObject.CreateInstance<TechniqueSO>();
            tech.InitializeIdentity("tech_liudao", "六道輪迴拳");
            tech.ConfigureForTest(
                new TechniqueBaseParams { BaseDamage = 50f },
                new MasteryScalingConfig(),
                new ChargeConfig(),
                new ReincarnationAidCondition
                {
                    RequiresAidAfterReincarnation = true,
                    UnlockCondition = new ConditionDefinition
                    {
                        Type = ConditionType.All,
                        SubConditions = new List<ConditionDefinition>
                        {
                            new ConditionDefinition { Type = ConditionType.MinRealmLevel, TargetId = "MiJing", RequiredValue = 2 },
                            new ConditionDefinition { Type = ConditionType.HasTreasure, TargetId = "treasure_wanwu_ding" }
                        }
                    }
                });

            // Initially sealed
            Assert.IsFalse(ConditionEvaluator.CanUnsealTechnique(tech, store.Snapshot));

            // Meet only realm requirement -> still sealed
            store.SetRealmLevel(CultivationPathType.MiJing, 2);
            Assert.IsFalse(ConditionEvaluator.CanUnsealTechnique(tech, store.Snapshot));

            // Meet both realm and treasure -> unsealed
            store.AddTreasure("treasure_wanwu_ding");
            Assert.IsTrue(ConditionEvaluator.CanUnsealTechnique(tech, store.Snapshot));

            Object.DestroyImmediate(tech);
        }
    }
}
