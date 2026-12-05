using NUnit.Framework;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Systems;

namespace ShroudedRuins.Tests.EditMode
{
    public class RiverOfTimeTests
    {
        [Test]
        public void TryEnterRiver_Rejects_WhenRealmOrExpInsufficient()
        {
            var clock = new GameClock();
            var bus = new EventBus();
            var store = new GameStateStore();
            var river = new RiverOfTimeSystem(clock, bus, store);

            bool rejected = false;
            bus.Subscribe<RiverOfTimeRejectedEvent>(_ => rejected = true);

            float exp = 200f;
            // Realm is 0 (< 1) -> rejected
            Assert.IsFalse(river.TryEnterRiver(EraRealm.Beidou, "node_beidou", ref exp));
            Assert.IsTrue(rejected);
            Assert.IsFalse(river.IsInRiver);

            // Realm is 1, but exp is too low -> rejected
            rejected = false;
            exp = 20f;
            store.SetRealmLevel(CultivationPathType.MiJing, 1);
            Assert.IsFalse(river.TryEnterRiver(EraRealm.Beidou, "node_beidou", ref exp));
            Assert.IsTrue(rejected);
        }

        [Test]
        public void CompleteCrossing_ConsumesLargeExp_AndAltersKarma()
        {
            var clock = new GameClock();
            var bus = new EventBus();
            var store = new GameStateStore();
            var river = new RiverOfTimeSystem(clock, bus, store)
            {
                EntryExpCost = 80f,
                ExpDrainPerSecond = 20f
            };

            store.SetRealmLevel(CultivationPathType.MiJing, 1);
            store.SetNpcAffinity("npc_shihao", 10);
            float exp = 200f;

            Assert.IsTrue(river.TryEnterRiver(EraRealm.Beidou, "node_beidou", ref exp));
            Assert.AreEqual(120f, exp, 0.01f);

            // Tick 1 second -> drains 20 exp
            clock.Tick(1f);
            river.Tick(ref exp);
            Assert.AreEqual(100f, exp, 0.01f);

            bool karmaAltered = false;
            bus.Subscribe<RiverOfTimeKarmaAlteredEvent>(_ => karmaAltered = true);

            Assert.IsTrue(river.CompleteCrossing());
            Assert.IsTrue(karmaAltered);
            Assert.IsTrue(store.Snapshot.HasKarmaFlag("karma_time_paradox"));
            Assert.AreEqual(5, store.Snapshot.GetNpcAffinity("npc_shihao"));
            Assert.AreEqual(EraRealm.Beidou, store.Snapshot.CurrentEra);
        }

        [Test]
        public void StayingTooLong_TriggersBacklashAndForcesExit()
        {
            var clock = new GameClock();
            var bus = new EventBus();
            var store = new GameStateStore();
            var river = new RiverOfTimeSystem(clock, bus, store)
            {
                MaxStayDurationSeconds = 3.0f,
                BacklashDamage = 50f
            };

            store.SetRealmLevel(CultivationPathType.LuanGu, 1);
            float exp = 500f;
            Assert.IsTrue(river.TryEnterRiver(EraRealm.Kunlun, "node_kunlun", ref exp));

            bool backlashFired = false;
            float penalty = 0f;
            bus.Subscribe<RiverOfTimeBacklashEvent>(e => { backlashFired = true; penalty = e.HealthPenalty; });

            clock.Tick(3.5f);
            river.Tick(ref exp);

            Assert.IsTrue(backlashFired);
            Assert.AreEqual(50f, penalty, 0.01f);
            Assert.IsFalse(river.IsInRiver);
        }
    }
}
