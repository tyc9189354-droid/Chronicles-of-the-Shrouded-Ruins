using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShroudedRuins.Data
{
    [Serializable]
    public class KarmaChoice
    {
        public string ChoiceText;
        public int AffinityDelta;
        public string GrantedKarmaFlag;
        public string RewardItemId;
    }

    [CreateAssetMenu(fileName = "KarmaEvent_", menuName = "ShroudedRuins/Data/Karma Event")]
    public class KarmaEventSO : IdentifiableSO
    {
        [SerializeField] private string npcId;
        [SerializeField] private ConditionDefinition triggerCondition = new ConditionDefinition();
        [SerializeField] private List<KarmaChoice> choices = new List<KarmaChoice>();

        public string NpcId => npcId;
        public ConditionDefinition TriggerCondition => triggerCondition;
        public IReadOnlyList<KarmaChoice> Choices => choices;
    }
}
