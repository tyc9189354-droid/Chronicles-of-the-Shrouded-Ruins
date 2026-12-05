using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Systems;
using UnityEngine;

namespace ShroudedRuins.Tests.EditMode
{
    public class KarmaAndWorldMapTests
    {
        [Test]
        public void KarmaSystem_AppliesChoices_AndUpdatesNpcAttitude()
        {
            var bus = new EventBus();
            var store = new GameStateStore();
            var karma = new KarmaSystem(bus, store);

            var evt = ScriptableObject.CreateInstance<KarmaEventSO>();
            evt.InitializeIdentity("karma_shihao_1", "石村初遇");
            JsonUtility.FromJsonOverwrite(@"{""npcId"":""npc_shihao"",""choices"":[{""ChoiceText"":""相助"",""AffinityDelta"":25,""GrantedKarmaFlag"":""helped_shihao"",""RewardItemId"":""item_essence""}]}", evt);

            Assert.IsTrue(karma.CanTriggerEvent(evt));
            Assert.IsTrue(karma.ApplyChoice(evt, 0));

            Assert.AreEqual(NpcAttitude.Friendly, karma.GetAttitude("npc_shihao"));
            Assert.IsTrue(store.Snapshot.HasKarmaFlag("helped_shihao"));
            Assert.AreEqual(1, store.Snapshot.GetItemCount("item_essence"));

            Object.DestroyImmediate(evt);
        }

        [Test]
        public void WorldMapSystem_EnforcesNodeConnectivityAndUnlockConditions()
        {
            var bus = new EventBus();
            var store = new GameStateStore();

            var n1 = ScriptableObject.CreateInstance<WorldNodeSO>();
            n1.InitializeIdentity("node_dahuang", "大荒");
            JsonUtility.FromJsonOverwrite(@"{""eraRealm"":0,""connectedNodeIds"":[""node_beidou""]}", n1);

            var n2 = ScriptableObject.CreateInstance<WorldNodeSO>();
            n2.InitializeIdentity("node_beidou", "北斗");
            JsonUtility.FromJsonOverwrite(@"{""eraRealm"":1,""connectedNodeIds"":[""node_dahuang""],""unlockCondition"":{""Type"":1,""TargetId"":""MiJing"",""RequiredValue"":1}}", n2);

            var map = new WorldMapSystem(bus, store, new[] { n1, n2 });
            store.SetIdentity("o", "c", EraRealm.DaHuang, "node_dahuang", 100f);

            // Locked until MiJing realm >= 1
            Assert.IsFalse(map.CanTravelTo("node_beidou"));

            store.SetRealmLevel(CultivationPathType.MiJing, 1);
            Assert.IsTrue(map.CanTravelTo("node_beidou"));
            Assert.IsTrue(map.TravelTo("node_beidou"));
            Assert.AreEqual(EraRealm.Beidou, store.Snapshot.CurrentEra);
            Assert.AreEqual("node_beidou", store.Snapshot.CurrentNodeId);

            Object.DestroyImmediate(n1);
            Object.DestroyImmediate(n2);
        }

        [Test]
        public void AchievementSystem_UnlocksMilestonesViaEventBus()
        {
            var bus = new EventBus();
            var store = new GameStateStore();
            using var ach = new AchievementSystem(bus, store);
            var player = new ShroudedRuins.Core.EntityId(1);
            ach.SetPlayerId(player);

            int unlockedCount = 0;
            bus.Subscribe<AchievementUnlockedEvent>(_ => unlockedCount++);

            bus.Publish(new EntityDefeatedEvent { EntityId = new ShroudedRuins.Core.EntityId(2), KillerId = player });
            bus.Publish(new CultivationBreakthroughEvent { Path = CultivationPathType.LuanGu, NewRealmLevel = 1, Mode = BreakthroughMode.ExtremeRealm });
            bus.Publish(new KarmaChoiceAppliedEvent { NpcId = "npc_shihao", NewAffinity = 25 });

            Assert.AreEqual(4, unlockedCount); // first_blood, breakthrough, extreme_realm, karma_ally
            Assert.IsTrue(store.Snapshot.UnlockedAchievements.Contains("ach_first_blood"));
            Assert.IsTrue(store.Snapshot.UnlockedAchievements.Contains("ach_extreme_realm"));
            Assert.IsTrue(store.Snapshot.UnlockedAchievements.Contains("ach_karma_ally"));
        }
    }
}
