using System.IO;
using NUnit.Framework;
using ShroudedRuins.Core;
using ShroudedRuins.Data;

namespace ShroudedRuins.Tests.EditMode
{
    public class SaveSystemAndClockTests
    {
        private struct TestEvent : IGameEvent
        {
            public int Value;
        }

        [Test]
        public void SaveSystem_PersistsRunAndSamsaraSeparately_WithPendingFlag()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ShroudedRuins_Test_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var saveSystem = new SaveSystem(tempDir);

                var run = new RunSaveData
                {
                    OriginId = "origin_shicun",
                    CurrentEra = EraRealm.DaHuang,
                    DaoPurity = 110f,
                    SamsaraMastery = 1.0f
                };
                saveSystem.SaveRun(run);

                var samsara = new SamsaraSaveData
                {
                    SamsaraPending = false,
                    ReincarnationCount = 1,
                    InheritedConstitutionId = "const_huanggu"
                };
                samsara.InheritedTreasureIds.Add("treasure_ding");
                saveSystem.SaveSamsara(samsara);
                saveSystem.SetSamsaraPending(true);

                var loadedRun = saveSystem.LoadRun();
                var loadedSamsara = saveSystem.LoadSamsara();

                Assert.IsNotNull(loadedRun);
                Assert.AreEqual("origin_shicun", loadedRun.OriginId);
                Assert.IsNotNull(loadedSamsara);
                Assert.IsTrue(loadedSamsara.SamsaraPending);
                Assert.AreEqual("const_huanggu", loadedSamsara.InheritedConstitutionId);
                Assert.Contains("treasure_ding", loadedSamsara.InheritedTreasureIds);

                saveSystem.DeleteRun();
                Assert.IsNull(saveSystem.LoadRun());
                Assert.IsNotNull(saveSystem.LoadSamsara());
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void GameClock_SeparatesPausableCombatTimeFromWorldLifespan()
        {
            var clock = new GameClock { YearsPerRealSecond = 2f };
            clock.Tick(1f);
            Assert.AreEqual(1d, clock.CombatElapsed, 0.001);
            Assert.AreEqual(2d, clock.WorldLifespanElapsedYears, 0.001);

            clock.SetCombatPaused(true);
            clock.Tick(3f);
            Assert.AreEqual(0f, clock.CombatDeltaTime, 0.001);
            Assert.AreEqual(1d, clock.CombatElapsed, 0.001);
            Assert.AreEqual(8d, clock.WorldLifespanElapsedYears, 0.001);
        }

        [Test]
        public void EventBus_DeliversAndAllowsSafeUnsubscribeDuringPublish()
        {
            var bus = new EventBus();
            int sum = 0;

            void Handler(TestEvent e)
            {
                sum += e.Value;
                bus.Unsubscribe<TestEvent>(Handler);
            }

            bus.Subscribe<TestEvent>(Handler);
            bus.Publish(new TestEvent { Value = 10 });
            bus.Publish(new TestEvent { Value = 20 });

            Assert.AreEqual(10, sum);
        }

        [Test]
        public void PlayerDatabase_SyncsAndReloadsAllEightTables()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ShroudedRuins_DB_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var store = new GameStateStore();
                store.SetIdentity("origin_shicun", "const_huanggu", EraRealm.DaHuang, "node_dahuang", 100f);
                store.SetRealmLevel(CultivationPathType.LuanGu, 4);
                store.SetTechnique("tech_slash", 3, false);
                store.AddTreasure("treasure_ding");
                store.SetItemCount("item_essence", 5);
                store.AddKarmaFlag("ally_npc_shihao");
                store.SetNpcAffinity("npc_shihao", 45);
                store.UnlockAchievement("ach_first_blood");

                var db = new PlayerDatabase(tempDir);
                db.SyncFromSnapshot(store.Snapshot, 260f, 460f, 120f, 180f, 18f);

                var loaded = db.Load();
                Assert.IsNotNull(loaded);
                Assert.AreEqual("origin_shicun", loaded.Profile.OriginId);
                Assert.AreEqual(460f, loaded.CombatStats.MaxHealth, 0.01f);
                Assert.AreEqual(3, loaded.CultivationPaths.Count);
                Assert.AreEqual(1, loaded.LearnedTechniques.Count);
                Assert.AreEqual(1, loaded.OwnedTreasures.Count);
                Assert.AreEqual(1, loaded.InventoryItems.Count);
                Assert.AreEqual(1, loaded.KarmaFlags.Count);
                Assert.AreEqual(1, loaded.UnlockedAchievements.Count);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }
    }
}
