using System;
using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Systems
{
    /// <summary>
    /// Pure C# achievement tracker subscribing to EventBus milestones and updating GameStateStore.
    /// </summary>
    public sealed class AchievementSystem : IDisposable
    {
        private readonly EventBus _eventBus;
        private readonly GameStateStore _stateStore;
        private EntityId _playerId;

        public AchievementSystem(EventBus eventBus, GameStateStore stateStore)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));

            _eventBus.Subscribe<EntityDefeatedEvent>(OnEntityDefeated);
            _eventBus.Subscribe<CultivationBreakthroughEvent>(OnBreakthrough);
            _eventBus.Subscribe<RiverOfTimeKarmaAlteredEvent>(OnRiverCrossing);
            _eventBus.Subscribe<OnSamsaraResetEvent>(OnSamsaraReset);
            _eventBus.Subscribe<KarmaChoiceAppliedEvent>(OnKarmaChoice);
        }

        public void Dispose()
        {
            _eventBus.Unsubscribe<EntityDefeatedEvent>(OnEntityDefeated);
            _eventBus.Unsubscribe<CultivationBreakthroughEvent>(OnBreakthrough);
            _eventBus.Unsubscribe<RiverOfTimeKarmaAlteredEvent>(OnRiverCrossing);
            _eventBus.Unsubscribe<OnSamsaraResetEvent>(OnSamsaraReset);
            _eventBus.Unsubscribe<KarmaChoiceAppliedEvent>(OnKarmaChoice);
        }

        public void SetPlayerId(EntityId playerId) => _playerId = playerId;

        private void OnEntityDefeated(EntityDefeatedEvent evt)
        {
            if (_playerId.IsValid && evt.KillerId == _playerId && evt.EntityId != _playerId)
            {
                TryUnlock("ach_first_blood");
            }
        }

        private void OnBreakthrough(CultivationBreakthroughEvent evt)
        {
            TryUnlock("ach_breakthrough");
            if (evt.Mode == BreakthroughMode.ExtremeRealm)
            {
                TryUnlock("ach_extreme_realm");
            }
        }

        private void OnRiverCrossing(RiverOfTimeKarmaAlteredEvent evt)
        {
            TryUnlock("ach_river_of_time");
        }

        private void OnSamsaraReset(OnSamsaraResetEvent evt)
        {
            TryUnlock("ach_samsara_master");
        }

        private void OnKarmaChoice(KarmaChoiceAppliedEvent evt)
        {
            if (evt.NewAffinity >= 20)
            {
                TryUnlock("ach_karma_ally");
            }
        }

        private void TryUnlock(string achievementId)
        {
            if (!_stateStore.UnlockAchievement(achievementId)) return;

            for (int i = 0; i < AchievementCatalog.All.Length; i++)
            {
                if (AchievementCatalog.All[i].Id == achievementId)
                {
                    _eventBus.Publish(new AchievementUnlockedEvent
                    {
                        AchievementId = AchievementCatalog.All[i].Id,
                        Title = AchievementCatalog.All[i].Title,
                        Description = AchievementCatalog.All[i].Description
                    });
                    break;
                }
            }
        }
    }
}
