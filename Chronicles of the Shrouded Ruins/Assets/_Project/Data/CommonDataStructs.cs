using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShroudedRuins.Data
{
    [Serializable]
    public struct StatModifier
    {
        public StatType Stat;
        public ModifierOp Operation;
        public float Value;
        public string SourceId;

        public StatModifier(StatType stat, ModifierOp operation, float value, string sourceId = "")
        {
            Stat = stat;
            Operation = operation;
            Value = value;
            SourceId = sourceId;
        }
    }

    [Serializable]
    public class ConditionDefinition
    {
        public ConditionType Type = ConditionType.None;
        public string TargetId;
        public int RequiredValue;
        [SerializeReference]
        public List<ConditionDefinition> SubConditions = new List<ConditionDefinition>();
    }
}
