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

        [Test]
        public void NormalNpc_LethalHit_ClampsAt1Hp_RetreatsToVillage_AndHealsOverTime()
        {
            var clock = new GameClock();
            var bus = new EventBus();
            var store = new GameStateStore();
            var combat = new ActionCombatSystem(clock, bus, store);
            using var ai = new NpcFactionAiSystem(clock, bus, store, seed: 1) { HealDurationSeconds = 5f };

            var attacker = new EntityId(1);
            var normalNpc = new EntityId(2);
            combat.RegisterActor(attacker, 200f, 100f, 10f, realmLevel: 5, attackPower: 500f);
            combat.RegisterActor(normalNpc, 200f, 100f, 0f, realmLevel: 1, attackPower: 10f, isNonLethalNpc: true);
            ai.RegisterNpc(normalNpc, "npc_shihao", isLiuShen: false, moveSpeed: 10f, disposition: DispositionAlignment.Friendly);

            bool defeatedFired = false;
            bool criticallyInjuredFired = false;
            bool healingCompletedFired = false;
            bus.Subscribe<EntityDefeatedEvent>(e => { if (e.EntityId == normalNpc) defeatedFired = true; });
            bus.Subscribe<NpcCriticallyInjuredEvent>(e => { if (e.EntityId == normalNpc) criticallyInjuredFired = true; });
            bus.Subscribe<NpcHealingCompletedEvent>(e => { if (e.EntityId == normalNpc) healingCompletedFired = true; });

            // Massive lethal hit -> clamps at 1 HP, no EntityDefeatedEvent
            combat.SubmitHitReport(new HitReport
            {
                AttackerId = attacker,
                TargetId = normalNpc,
                TechniqueId = "test_heavy",
                ResolvedStats = new ResolvedTechniqueStats { DamageMultiplier = 1f, DamageNature = DamageNature.DirectHit },
                BaseDamage = 999f,
                CenterDistanceRatio = 0f,
                Nature = DamageNature.DirectHit
            });

            Assert.AreEqual(1f, combat.GetHealth(normalNpc), 0.01f);
            Assert.IsFalse(defeatedFired);
            Assert.IsTrue(criticallyInjuredFired);
            Assert.AreEqual(NpcRecoveryState.RetreatingToVillage, ai.GetRecoveryState(normalNpc));

            // Walk back from (0, 0, 40) toward village center (0, 0, 0)
            Vector3 npcPos = new Vector3(0f, 0f, 40f);
            for (int i = 0; i < 4; i++)
            {
                clock.Tick(1f);
                ai.Tick(
                    Vector3.zero,
                    null,
                    id => combat.GetHealth(id) > 0f,
                    _ => npcPos,
                    (id, step) => { if (id == normalNpc) npcPos += step; },
                    null,
                    (id, amount) => combat.HealActor(id, amount),
                    id => combat.GetHealth(id),
                    id => combat.GetMaxHealth(id));
            }

            // Now inside village heal radius -> HealingInVillage, healing takes time (not instant!)
            Assert.AreEqual(NpcRecoveryState.HealingInVillage, ai.GetRecoveryState(normalNpc));
            Assert.IsFalse(healingCompletedFired);

            clock.Tick(2f);
            ai.Tick(
                Vector3.zero,
                null,
                id => combat.GetHealth(id) > 0f,
                _ => npcPos,
                (id, step) => { if (id == normalNpc) npcPos += step; },
                null,
                (id, amount) => combat.HealActor(id, amount),
                id => combat.GetHealth(id),
                id => combat.GetMaxHealth(id));

            Assert.Greater(combat.GetHealth(normalNpc), 1f);
            Assert.Less(combat.GetHealth(normalNpc), 200f);
            Assert.IsFalse(healingCompletedFired);

            // Finish remaining heal duration
            clock.Tick(3.5f);
            ai.Tick(
                Vector3.zero,
                null,
                id => combat.GetHealth(id) > 0f,
                _ => npcPos,
                (id, step) => { if (id == normalNpc) npcPos += step; },
                null,
                (id, amount) => combat.HealActor(id, amount),
                id => combat.GetHealth(id),
                id => combat.GetMaxHealth(id));

            Assert.AreEqual(200f, combat.GetHealth(normalNpc), 0.01f);
            Assert.IsTrue(healingCompletedFired);
            Assert.AreEqual(NpcRecoveryState.None, ai.GetRecoveryState(normalNpc));
        }

        [Test]
        public void StoneVillageNpc_StaysInsideLeash_UnlessThreatInVillageOrSummonedByTalisman()
        {
            var clock = new GameClock();
            var bus = new EventBus();
            var store = new GameStateStore();
            using var ai = new NpcFactionAiSystem(clock, bus, store, seed: 1)
            {
                VillageDefenseLeashRadius = 32f,
                RescueDurationSeconds = 4f
            };
            ai.SetVillageDefenseZones(Vector3.zero, new Vector3(0f, 0f, 28f), alertGatherRadius: 35f, defenseAssistRadius: 32f);

            var player = new EntityId(1);
            var shiHao = new EntityId(2);
            var shiLinhu = new EntityId(3);
            var wildBeast = new EntityId(4);

            ai.SetPlayerId(player);
            ai.RegisterNpc(shiHao, "npc_shihao", isLiuShen: false, aggroRadius: 40f, attackRange: 3f, moveSpeed: 5f, disposition: DispositionAlignment.Friendly);
            ai.RegisterNpc(shiLinhu, "npc_shilinhu", isLiuShen: false, aggroRadius: 20f, attackRange: 5f, moveSpeed: 6f, disposition: DispositionAlignment.Friendly);
            store.SetNpcAffinity("npc_shihao", 80);
            store.SetNpcAffinity("npc_shilinhu", 80);

            Vector3 playerPos = new Vector3(100f, 0f, 100f);
            Vector3 shiHaoPos = new Vector3(25f, 0f, 0f);
            Vector3 shiLinhuPos = new Vector3(0f, 0f, 20f);
            // Beast is at (48, 0, 0) - within ShiHao's aggroRadius (40) from (25, 0, 0), but OUTSIDE Stone Village leash (32)!
            Vector3 beastPos = new Vector3(48f, 0f, 0f);

            bool shiHaoAttacked = false;
            clock.Tick(0.5f);
            ai.Tick(
                playerPos,
                new List<EntityId> { wildBeast },
                _ => true,
                id => id == shiHao ? shiHaoPos : id == shiLinhu ? shiLinhuPos : beastPos,
                (id, step) => { if (id == shiHao) shiHaoPos += step; },
                (atk, _) => { if (atk == shiHao) shiHaoAttacked = true; });

            Assert.IsFalse(shiHaoAttacked);
            Assert.LessOrEqual(new Vector2(shiHaoPos.x, shiHaoPos.z).magnitude, 32.01f);

            // Now grant player 1 LiuShen Leaf and summon rescue at wilderness (100, 0, 100)
            store.AddItemCount(NpcTradeCatalog.LiuShenLeafItemId, 1);
            beastPos = new Vector3(103f, 0f, 100f);

            bool rescueSummoned = false;
            bool rescueEnded = false;
            bus.Subscribe<VillageRescueSummonedEvent>(e => { if (e.Succeeded) rescueSummoned = true; });
            bus.Subscribe<VillageRescueEndedEvent>(_ => rescueEnded = true);

            Assert.IsTrue(ai.TrySummonVillageRescue(playerPos, NpcTradeCatalog.LiuShenLeafItemId));
            Assert.IsTrue(rescueSummoned);
            Assert.AreEqual(0, store.Snapshot.GetItemCount(NpcTradeCatalog.LiuShenLeafItemId));
            Assert.IsTrue(ai.IsNpcOnRescueDuty(shiLinhu));

            EntityId rescueTarget = EntityId.Invalid;
            clock.Tick(0.5f);
            ai.Tick(
                playerPos,
                new List<EntityId> { wildBeast },
                _ => true,
                id => id == shiLinhu ? shiLinhuPos : id == shiHao ? shiHaoPos : beastPos,
                (id, step) => { if (id == shiLinhu) shiLinhuPos += step; },
                (atk, tgt) => { if (atk == shiLinhu) rescueTarget = tgt; },
                teleportStep: (id, pos) => { if (id == shiLinhu) shiLinhuPos = pos; });

            Assert.AreEqual(wildBeast, rescueTarget);
            Assert.Greater(shiLinhuPos.x, 90f);

            // After rescue duration expires, rescuer ends rescue duty and returns toward Stone Village
            clock.Tick(4.0f);
            ai.Tick(
                playerPos,
                new List<EntityId> { wildBeast },
                _ => true,
                id => id == shiLinhu ? shiLinhuPos : id == shiHao ? shiHaoPos : beastPos,
                (id, step) => { if (id == shiLinhu) shiLinhuPos += step; },
                null);

            Assert.IsTrue(rescueEnded);
            Assert.IsFalse(ai.IsNpcOnRescueDuty(shiLinhu));
        }
    }
}
