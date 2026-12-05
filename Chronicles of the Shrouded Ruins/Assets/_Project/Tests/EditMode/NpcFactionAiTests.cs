using System.Collections.Generic;
using NUnit.Framework;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Systems;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Tests.EditMode
{
    public class NpcFactionAiTests
    {
        [Test]
        public void ActionCombatSystem_UpgradeActorRealmStats_IncreasesMaxHealthAndQi()
        {
            var clock = new GameClock();
            var bus = new EventBus();
            var store = new GameStateStore();
            var combat = new ActionCombatSystem(clock, bus, store);

            var player = new EntityId(1);
            combat.RegisterActor(player, 200f, 100f, 10f);
            Assert.AreEqual(200f, combat.GetMaxHealth(player), 0.01f);

            combat.UpgradeActorRealmStats(player, newRealmLevel: 4);
            Assert.AreEqual(200f + 4 * 65f, combat.GetMaxHealth(player), 0.01f);
            Assert.AreEqual(200f + 4 * 65f, combat.GetHealth(player), 0.01f);
        }

        [Test]
        public void LiuShenBarrier_AttacksBeastInsideBarrier()
        {
            var clock = new GameClock();
            var bus = new EventBus();
            var store = new GameStateStore();
            using var ai = new NpcFactionAiSystem(clock, bus, store);

            var player = new EntityId(1);
            var liuShen = new EntityId(2);
            var beast = new EntityId(3);
            ai.SetPlayerId(player);
            ai.SetLiuShenBarrier(Vector3.zero, 30f);
            ai.RegisterNpc(liuShen, "npc_liushen", isLiuShen: true);

            EntityId attackedTarget = EntityId.Invalid;
            clock.Tick(0.1f);

            // Beast inside barrier (dist 10 <= 30)
            ai.Tick(
                Vector3.zero,
                new List<EntityId> { beast },
                _ => true,
                id => id == beast ? new Vector3(10f, 0f, 0f) : Vector3.zero,
                null,
                (atk, tgt) => { if (atk == liuShen) attackedTarget = tgt; });

            Assert.AreEqual(beast, attackedTarget);
        }

        [Test]
        public void FriendlyNpc_HelpsPlayer_AndHostileNpc_RalliesAndReducesAffinity()
        {
            var clock = new GameClock();
            var bus = new EventBus();
            var store = new GameStateStore();
            using var ai = new NpcFactionAiSystem(clock, bus, store, seed: 1) { RallyChance = 100f };

            var player = new EntityId(1);
            var allyNpc = new EntityId(2);
            var hostileNpc = new EntityId(3);
            var bystanderNpc = new EntityId(4);
            var beast = new EntityId(5);

            ai.SetPlayerId(player);
            ai.RegisterNpc(allyNpc, "npc_shihao", false, aggroRadius: 20f, attackRange: 5f);
            ai.RegisterNpc(hostileNpc, "npc_enemy", false, aggroRadius: 20f, attackRange: 5f);
            ai.RegisterNpc(bystanderNpc, "npc_bystander", false, aggroRadius: 20f, attackRange: 5f);

            store.SetNpcAffinity("npc_shihao", 70);     // >= 60 friendly
            store.SetNpcAffinity("npc_enemy", -50);     // < -40 rallies < 40
            store.SetNpcAffinity("npc_bystander", 20);  // < 40 can be rallied

            EntityId allyTarget = EntityId.Invalid;
            EntityId hostileTarget = EntityId.Invalid;

            clock.Tick(0.1f);
            ai.Tick(
                Vector3.zero,
                new List<EntityId> { beast },
                _ => true,
                id => id == beast ? new Vector3(3f, 0f, 0f) : Vector3.zero,
                null,
                (atk, tgt) =>
                {
                    if (atk == allyNpc) allyTarget = tgt;
                    if (atk == hostileNpc) hostileTarget = tgt;
                });

            Assert.AreEqual(beast, allyTarget);
            Assert.AreEqual(player, hostileTarget);
            Assert.IsTrue(ai.IsNpcHostileToPlayer(bystanderNpc));

            // Player hits NPC without sparring -> affinity drops by 15
            bus.Publish(new HitResolvedEvent { AttackerId = player, TargetId = allyNpc, TriggeredInterrupt = true });
            Assert.AreEqual(55, store.Snapshot.GetNpcAffinity("npc_shihao"));

            // Sparring protects affinity
            ai.StartSparring("npc_shihao", 10f);
            bus.Publish(new HitResolvedEvent { AttackerId = player, TargetId = allyNpc, TriggeredInterrupt = true });
            Assert.AreEqual(55, store.Snapshot.GetNpcAffinity("npc_shihao"));
        }
    }
}
