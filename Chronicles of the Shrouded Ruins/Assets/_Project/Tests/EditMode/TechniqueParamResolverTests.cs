using NUnit.Framework;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using UnityEngine;

namespace ShroudedRuins.Tests.EditMode
{
    public class TechniqueParamResolverTests
    {
        private TechniqueSO CreateTestTechnique()
        {
            var so = ScriptableObject.CreateInstance<TechniqueSO>();
            so.InitializeIdentity("tech_test_kunpeng", "鯤鵬寶術");
            so.ConfigureForTest(
                new TechniqueBaseParams
                {
                    BaseDamage = 100f,
                    BaseWindup = 0.50f,
                    BaseActiveWindow = 0.20f,
                    BaseRecovery = 0.60f,
                    BaseQiCost = 30f,
                    BaseCooldown = 2.0f,
                    BaseHitboxSize = new Vector3(2f, 2f, 2f),
                    DamageNature = DamageNature.DirectHit
                },
                new MasteryScalingConfig
                {
                    WindupReductionPerLevel = 0.01f,
                    RecoveryReductionPerLevel = 0.01f,
                    QiCostReductionPerLevel = 0.5f,
                    CooldownReductionPerLevel = 0.05f,
                    RealmReductionPerTier = 0.02f,
                    MinWindup = 0.10f,
                    MinRecovery = 0.15f,
                    MinQiCost = 5f,
                    MinCooldown = 0.40f
                },
                new ChargeConfig
                {
                    SupportsCharge = true,
                    MaxChargeDuration = 3.0f,
                    OverchargeThreshold = 2.0f,
                    ActiveWindowBonusPerSec = 0.10f,
                    HitboxScaleBonusPerSec = 0.50f,
                    QiCostBonusPerSec = 10f,
                    DamageMultiplierPerSec = 0.50f,
                    OverchargeOffsetBaseRadius = 1.0f,
                    OverchargeOffsetRadiusPerSec = 1.5f,
                    CenterDistanceMinMultiplier = 0.25f,
                    CenterDistanceFalloffCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.25f)
                });
            return so;
        }

        [Test]
        public void MasteryAndRealm_ReduceParams_AndRespectFloors()
        {
            var tech = CreateTestTechnique();

            var novice = TechniqueParamResolver.Resolve(tech, realmTier: 0, masteryLevel: 0, chargeDuration: 0f);
            var adept = TechniqueParamResolver.Resolve(tech, realmTier: 2, masteryLevel: 10, chargeDuration: 0f);
            var grandmaster = TechniqueParamResolver.Resolve(tech, realmTier: 20, masteryLevel: 200, chargeDuration: 0f);

            Assert.Less(adept.Windup, novice.Windup);
            Assert.Less(adept.Recovery, novice.Recovery);
            Assert.Less(adept.QiCost, novice.QiCost);
            Assert.Less(adept.Cooldown, novice.Cooldown);

            Assert.AreEqual(0.10f, grandmaster.Windup, 0.0001f);
            Assert.AreEqual(0.15f, grandmaster.Recovery, 0.0001f);
            Assert.AreEqual(5f, grandmaster.QiCost, 0.0001f);
            Assert.AreEqual(0.40f, grandmaster.Cooldown, 0.0001f);

            Object.DestroyImmediate(tech);
        }

        [Test]
        public void Charge_IncreasesHitboxAndWindow_AndTriggersOverchargeAboveThreshold()
        {
            var tech = CreateTestTechnique();

            var normalCharge = TechniqueParamResolver.Resolve(tech, realmTier: 0, masteryLevel: 0, chargeDuration: 1.5f);
            Assert.IsFalse(normalCharge.IsOvercharged);
            Assert.AreEqual(0f, normalCharge.OverchargeOffsetRadius, 0.0001f);
            Assert.Greater(normalCharge.ActiveWindow, 0.20f);
            Assert.Greater(normalCharge.HitboxSize.x, 2f);
            Assert.Greater(normalCharge.QiCost, 30f);

            var overcharged = TechniqueParamResolver.Resolve(tech, realmTier: 0, masteryLevel: 0, chargeDuration: 2.6f);
            Assert.IsTrue(overcharged.IsOvercharged);
            Assert.AreEqual(1.0f + 0.6f * 1.5f, overcharged.OverchargeOffsetRadius, 0.0001f);

            Object.DestroyImmediate(tech);
        }

        [Test]
        public void CenterDistanceFalloff_AppliesToAllAttacks()
        {
            var tech = CreateTestTechnique();

            float centerDmg = ModifierPipeline.ComputeHitDamage(100f, 1f, 0f, tech, defenderDefense: 0f);
            float midDmg = ModifierPipeline.ComputeHitDamage(100f, 1f, 0.5f, tech, defenderDefense: 0f);
            float edgeDmg = ModifierPipeline.ComputeHitDamage(100f, 1f, 1.0f, tech, defenderDefense: 0f);

            Assert.AreEqual(100f, centerDmg, 0.01f);
            Assert.Greater(centerDmg, midDmg);
            Assert.Greater(midDmg, edgeDmg);
            Assert.AreEqual(25f, edgeDmg, 0.01f);

            Object.DestroyImmediate(tech);
        }
    }
}
