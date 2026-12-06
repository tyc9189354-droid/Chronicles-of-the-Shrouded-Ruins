using System.Collections.Generic;
using NUnit.Framework;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Systems;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Tests.EditMode
{
    public class WorldEcologyAndConspiracyTests
    {
        [Test]
        public void FriendlyHighIntelligenceBeast_NeverAttacksPlayer_AndAssistsAgainstMaliciousNpc()
        {
            var clock = new GameClock();
            var bus = new EventBus();
            var store = new GameStateStore();
            using var enemyAi = new EnemyAiSystem(clock, bus, store);

            var player = new EntityId(1);
            var friendlyBeast = new EntityId(2);
            var maliciousNpc = new EntityId(3);

            enemyAi.SetPlayerId(player);
            enemyAi.RegisterEnemy(
                friendlyBeast,
                aggroRadius: 20f,
                attackRange: 5f,
                intelligenceTier: BeastIntelligenceTier.HighIntelligence,
                disposition: DispositionAlignment.Friendly);

            store.SetPairAffinity(friendlyBeast, player, 60);
            store.SetPairAffinity(friendlyBeast, maliciousNpc, -50);

            EntityId attacked = EntityId.Invalid;
            clock.Tick(0.1f);
            enemyAi.Tick(
                Vector3.zero,
                id => id == maliciousNpc ? new Vector3(3f, 0f, 0f) : Vector3.zero,
                null,
                _ => { },
                null,
                new List<EntityId> { player, friendlyBeast, maliciousNpc },
                _ => true,
                (id, dir) => { if (id == friendlyBeast) attacked = maliciousNpc; });

            Assert.AreEqual(maliciousNpc, attacked);
            Assert.IsTrue(enemyAi.IsFriendlyHighIntelligenceBeast(friendlyBeast));
            Assert.IsTrue(enemyAi.InteractWithFriendlyBeast(friendlyBeast, "靈湖玄龜"));
            Assert.AreEqual(54f, store.Snapshot.GetWorldMetric(WorldMetricType.IntelligentBeastTrust), 0.01f);
        }

        [Test]
        public void ConspiracyOmen_IssuesDefenseQuest_AndDisruptingInOmen_UpdatesBlackboardMetrics()
        {
            var clock = new GameClock();
            var bus = new EventBus();
            var store = new GameStateStore();
            using var npcAi = new NpcFactionAiSystem(clock, bus, store, seed: 1);
            using var enemyAi = new EnemyAiSystem(clock, bus, store);
            using var director = new WorldEventDirectorSystem(clock, bus, store)
            {
                OmenDurationSeconds = 20f,
                AssaultDurationSeconds = 30f
            };
            director.SetInitialCooldown(0f);

            var player = new EntityId(1);
            var elder = new EntityId(2);
            var evilNpc = new EntityId(3);
            var alliedBeast = new EntityId(4);

            npcAi.SetPlayerId(player);
            npcAi.RegisterNpc(elder, "npc_shiyunfeng", isLiuShen: false, disposition: DispositionAlignment.Friendly);
            npcAi.RegisterNpc(evilNpc, "npc_evil_blood", isLiuShen: false, disposition: DispositionAlignment.Malicious, isConspiracyMember: true);
            enemyAi.RegisterEnemy(alliedBeast, disposition: DispositionAlignment.Malicious, isConspiracyAlly: true);

            DefenseQuestIssuedEvent? issuedQuest = null;
            ConspiracyResolvedEvent? resolved = null;
            bus.Subscribe<DefenseQuestIssuedEvent>(e => issuedQuest = e);
            bus.Subscribe<ConspiracyResolvedEvent>(e => resolved = e);

            Assert.IsTrue(director.TryTriggerConspiracyOmen(new Vector3(45f, 0f, 52f), new Vector3(0f, 0f, 26f)));
            director.RegisterConspiracyParticipant(evilNpc);
            director.RegisterConspiracyParticipant(alliedBeast);

            Assert.IsTrue(issuedQuest.HasValue);
            Assert.AreEqual("npc_shiyunfeng", issuedQuest.Value.QuestGiverNpcKey);
            Assert.AreEqual(WorldEventPhase.Omen, store.Snapshot.ActiveConspiracyPhase);

            float prosperityBefore = store.Snapshot.GetWorldMetric(WorldMetricType.VillageProsperity);
            float evilBefore = store.Snapshot.GetWorldMetric(WorldMetricType.EvilNpcActivity);

            bus.Publish(new EntityDefeatedEvent { EntityId = evilNpc });
            bus.Publish(new EntityDefeatedEvent { EntityId = alliedBeast });

            Assert.IsTrue(resolved.HasValue);
            Assert.IsTrue(resolved.Value.Succeeded);
            Assert.IsTrue(resolved.Value.DisruptedInOmen);
            Assert.Greater(store.Snapshot.GetWorldMetric(WorldMetricType.VillageProsperity), prosperityBefore);
            Assert.Less(store.Snapshot.GetWorldMetric(WorldMetricType.EvilNpcActivity), evilBefore);
            Assert.IsTrue(store.Snapshot.HasKarmaFlag("karma_disrupted_conspiracy"));
        }

        [Test]
        public void ConspiracyOmen_ExpiresIntoActiveAssault_CoordinatedViaEventBus()
        {
            var clock = new GameClock();
            var bus = new EventBus();
            var store = new GameStateStore();
            using var npcAi = new NpcFactionAiSystem(clock, bus, store, seed: 1);
            using var enemyAi = new EnemyAiSystem(clock, bus, store);
            using var director = new WorldEventDirectorSystem(clock, bus, store)
            {
                OmenDurationSeconds = 2f,
                AssaultDurationSeconds = 5f
            };
            director.SetInitialCooldown(0f);

            bool assaultStarted = false;
            bus.Subscribe<ConspiracyAssaultStartedEvent>(_ => assaultStarted = true);

            Assert.IsTrue(director.TryTriggerConspiracyOmen(new Vector3(45f, 0f, 52f), new Vector3(0f, 0f, 26f)));
            clock.Tick(2.5f);
            director.Tick();

            Assert.IsTrue(assaultStarted);
            Assert.AreEqual(WorldEventPhase.ActiveAssault, director.CurrentPhase);
        }
    }
}
