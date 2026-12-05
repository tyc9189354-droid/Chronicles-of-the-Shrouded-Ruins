using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Systems;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Tests.EditMode
{
    public class SamsaraAndCultivationTests
    {
        [Test]
        public void CultivationSystem_BreakthroughModes_AlterDaoPurityAndImpurities()
        {
            var bus = new EventBus();
            var store = new GameStateStore();
            store.ResetForNewRun(false);
            var cult = new CultivationSystem(bus, store);

            var path = ScriptableObject.CreateInstance<CultivationPathSO>();
            path.InitializeIdentity("path_luangu", "亂古法");
            // Populate tiers via JsonUtility for clean test setup
            JsonUtility.FromJsonOverwrite(@"{""pathType"":0,""tiers"":[{""RealmName"":""搬血"",""RealmLevel"":1,""RequiredCultivationExp"":100,""LifespanBonusYears"":20,""TribulationWaveCount"":2,""TribulationDamageMultiplier"":1.0},{""RealmName"":""洞天"",""RealmLevel"":2,""RequiredCultivationExp"":200,""LifespanBonusYears"":40,""TribulationWaveCount"":3,""TribulationDamageMultiplier"":1.2}]}", path);

            cult.Cultivate(CultivationPathType.LuanGu, 120f);
            Assert.IsTrue(cult.CanAttemptBreakthrough(path, out int nextLvl, out _));
            Assert.AreEqual(1, nextLvl);

            cult.CompleteBreakthrough(path, BreakthroughMode.ExtremeRealm);
            Assert.AreEqual(1, store.Snapshot.GetRealmLevel(CultivationPathType.LuanGu));
            Assert.AreEqual(112f, store.Snapshot.DaoPurity, 0.01f);
            Assert.AreEqual(0f, store.Snapshot.Impurities, 0.01f);

            cult.Cultivate(CultivationPathType.LuanGu, 250f);
            cult.CompleteBreakthrough(path, BreakthroughMode.ExternalForce);
            Assert.AreEqual(2, store.Snapshot.GetRealmLevel(CultivationPathType.LuanGu));
            Assert.Less(store.Snapshot.DaoPurity, 112f);
            Assert.AreEqual(15f, store.Snapshot.Impurities, 0.01f);

            Object.DestroyImmediate(path);
        }

        [Test]
        public void SamsaraSystem_UnfinishedSamsara_DissipatesSoul()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ShroudedRuins_Samsara1_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var bus = new EventBus();
                var store = new GameStateStore();
                var save = new SaveSystem(tempDir);
                using var samsara = new SamsaraSystem(bus, store, save, seed: 42);

                var player = new EntityId(1);
                samsara.SetPlayerId(player);
                store.SetIdentity("origin_a", "const_a", EraRealm.DaHuang, "", 100f);
                store.SetSamsaraMastery(0.75f); // < 100%
                store.AddKarmaFlag("met_shihao");

                bool dissipated = false;
                bus.Subscribe<SoulDissipatedEvent>(_ => dissipated = true);

                bus.Publish(new EntityDefeatedEvent { EntityId = player });

                Assert.IsTrue(dissipated);
                Assert.AreEqual(string.Empty, store.Snapshot.ConstitutionId);
                Assert.IsFalse(store.Snapshot.HasKarmaFlag("met_shihao"));
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void SamsaraSystem_CompleteSamsara_Reincarnates_SealsAndUnseals()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ShroudedRuins_Samsara2_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var clock = new GameClock();
                var bus = new EventBus();
                var store = new GameStateStore();
                var save = new SaveSystem(tempDir);
                var combat = new ActionCombatSystem(clock, bus, store);

                var techSealed = ScriptableObject.CreateInstance<TechniqueSO>();
                techSealed.InitializeIdentity("tech_caozijue", "草字劍訣");
                techSealed.ConfigureForTest(
                    new TechniqueBaseParams { BaseDamage = 50f, BaseWindup = 0.1f, BaseActiveWindow = 0.1f, BaseRecovery = 0.1f, BaseQiCost = 10f },
                    new MasteryScalingConfig(),
                    new ChargeConfig(),
                    new ReincarnationAidCondition
                    {
                        RequiresAidAfterReincarnation = true,
                        UnlockCondition = new ConditionDefinition
                        {
                            Type = ConditionType.MinRealmLevel,
                            TargetId = "MiJing",
                            RequiredValue = 1
                        }
                    });

                var techCatalog = new Dictionary<string, TechniqueSO> { { techSealed.Id, techSealed } };
                using var samsara = new SamsaraSystem(bus, store, save, techCatalog, seed: 42);

                var player = new EntityId(1);
                samsara.SetPlayerId(player);
                combat.RegisterActor(player, 100f, 100f, 0f);

                store.SetIdentity("origin_old", "const_huanggu", EraRealm.DaHuang, "", 100f);
                store.SetRealmLevel(CultivationPathType.MiJing, 3);
                store.SetSamsaraMastery(1.0f);
                store.SetTechnique(techSealed.Id, 5, false);
                store.AddKarmaFlag("saved_yefan");
                store.AddTreasure("t1");
                store.AddTreasure("t2");
                store.AddTreasure("t3");
                store.AddTreasure("t4");

                OnSamsaraResetEvent resetEvt = default;
                bus.Subscribe<OnSamsaraResetEvent>(e => resetEvt = e);

                // Trigger death -> Reincarnation
                bus.Publish(new EntityDefeatedEvent { EntityId = player });

                Assert.AreEqual(1, resetEvt.NewReincarnationCount);
                Assert.AreEqual("const_huanggu", store.Snapshot.ConstitutionId);
                Assert.AreEqual(string.Empty, store.Snapshot.OriginId);
                Assert.AreEqual(0, store.Snapshot.GetRealmLevel(CultivationPathType.MiJing));
                Assert.IsTrue(store.Snapshot.HasKarmaFlag("saved_yefan"));
                Assert.That(store.Snapshot.OwnedTreasures.Count, Is.InRange(1, 3));
                Assert.IsTrue(store.Snapshot.Techniques[techSealed.Id].SealedByReincarnation);

                // Cannot cast sealed technique
                Assert.IsFalse(combat.TryStartAttackOrCharge(player, techSealed));

                // Meet realm condition and refresh -> unseals!
                store.SetRealmLevel(CultivationPathType.MiJing, 1);
                samsara.RefreshSealedTechniques();
                Assert.IsFalse(store.Snapshot.Techniques[techSealed.Id].SealedByReincarnation);
                Assert.IsTrue(combat.TryStartAttackOrCharge(player, techSealed));

                Object.DestroyImmediate(techSealed);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void TribulationSystem_GeneratesWavesAndCompletes()
        {
            var clock = new GameClock();
            var bus = new EventBus();
            using var trib = new TribulationSystem(clock, bus, seed: 7);

            int telegraphs = 0;
            bool completed = false;
            bool succeeded = false;

            bus.Subscribe<TribulationLightningTelegraphEvent>(_ => telegraphs++);
            bus.Subscribe<TribulationCompletedEvent>(e => { completed = true; succeeded = e.Succeeded; });

            trib.BeginTribulation(new EntityId(1), CultivationPathType.MiJing, 1, BreakthroughMode.Steady, baseWaves: 2);

            for (int i = 0; i < 60; i++)
            {
                clock.Tick(0.1f);
                trib.Tick(Vector3.zero);
            }

            Assert.AreEqual(2, telegraphs);
            Assert.IsTrue(completed);
            Assert.IsTrue(succeeded);
        }

        [Test]
        public void Meditation_RequiresTime_AndInterruptDeductsExpOnChance()
        {
            var bus = new EventBus();
            var store = new GameStateStore();
            var cult = new CultivationSystem(bus, store, seed: 1)
            {
                MeditationDuration = 2.0f,
                InterruptPenaltyChance = 1.0f,
                InterruptExpLossRatio = 0.5f
            };

            cult.Cultivate(CultivationPathType.LuanGu, 100f);
            Assert.IsTrue(cult.StartMeditation(CultivationPathType.LuanGu, 150f));
            Assert.IsFalse(cult.TickMeditation(1.0f));

            bool interruptedEvt = false;
            float lost = 0f;
            bus.Subscribe<MeditationInterruptedEvent>(e => { interruptedEvt = e.PenaltyApplied; lost = e.ExpLost; });

            Assert.IsTrue(cult.InterruptMeditation());
            Assert.IsFalse(cult.IsMeditating);
            Assert.IsTrue(interruptedEvt);
            Assert.AreEqual(50f, lost, 0.01f);
            Assert.AreEqual(50f, cult.GetPathExp(CultivationPathType.LuanGu), 0.01f);
        }

        [Test]
        public void DaHuangFlight_RequiresHuaLingRealmOrAbove()
        {
            Assert.IsFalse(CultivationPathCatalog.CanFlyInEra(EraRealm.DaHuang, 0));
            Assert.IsFalse(CultivationPathCatalog.CanFlyInEra(EraRealm.DaHuang, CultivationPathCatalog.LuanGuHuaLingMinLevel - 1));
            Assert.IsTrue(CultivationPathCatalog.CanFlyInEra(EraRealm.DaHuang, CultivationPathCatalog.LuanGuHuaLingMinLevel));
        }

        [Test]
        public void RepeatedMeditation_DiminishesExpGain_AndHigherRealmCombatGrantsExp()
        {
            var bus = new EventBus();
            var store = new GameStateStore();
            var cult = new CultivationSystem(bus, store)
            {
                MeditationDuration = 1.0f,
                MeditationDecayFactor = 0.5f,
                MinMeditationEfficiency = 0.1f
            };

            // 1st meditation: 100% of 100 = 100
            cult.StartMeditation(CultivationPathType.LuanGu, 100f);
            Assert.IsTrue(cult.TickMeditation(1.1f));
            float afterFirst = cult.GetPathExp(CultivationPathType.LuanGu);
            Assert.AreEqual(100f, afterFirst, 0.01f);

            // 2nd meditation: 50% of 100 = 50 -> total 150
            cult.StartMeditation(CultivationPathType.LuanGu, 100f);
            Assert.IsTrue(cult.TickMeditation(1.1f));
            float afterSecond = cult.GetPathExp(CultivationPathType.LuanGu);
            Assert.AreEqual(150f, afterSecond, 0.01f);

            // Fighting higher-realm enemy (realm 3 > player realm 0) with 50% completion grants exp
            float gained = cult.GrantHigherRealmCombatExp(CultivationPathType.LuanGu, enemyRealmLevel: 3, completionRatio01: 0.5f, baseExpPerRealmGap: 100f);
            Assert.AreEqual(150f, gained, 0.01f);
            Assert.AreEqual(300f, cult.GetPathExp(CultivationPathType.LuanGu), 0.01f);

            // Fighting same/lower-realm enemy grants 0
            Assert.AreEqual(0f, cult.GrantHigherRealmCombatExp(CultivationPathType.LuanGu, enemyRealmLevel: 0, completionRatio01: 1f));
        }
    }
}
