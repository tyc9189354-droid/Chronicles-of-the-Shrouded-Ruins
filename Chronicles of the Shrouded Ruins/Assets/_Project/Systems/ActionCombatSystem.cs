using System;
using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Systems
{
    /// <summary>
    /// Real-time action combat state machine (Idle / Charging / Windup / Active / Recovery / Staggered).
    /// Enforces No Passive I-Frames, No Super Armor, Input Buffer, Dodge Cancel Window, and Universal Center-Distance Falloff.
    /// </summary>
    public sealed class ActionCombatSystem
    {
        private sealed class CombatActor
        {
            public EntityId Id;
            public float MaxHealth;
            public float Health;
            public float MaxQi;
            public float Qi;
            public float AttackPower;
            public float Defense;
            public int RealmLevel;
            public bool IsNonLethalNpc;

            public CombatState State = CombatState.Idle;
            public float StateTimer;
            public float ChargeTimer;
            public float InCombatTimer;

            public TechniqueSO ActiveTechnique;
            public ResolvedTechniqueStats ActiveStats;
            public int ActiveRealmTier;
            public int ActiveMasteryLevel;

            public TechniqueSO BufferedTechnique;
            public float BufferTimer;
            public int BufferedRealmTier;
            public int BufferedMasteryLevel;

            public readonly Dictionary<string, float> Cooldowns = new Dictionary<string, float>();
        }

        private readonly GameClock _clock;
        private readonly EventBus _eventBus;
        private readonly GameStateStore _stateStore;
        private readonly Dictionary<EntityId, CombatActor> _actors = new Dictionary<EntityId, CombatActor>();
        private readonly List<CombatActor> _tickBuffer = new List<CombatActor>();

        public float InputBufferWindow { get; set; } = 0.25f;
        public float StaggerDuration { get; set; } = 0.45f;
        public float PassiveHealthRegenPerSec { get; set; } = 5f;
        public float CombatGraceDuration { get; set; } = 5.0f;

        public ActionCombatSystem(GameClock clock, EventBus eventBus, GameStateStore stateStore)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
        }

        public void RegisterActor(EntityId id, float maxHealth, float maxQi, float defense, int realmLevel = 0, float attackPower = 0f, bool isNonLethalNpc = false)
        {
            if (!id.IsValid) return;
            int realm = Math.Max(0, realmLevel);
            _actors[id] = new CombatActor
            {
                Id = id,
                MaxHealth = Math.Max(1f, maxHealth),
                Health = Math.Max(1f, maxHealth),
                MaxQi = Math.Max(0f, maxQi),
                Qi = Math.Max(0f, maxQi),
                AttackPower = Math.Max(0f, attackPower),
                Defense = Math.Max(0f, defense),
                RealmLevel = realm,
                IsNonLethalNpc = isNonLethalNpc
            };
        }

        public void UnregisterActor(EntityId id) => _actors.Remove(id);

        public void HealActor(EntityId id, float amount)
        {
            if (amount <= 0f || !_actors.TryGetValue(id, out var actor) || actor.Health <= 0f) return;
            float prev = actor.Health;
            actor.Health = Math.Min(actor.MaxHealth, actor.Health + amount);
            float delta = actor.Health - prev;
            if (delta > 0f)
            {
                _eventBus.Publish(new EntityHealthChangedEvent
                {
                    EntityId = actor.Id,
                    CurrentHealth = actor.Health,
                    MaxHealth = actor.MaxHealth,
                    Delta = delta
                });
            }
        }

        public void ReviveActor(EntityId id)
        {
            if (!_actors.TryGetValue(id, out var actor)) return;
            actor.Health = actor.MaxHealth;
            actor.Qi = actor.MaxQi;
            actor.BufferedTechnique = null;
            actor.BufferTimer = 0f;
            TransitionState(actor, CombatState.Idle, string.Empty);
            _eventBus.Publish(new EntityHealthChangedEvent
            {
                EntityId = actor.Id,
                CurrentHealth = actor.Health,
                MaxHealth = actor.MaxHealth,
                Delta = actor.MaxHealth
            });
        }

        public CombatState GetState(EntityId id) => _actors.TryGetValue(id, out var actor) ? actor.State : CombatState.Idle;
        public float GetHealth(EntityId id) => _actors.TryGetValue(id, out var actor) ? actor.Health : 0f;
        public float GetMaxHealth(EntityId id) => _actors.TryGetValue(id, out var actor) ? actor.MaxHealth : 0f;
        public float GetQi(EntityId id) => _actors.TryGetValue(id, out var actor) ? actor.Qi : 0f;

        public float GetAttackPower(EntityId id) => _actors.TryGetValue(id, out var actor) ? actor.AttackPower : 0f;
        public float GetDefense(EntityId id) => _actors.TryGetValue(id, out var actor) ? actor.Defense : 0f;
        public int GetRealmLevel(EntityId id) => _actors.TryGetValue(id, out var actor) ? actor.RealmLevel : 0;

        public void UpgradeActorRealmStats(EntityId id, int newRealmLevel)
        {
            if (!_actors.TryGetValue(id, out var actor) || actor.Health <= 0f) return;
            int realm = Math.Max(0, newRealmLevel);
            float newMaxHp = 200f + realm * 65f;
            float newMaxQi = 100f + realm * 20f;
            float hpGain = Math.Max(0f, newMaxHp - actor.MaxHealth);

            actor.RealmLevel = realm;
            actor.AttackPower = ModifierPipeline.ComputeRealmAttackPower(realm);
            actor.Defense = ModifierPipeline.ComputeRealmDefense(realm);
            actor.MaxHealth = newMaxHp;
            actor.Health = Math.Min(actor.MaxHealth, actor.Health + hpGain);
            actor.MaxQi = newMaxQi;
            actor.Qi = Math.Min(actor.MaxQi, actor.Qi + 20f);

            _eventBus.Publish(new EntityHealthChangedEvent
            {
                EntityId = actor.Id,
                CurrentHealth = actor.Health,
                MaxHealth = actor.MaxHealth,
                Delta = hpGain
            });
        }
        public float GetChargeElapsed(EntityId id) => _actors.TryGetValue(id, out var actor) && actor.State == CombatState.Charging ? actor.ChargeTimer : 0f;

        public bool TryStartAttackOrCharge(EntityId id, TechniqueSO technique, int realmTier = 0, int masteryLevel = 0)
        {
            if (technique == null || !_actors.TryGetValue(id, out var actor)) return false;
            if (actor.Health <= 0f) return false;

            // Check SealedByReincarnation
            if (_stateStore.Snapshot.Techniques.TryGetValue(technique.Id, out var learned) && learned.SealedByReincarnation)
            {
                return false;
            }

            // If busy, store in Input Buffer
            if (actor.State != CombatState.Idle)
            {
                if (actor.State != CombatState.Staggered)
                {
                    actor.BufferedTechnique = technique;
                    actor.BufferTimer = InputBufferWindow;
                    actor.BufferedRealmTier = realmTier;
                    actor.BufferedMasteryLevel = masteryLevel;
                }
                return false;
            }

            if (actor.Cooldowns.TryGetValue(technique.Id, out float cd) && cd > 0f)
            {
                return false;
            }

            if (technique.Charge.SupportsCharge)
            {
                actor.ActiveTechnique = technique;
                actor.ActiveRealmTier = realmTier;
                actor.ActiveMasteryLevel = masteryLevel;
                actor.ChargeTimer = 0f;
                TransitionState(actor, CombatState.Charging, technique.Id);
                return true;
            }

            return BeginWindup(actor, technique, realmTier, masteryLevel, 0f);
        }

        public bool ReleaseCharge(EntityId id)
        {
            if (!_actors.TryGetValue(id, out var actor)) return false;
            if (actor.State != CombatState.Charging || actor.ActiveTechnique == null) return false;

            return BeginWindup(actor, actor.ActiveTechnique, actor.ActiveRealmTier, actor.ActiveMasteryLevel, actor.ChargeTimer);
        }

        public bool TryDodgeCancel(EntityId id)
        {
            if (!_actors.TryGetValue(id, out var actor)) return false;

            // Allowed in Idle, Charging, or Recovery (Dodge Cancel Window). Never allowed while Staggered.
            if (actor.State == CombatState.Idle || actor.State == CombatState.Charging || actor.State == CombatState.Recovery)
            {
                actor.BufferedTechnique = null;
                actor.BufferTimer = 0f;
                if (actor.State != CombatState.Idle)
                {
                    TransitionState(actor, CombatState.Idle, string.Empty);
                }
                return true;
            }

            return false;
        }

        public bool TryPlaceFormation(EntityId id, TechniqueSO technique, Vector3 targetPos, int realmTier = 0, int masteryLevel = 0)
        {
            if (technique == null || !_actors.TryGetValue(id, out var actor)) return false;
            if (actor.State == CombatState.Staggered || actor.Health <= 0f) return false;
            if (actor.Cooldowns.TryGetValue(technique.Id, out float cd) && cd > 0f) return false;

            var resolved = TechniqueParamResolver.Resolve(technique, realmTier, masteryLevel, 0f);
            if (actor.Qi < resolved.QiCost) return false;

            actor.Qi -= resolved.QiCost;
            actor.Cooldowns[technique.Id] = resolved.Cooldown;

            _eventBus.Publish(new FormationPlacedEvent
            {
                OwnerId = id,
                TechniqueId = technique.Id,
                Center = targetPos,
                Radius = Math.Max(1.5f, resolved.HitboxSize.x * 0.5f),
                Duration = Math.Max(3f, resolved.ActiveWindow)
            });
            return true;
        }

        public bool IsInCombat(EntityId id) => _actors.TryGetValue(id, out var actor) && actor.InCombatTimer > 0f;

        public void SubmitHitReport(HitReport report, TechniqueSO techniqueAsset = null)
        {
            if (!_actors.TryGetValue(report.TargetId, out var target)) return;
            if (target.Health <= 0f) return;

            target.InCombatTimer = CombatGraceDuration;
            CombatActor attacker = null;
            if (report.AttackerId.IsValid && _actors.TryGetValue(report.AttackerId, out attacker))
            {
                attacker.InCombatTimer = CombatGraceDuration;
            }

            float dmgMult = report.ResolvedStats.DamageMultiplier > 0f ? report.ResolvedStats.DamageMultiplier : 1f;
            float baseDmg = report.BaseDamage > 0f ? report.BaseDamage : (techniqueAsset != null ? techniqueAsset.BaseParams.BaseDamage : 10f);
            bool hasAttacker = attacker != null;
            float finalDamage = ModifierPipeline.ComputeHitDamage(
                baseDmg,
                dmgMult,
                report.CenterDistanceRatio,
                techniqueAsset,
                target.Defense,
                hasAttacker ? attacker.AttackPower : 0f,
                hasAttacker ? attacker.RealmLevel : 0,
                target.RealmLevel,
                applyRealmSuppression: hasAttacker);

            bool triggeredCriticalNonLethal = false;
            if (target.IsNonLethalNpc && finalDamage >= target.Health)
            {
                target.Health = 1f;
                triggeredCriticalNonLethal = true;
            }
            else
            {
                target.Health = Math.Max(0f, target.Health - finalDamage);
            }

            // No Super Armor: DirectHit interrupts even during Charging or Windup; PeriodicField never interrupts.
            bool interrupted = false;
            if (report.Nature == DamageNature.DirectHit && target.Health > 0f)
            {
                interrupted = true;
                target.BufferedTechnique = null;
                target.BufferTimer = 0f;
                target.StateTimer = StaggerDuration;
                TransitionState(target, CombatState.Staggered, report.TechniqueId);
            }

            _eventBus.Publish(new HitResolvedEvent
            {
                AttackerId = report.AttackerId,
                TargetId = report.TargetId,
                TechniqueId = report.TechniqueId,
                FinalDamage = finalDamage,
                Nature = report.Nature,
                TriggeredInterrupt = interrupted,
                HitPoint = report.HitPoint,
                KnockbackDirection = report.KnockbackDirection
            });

            _eventBus.Publish(new EntityHealthChangedEvent
            {
                EntityId = target.Id,
                CurrentHealth = target.Health,
                MaxHealth = target.MaxHealth,
                Delta = -finalDamage
            });

            if (triggeredCriticalNonLethal)
            {
                _eventBus.Publish(new NpcCriticallyInjuredEvent
                {
                    EntityId = target.Id,
                    AttackerId = report.AttackerId,
                    CurrentHealth = target.Health,
                    MaxHealth = target.MaxHealth
                });
            }
            else if (target.Health <= 0f)
            {
                _eventBus.Publish(new EntityDefeatedEvent
                {
                    EntityId = target.Id,
                    KillerId = report.AttackerId
                });
            }
        }

        public void Tick()
        {
            float dt = _clock.CombatDeltaTime;
            if (dt <= 0f) return;

            _tickBuffer.Clear();
            foreach (var a in _actors.Values) _tickBuffer.Add(a);

            for (int i = 0; i < _tickBuffer.Count; i++)
            {
                var actor = _tickBuffer[i];
                if (!_actors.ContainsKey(actor.Id)) continue;
                TickActorCooldowns(actor, dt);

                if (actor.InCombatTimer > 0f)
                {
                    actor.InCombatTimer = Math.Max(0f, actor.InCombatTimer - dt);
                }

                // Passive Qi regeneration; Health ONLY regenerates when truly out of combat (InCombatTimer <= 0)
                if (actor.State == CombatState.Idle && actor.Health > 0f)
                {
                    if (actor.Qi < actor.MaxQi)
                    {
                        actor.Qi = Math.Min(actor.MaxQi, actor.Qi + 8f * dt);
                    }
                    if (actor.InCombatTimer <= 0f && actor.Health < actor.MaxHealth && PassiveHealthRegenPerSec > 0f)
                    {
                        float prevHp = actor.Health;
                        actor.Health = Math.Min(actor.MaxHealth, actor.Health + PassiveHealthRegenPerSec * dt);
                        _eventBus.Publish(new EntityHealthChangedEvent
                        {
                            EntityId = actor.Id,
                            CurrentHealth = actor.Health,
                            MaxHealth = actor.MaxHealth,
                            Delta = actor.Health - prevHp
                        });
                    }
                }

                if (actor.BufferTimer > 0f)
                {
                    actor.BufferTimer -= dt;
                    if (actor.BufferTimer <= 0f) actor.BufferedTechnique = null;
                }

                switch (actor.State)
                {
                    case CombatState.Charging:
                        actor.ChargeTimer += dt;
                        break;

                    case CombatState.Windup:
                        actor.StateTimer -= dt;
                        if (actor.StateTimer <= 0f)
                        {
                            actor.StateTimer = actor.ActiveStats.ActiveWindow;
                            TransitionState(actor, CombatState.Active, actor.ActiveTechnique != null ? actor.ActiveTechnique.Id : string.Empty);
                            _eventBus.Publish(new AttackExecutionRequestedEvent
                            {
                                AttackerId = actor.Id,
                                TechniqueId = actor.ActiveTechnique != null ? actor.ActiveTechnique.Id : string.Empty,
                                Stats = actor.ActiveStats,
                                BaseDamage = actor.ActiveTechnique != null ? actor.ActiveTechnique.BaseParams.BaseDamage : 10f
                            });
                        }
                        break;

                    case CombatState.Active:
                        actor.StateTimer -= dt;
                        if (actor.StateTimer <= 0f)
                        {
                            actor.StateTimer = actor.ActiveStats.Recovery;
                            TransitionState(actor, CombatState.Recovery, actor.ActiveTechnique != null ? actor.ActiveTechnique.Id : string.Empty);
                        }
                        break;

                    case CombatState.Recovery:
                    case CombatState.Staggered:
                        actor.StateTimer -= dt;
                        if (actor.StateTimer <= 0f)
                        {
                            TransitionState(actor, CombatState.Idle, string.Empty);
                            if (actor.BufferedTechnique != null)
                            {
                                var buffered = actor.BufferedTechnique;
                                int r = actor.BufferedRealmTier;
                                int m = actor.BufferedMasteryLevel;
                                actor.BufferedTechnique = null;
                                actor.BufferTimer = 0f;
                                TryStartAttackOrCharge(actor.Id, buffered, r, m);
                            }
                        }
                        break;
                }
            }
        }

        private bool BeginWindup(CombatActor actor, TechniqueSO technique, int realmTier, int masteryLevel, float chargeDuration)
        {
            var stats = TechniqueParamResolver.Resolve(technique, realmTier, masteryLevel, chargeDuration);
            if (actor.Qi < stats.QiCost)
            {
                TransitionState(actor, CombatState.Idle, string.Empty);
                return false;
            }

            actor.Qi -= stats.QiCost;
            actor.Cooldowns[technique.Id] = stats.Cooldown;
            actor.ActiveTechnique = technique;
            actor.ActiveStats = stats;
            actor.StateTimer = stats.Windup;
            actor.InCombatTimer = CombatGraceDuration;
            TransitionState(actor, CombatState.Windup, technique.Id);
            return true;
        }

        private void TransitionState(CombatActor actor, CombatState next, string techId)
        {
            var prev = actor.State;
            actor.State = next;
            _eventBus.Publish(new CombatStateChangedEvent
            {
                ActorId = actor.Id,
                PreviousState = prev,
                NewState = next,
                TechniqueId = techId
            });
        }

        private static void TickActorCooldowns(CombatActor actor, float dt)
        {
            if (actor.Cooldowns.Count == 0) return;
            var keys = new List<string>(actor.Cooldowns.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                string k = keys[i];
                float rem = actor.Cooldowns[k] - dt;
                if (rem <= 0f) actor.Cooldowns.Remove(k);
                else actor.Cooldowns[k] = rem;
            }
        }
    }
}
