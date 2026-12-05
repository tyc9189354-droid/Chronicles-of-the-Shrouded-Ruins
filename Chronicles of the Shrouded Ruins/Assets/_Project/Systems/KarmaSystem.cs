using System;
using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;

namespace ShroudedRuins.Systems
{
    public enum NpcAttitude
    {
        Hostile = -1,
        Neutral = 0,
        Friendly = 1
    }

    /// <summary>
    /// Pure C# Karma & NPC relationship system (Shi Hao, Ye Fan, Chu Feng, Forbidden Zones).
    /// </summary>
    public sealed class KarmaSystem
    {
        private readonly EventBus _eventBus;
        private readonly GameStateStore _stateStore;

        public KarmaSystem(EventBus eventBus, GameStateStore stateStore)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
        }

        public NpcAttitude GetAttitude(string npcId)
        {
            int affinity = _stateStore.Snapshot.GetNpcAffinity(npcId);
            if (affinity >= 20) return NpcAttitude.Friendly;
            if (affinity <= -20) return NpcAttitude.Hostile;
            return NpcAttitude.Neutral;
        }

        public bool CanTriggerEvent(KarmaEventSO karmaEvent)
        {
            if (karmaEvent == null) return false;
            return ConditionEvaluator.Evaluate(karmaEvent.TriggerCondition, _stateStore.Snapshot);
        }

        public bool ApplyChoice(KarmaEventSO karmaEvent, int choiceIndex)
        {
            if (karmaEvent == null || karmaEvent.Choices == null) return false;
            if (choiceIndex < 0 || choiceIndex >= karmaEvent.Choices.Count) return false;

            var choice = karmaEvent.Choices[choiceIndex];
            int currentAffinity = _stateStore.Snapshot.GetNpcAffinity(karmaEvent.NpcId);
            int newAffinity = currentAffinity + choice.AffinityDelta;
            _stateStore.SetNpcAffinity(karmaEvent.NpcId, newAffinity);

            if (!string.IsNullOrEmpty(choice.GrantedKarmaFlag))
            {
                _stateStore.AddKarmaFlag(choice.GrantedKarmaFlag);
            }

            if (!string.IsNullOrEmpty(choice.RewardItemId))
            {
                int count = _stateStore.Snapshot.GetItemCount(choice.RewardItemId);
                _stateStore.SetItemCount(choice.RewardItemId, count + 1);
            }

            _eventBus.Publish(new KarmaChoiceAppliedEvent
            {
                EventId = karmaEvent.Id,
                NpcId = karmaEvent.NpcId,
                ChoiceIndex = choiceIndex,
                NewAffinity = newAffinity,
                GrantedFlag = choice.GrantedKarmaFlag
            });
            return true;
        }
    }
}
