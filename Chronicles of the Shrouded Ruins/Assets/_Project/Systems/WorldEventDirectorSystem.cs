using System;
using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Systems
{
    /// <summary>
    /// Pure C# World Event Director & Blackboard Scheduler (GEMINI.md Section 8 & 9):
    /// - Reads macro world metrics via ConditionEvaluator / GameStateStore before scheduling events.
    /// - Enforces anti-runaway cooldowns (never triggers synchronous chain events in one frame).
    /// - Coordinates Malicious NPC + Hostile Beast conspiracy lifecycle: Inactive -> Omen -> ActiveAssault -> Resolved.
    /// - Writes macro metric outcomes back to GameStateStore and broadcasts via EventBus.
    /// </summary>
    public sealed class WorldEventDirectorSystem : IDisposable
    {
        private readonly GameClock _clock;
        private readonly EventBus _eventBus;
        private readonly GameStateStore _stateStore;
        private readonly HashSet<EntityId> _conspiracyParticipants = new HashSet<EntityId>();

        private WorldEventPhase _phase = WorldEventPhase.Inactive;
        private string _activeConspiracyId = string.Empty;
        private string _targetZoneName = "石村";
        private string _questGiverKey = "npc_shiyunfeng";
        private string _questGiverName = "老族長・石雲峰";
        private string _omenSummary = string.Empty;
        private Vector3 _stagingPos = new Vector3(45f, 0f, 52f);
        private Vector3 _targetPos = new Vector3(0f, 0f, 26f);
        private float _phaseTimer;
        private float _cooldownTimer = 28f;
        private bool _questAccepted;
        private int _conspiracyCounter;

        public WorldEventPhase CurrentPhase => _phase;
        public string ActiveConspiracyId => _activeConspiracyId;
        public float OmenDurationSeconds { get; set; } = 45f;
        public float AssaultDurationSeconds { get; set; } = 60f;
        public float EventCooldownSeconds { get; set; } = 50f;

        public WorldEventDirectorSystem(GameClock clock, EventBus eventBus, GameStateStore stateStore)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));

            _eventBus.Subscribe<EntityDefeatedEvent>(OnEntityDefeated);
            _eventBus.Subscribe<UiAcceptDefenseQuestRequestEvent>(OnQuestAccepted);
        }

        public void Dispose()
        {
            _eventBus.Unsubscribe<EntityDefeatedEvent>(OnEntityDefeated);
            _eventBus.Unsubscribe<UiAcceptDefenseQuestRequestEvent>(OnQuestAccepted);
        }

        public void RegisterConspiracyParticipant(EntityId id)
        {
            if (id.IsValid) _conspiracyParticipants.Add(id);
        }

        public void SetInitialCooldown(float seconds) => _cooldownTimer = Math.Max(0f, seconds);

        public bool CanTriggerConspiracyOmen()
        {
            if (_phase != WorldEventPhase.Inactive || _cooldownTimer > 0f) return false;

            // Read-before-write via ConditionEvaluator on World State Blackboard
            var evilMin = new ConditionDefinition
            {
                Type = ConditionType.WorldMetricMin,
                TargetId = WorldMetricType.EvilNpcActivity.ToString(),
                RequiredValue = 15
            };
            var tideMin = new ConditionDefinition
            {
                Type = ConditionType.WorldMetricMin,
                TargetId = WorldMetricType.BeastTidePressure.ToString(),
                RequiredValue = 10
            };
            return ConditionEvaluator.Evaluate(evilMin, _stateStore.Snapshot)
                   && ConditionEvaluator.Evaluate(tideMin, _stateStore.Snapshot);
        }

        public bool TryTriggerConspiracyOmen(
            Vector3 stagingPos,
            Vector3 targetPos,
            string targetZoneName = "石村",
            string questGiverKey = "npc_shiyunfeng",
            string questGiverName = "老族長・石雲峰")
        {
            if (!CanTriggerConspiracyOmen()) return false;

            _conspiracyCounter++;
            _activeConspiracyId = $"conspiracy_dahuang_{_conspiracyCounter}";
            _phase = WorldEventPhase.Omen;
            _stagingPos = stagingPos;
            _targetPos = targetPos;
            _targetZoneName = targetZoneName;
            _questGiverKey = questGiverKey;
            _questGiverName = questGiverName;
            _phaseTimer = OmenDurationSeconds;
            _questAccepted = false;
            _omenSummary = $"村外（{stagingPos.x:F0}, {stagingPos.z:F0}）出現邪修密會與凶獸異常集結！";

            _stateStore.SetActiveConspiracyState(
                _activeConspiracyId,
                _phase,
                _targetZoneName,
                _questGiverKey,
                _omenSummary,
                _phaseTimer,
                _questAccepted);

            _eventBus.Publish(new ConspiracyOmenTriggeredEvent
            {
                ConspiracyId = _activeConspiracyId,
                TargetZoneName = _targetZoneName,
                OmenStagingPosition = _stagingPos,
                TargetPosition = _targetPos,
                QuestGiverNpcKey = _questGiverKey,
                QuestGiverDisplayName = _questGiverName,
                OmenSummary = _omenSummary,
                OmenDurationSeconds = OmenDurationSeconds
            });

            return true;
        }

        public void Tick(Func<bool> hasAvailableConspirators = null, Action<Vector3, Vector3> onOmenSpawnConspirators = null)
        {
            float dt = _clock.CombatDeltaTime;
            if (dt <= 0f) return;

            if (_phase == WorldEventPhase.Inactive)
            {
                if (_cooldownTimer > 0f)
                {
                    _cooldownTimer = Math.Max(0f, _cooldownTimer - dt);
                    return;
                }

                if (CanTriggerConspiracyOmen())
                {
                    float evil = _stateStore.Snapshot.GetWorldMetric(WorldMetricType.EvilNpcActivity);
                    float tide = _stateStore.Snapshot.GetWorldMetric(WorldMetricType.BeastTidePressure);
                    float readiness = _stateStore.Snapshot.GetWorldMetric(WorldMetricType.VillageDefenseReadiness);
                    // Higher evil/tide and lower readiness make omens trigger promptly once off cooldown
                    float triggerScore = (evil + tide) * 0.5f - readiness * 0.15f;
                    if (triggerScore >= 10f && (hasAvailableConspirators == null || hasAvailableConspirators()))
                    {
                        if (TryTriggerConspiracyOmen(_stagingPos, _targetPos))
                        {
                            onOmenSpawnConspirators?.Invoke(_stagingPos, _targetPos);
                        }
                    }
                    else
                    {
                        _cooldownTimer = 10f;
                    }
                }
                return;
            }

            _phaseTimer -= dt;
            _stateStore.SetActiveConspiracyState(
                _activeConspiracyId,
                _phase,
                _targetZoneName,
                _questGiverKey,
                _omenSummary,
                Math.Max(0f, _phaseTimer),
                _questAccepted);

            if (_phase == WorldEventPhase.Omen && _phaseTimer <= 0f)
            {
                _phase = WorldEventPhase.ActiveAssault;
                _phaseTimer = AssaultDurationSeconds;
                _stateStore.SetActiveConspiracyState(
                    _activeConspiracyId,
                    _phase,
                    _targetZoneName,
                    _questGiverKey,
                    $"邪修與凶獸聯軍正進攻{_targetZoneName}！",
                    _phaseTimer,
                    _questAccepted);

                _eventBus.Publish(new ConspiracyAssaultStartedEvent
                {
                    ConspiracyId = _activeConspiracyId,
                    TargetZoneName = _targetZoneName,
                    TargetPosition = _targetPos,
                    AssaultDurationSeconds = AssaultDurationSeconds
                });
            }
            else if (_phase == WorldEventPhase.ActiveAssault && _phaseTimer <= 0f)
            {
                // If conspirators survived the entire assault window, the zone suffers damage
                bool zoneDefended = _conspiracyParticipants.Count == 0;
                ResolveConspiracy(succeeded: zoneDefended, disruptedInOmen: false);
            }
        }

        private void OnEntityDefeated(EntityDefeatedEvent evt)
        {
            if (_phase != WorldEventPhase.Omen && _phase != WorldEventPhase.ActiveAssault) return;
            if (!_conspiracyParticipants.Remove(evt.EntityId)) return;

            if (_conspiracyParticipants.Count == 0)
            {
                ResolveConspiracy(succeeded: true, disruptedInOmen: _phase == WorldEventPhase.Omen);
            }
        }

        private void OnQuestAccepted(UiAcceptDefenseQuestRequestEvent evt)
        {
            if (_phase == WorldEventPhase.Inactive) return;
            if (!string.IsNullOrEmpty(evt.ConspiracyId) && evt.ConspiracyId != _activeConspiracyId) return;
            _questAccepted = true;
            _stateStore.SetActiveConspiracyState(
                _activeConspiracyId,
                _phase,
                _targetZoneName,
                _questGiverKey,
                _omenSummary,
                _phaseTimer,
                true);
        }

        private void ResolveConspiracy(bool succeeded, bool disruptedInOmen)
        {
            string finishedId = _activeConspiracyId;
            _phase = WorldEventPhase.Inactive;
            _activeConspiracyId = string.Empty;
            _phaseTimer = 0f;
            _cooldownTimer = EventCooldownSeconds;
            _conspiracyParticipants.Clear();

            string summary;
            if (succeeded)
            {
                ApplyMetricDelta(WorldMetricType.VillageProsperity, disruptedInOmen ? 6f : 4f);
                ApplyMetricDelta(WorldMetricType.VillageDefenseReadiness, 5f);
                ApplyMetricDelta(WorldMetricType.EvilNpcActivity, -10f);
                ApplyMetricDelta(WorldMetricType.BeastTidePressure, -8f);
                _stateStore.AddKarmaFlag(disruptedInOmen ? "karma_disrupted_conspiracy" : "karma_defended_village");
                summary = disruptedInOmen
                    ? $"成功於預兆期瓦解邪修與凶獸合謀，{_targetZoneName}安然無恙！"
                    : $"成功擊退邪修與凶獸聯軍進攻，守住了{_targetZoneName}！";
            }
            else
            {
                ApplyMetricDelta(WorldMetricType.VillageProsperity, -12f);
                ApplyMetricDelta(WorldMetricType.VillageDefenseReadiness, -10f);
                ApplyMetricDelta(WorldMetricType.EvilNpcActivity, 8f);
                ApplyMetricDelta(WorldMetricType.BeastTidePressure, 6f);
                summary = $"{_targetZoneName}防線遭合謀聯軍突破，村落繁榮度下降！";
            }

            _stateStore.SetActiveConspiracyState(string.Empty, WorldEventPhase.Inactive, string.Empty, string.Empty, string.Empty, 0f, false);

            _eventBus.Publish(new ConspiracyResolvedEvent
            {
                ConspiracyId = finishedId,
                TargetZoneName = _targetZoneName,
                Succeeded = succeeded,
                DisruptedInOmen = disruptedInOmen,
                Summary = summary
            });
        }

        private void ApplyMetricDelta(WorldMetricType metric, float delta)
        {
            float oldVal = _stateStore.Snapshot.GetWorldMetric(metric);
            float newVal = _stateStore.ModifyWorldMetric(metric, delta);
            if (Math.Abs(newVal - oldVal) > 0.001f)
            {
                _eventBus.Publish(new WorldMetricChangedEvent
                {
                    Metric = metric,
                    OldValue = oldVal,
                    NewValue = newVal
                });
            }
        }
    }
}
