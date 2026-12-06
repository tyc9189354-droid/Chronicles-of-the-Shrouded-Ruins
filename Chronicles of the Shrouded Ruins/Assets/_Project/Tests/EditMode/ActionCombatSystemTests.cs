using NUnit.Framework;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Systems;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Tests.EditMode
{
    public class ActionCombatSystemTests
    {
        private TechniqueSO CreateSlashTech()
        {
            var so = ScriptableObject.CreateInstance<TechniqueSO>();
            so.InitializeIdentity("tech_slash", "破空斬");
            so.ConfigureForTest(
                new TechniqueBaseParams
                {
                    BaseDamage = 40f,
                    BaseWindup = 0.2f,
                    BaseActiveWindow = 0.1f,
                    BaseRecovery = 0.3f,
                    BaseQiCost = 10f,
                    BaseCooldown = 0.2f,
                    BaseHitboxSize = new Vector3(2f, 2f, 2f),
                    DamageNature = DamageNature.DirectHit
                },
                new MasteryScalingConfig { MinWindup = 0.05f, MinRecovery = 0.05f, MinQiCost = 1f, MinCooldown = 0.1f },
                new ChargeConfig { SupportsCharge = true, MaxChargeDuration = 2f, OverchargeThreshold = 1.2f, CenterDistanceMinMultiplier = 0.25f });
            return so;
        }

        [Test]
        public void DirectHit_InterruptsCharging_NoSuperArmor()
        {
            var clock = new GameClock();
            var bus = new EventBus();
            var store = new GameStateStore();
            var combat = new ActionCombatSystem(clock, bus, store);

            var player = new EntityId(1);
            var enemy = new EntityId(2);
            combat.RegisterActor(player, 100f, 100f, 0f);
            combat.RegisterActor(enemy, 100f, 100f, 0f);

            var tech = CreateSlashTech();
            Assert.IsTrue(combat.TryStartAttackOrCharge(player, tech));
            Assert.AreEqual(CombatState.Charging, combat.GetState(player));

            combat.SubmitHitReport(new HitReport
            {
                AttackerId = enemy,
                TargetId = player,
                BaseDamage = 20f,
                CenterDistanceRatio = 0f,
                Nature = DamageNature.DirectHit
            }, tech);

            Assert.AreEqual(CombatState.Staggered, combat.GetState(player));
            Assert.AreEqual(80f, combat.GetHealth(player), 0.01f);

            Object.DestroyImmediate(tech);
        }

        [Test]
        public void PeriodicField_DamagesWithoutInterrupting()
        {
            var clock = new GameClock();
            var bus = new EventBus();
            var store = new GameStateStore();
            var combat = new ActionCombatSystem(clock, bus, store);

            var player = new EntityId(1);
            var enemy = new EntityId(2);
            combat.RegisterActor(player, 100f, 100f, 0f);
            combat.RegisterActor(enemy, 100f, 100f, 0f);

            var tech = CreateSlashTech();
            combat.TryStartAttackOrCharge(player, tech);
            Assert.AreEqual(CombatState.Charging, combat.GetState(player));

            combat.SubmitHitReport(new HitReport
            {
                AttackerId = enemy,
                TargetId = player,
                BaseDamage = 15f,
                CenterDistanceRatio = 0f,
                Nature = DamageNature.PeriodicField
            });

            // Still Charging, NOT Staggered
            Assert.AreEqual(CombatState.Charging, combat.GetState(player));
            Assert.Less(combat.GetHealth(player), 100f);

            Object.DestroyImmediate(tech);
        }

        [Test]
        public void Recovery_AllowsDodgeCancel_StaggeredDoesNot()
        {
            var clock = new GameClock();
            var bus = new EventBus();
            var store = new GameStateStore();
            var combat = new ActionCombatSystem(clock, bus, store);

            var player = new EntityId(1);
            var enemy = new EntityId(2);
            combat.RegisterActor(player, 100f, 100f, 0f);
            combat.RegisterActor(enemy, 100f, 100f, 0f);

            var tech = CreateSlashTech();
            combat.TryStartAttackOrCharge(player, tech);
            combat.ReleaseCharge(player);

            // Advance through Windup (0.2) + Active (0.1) into Recovery
            clock.Tick(0.21f);
            combat.Tick();
            Assert.AreEqual(CombatState.Active, combat.GetState(player));

            clock.Tick(0.11f);
            combat.Tick();
            Assert.AreEqual(CombatState.Recovery, combat.GetState(player));

            // Dodge cancel succeeds in Recovery
            Assert.IsTrue(combat.TryDodgeCancel(player));
            Assert.AreEqual(CombatState.Idle, combat.GetState(player));

            // Staggered cannot dodge cancel
            combat.SubmitHitReport(new HitReport
            {
                AttackerId = enemy,
                TargetId = player,
                BaseDamage = 10f,
                CenterDistanceRatio = 0f,
                Nature = DamageNature.DirectHit
            });
            Assert.AreEqual(CombatState.Staggered, combat.GetState(player));
            Assert.IsFalse(combat.TryDodgeCancel(player));

            Object.DestroyImmediate(tech);
        }

        [Test]
        public void ProficiencySystem_IncrementsMasteryOnHit()
        {
            var bus = new EventBus();
            var store = new GameStateStore();
            using var prof = new ProficiencySystem(store, bus, usesPerLevel: 2);

            bus.Publish(new HitResolvedEvent { TechniqueId = "tech_slash", FinalDamage = 20f });
            Assert.IsFalse(store.Snapshot.Techniques.ContainsKey("tech_slash"));

            bus.Publish(new HitResolvedEvent { TechniqueId = "tech_slash", FinalDamage = 20f });
            Assert.IsTrue(store.Snapshot.Techniques.TryGetValue("tech_slash", out var state));
            Assert.AreEqual(1, state.MasteryLevel);
        }

        [Test]
        public void RealmScaling_AttackDefenseAndRealmGapCrushing()
        {
            var clock = new GameClock();
            var bus = new EventBus();
            var store = new GameStateStore();
            var combat = new ActionCombatSystem(clock, bus, store);

            var lowActor = new EntityId(1);
            var highActor = new EntityId(2);
            combat.RegisterActor(lowActor, 1000f, 100f, ModifierPipeline.ComputeRealmDefense(1), realmLevel: 1, attackPower: ModifierPipeline.ComputeRealmAttackPower(1));
            combat.RegisterActor(highActor, 1000f, 100f, ModifierPipeline.ComputeRealmDefense(6), realmLevel: 6, attackPower: ModifierPipeline.ComputeRealmAttackPower(6));

            // Attack & defense scale when upgrading realm
            float prevAtk = combat.GetAttackPower(lowActor);
            float prevDef = combat.GetDefense(lowActor);
            combat.UpgradeActorRealmStats(lowActor, 2);
            Assert.Greater(combat.GetAttackPower(lowActor), prevAtk);
            Assert.Greater(combat.GetDefense(lowActor), prevDef);

            // Reset lowActor back to realm 1 for crushing comparison against realm 6
            combat.UpgradeActorRealmStats(lowActor, 1);

            float highHpBefore = combat.GetHealth(highActor);
            combat.SubmitHitReport(new HitReport
            {
                AttackerId = lowActor,
                TargetId = highActor,
                BaseDamage = 20f,
                CenterDistanceRatio = 0f,
                Nature = DamageNature.PeriodicField
            });
            float lowOnHighDmg = highHpBefore - combat.GetHealth(highActor);

            float lowHpBefore = combat.GetHealth(lowActor);
            combat.SubmitHitReport(new HitReport
            {
                AttackerId = highActor,
                TargetId = lowActor,
                BaseDamage = 20f,
                CenterDistanceRatio = 0f,
                Nature = DamageNature.PeriodicField
            });
            float highOnLowDmg = lowHpBefore - combat.GetHealth(lowActor);

            Assert.Greater(highOnLowDmg, lowOnHighDmg * 10f);
        }
    }
}
