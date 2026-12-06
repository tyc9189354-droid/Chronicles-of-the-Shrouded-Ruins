using System;
using ShroudedRuins.Data;

namespace ShroudedRuins.Core
{
    /// <summary>
    /// Evaluates unlock conditions for SealedByReincarnation techniques, world nodes, and karma events.
    /// </summary>
    public static class ConditionEvaluator
    {
        public static bool Evaluate(ConditionDefinition condition, IConditionContext context)
        {
            if (condition == null || condition.Type == ConditionType.None)
            {
                return true;
            }

            if (context == null)
            {
                return false;
            }

            switch (condition.Type)
            {
                case ConditionType.MinRealmLevel:
                    if (Enum.TryParse<CultivationPathType>(condition.TargetId, true, out var specificPath))
                    {
                        return context.GetRealmLevel(specificPath) >= condition.RequiredValue;
                    }
                    return context.GetMaxRealmLevel() >= condition.RequiredValue;

                case ConditionType.HasCultivationPath:
                    return Enum.TryParse<CultivationPathType>(condition.TargetId, true, out var path)
                           && context.HasCultivationPath(path);

                case ConditionType.HasTreasure:
                    return context.HasTreasure(condition.TargetId);

                case ConditionType.HasItem:
                    return context.GetItemCount(condition.TargetId) >= Math.Max(1, condition.RequiredValue);

                case ConditionType.KarmaFlag:
                    return context.HasKarmaFlag(condition.TargetId);

                case ConditionType.KarmaRelationMin:
                    return context.GetNpcAffinity(condition.TargetId) >= condition.RequiredValue;

                case ConditionType.All:
                    if (condition.SubConditions == null || condition.SubConditions.Count == 0) return true;
                    for (int i = 0; i < condition.SubConditions.Count; i++)
                    {
                        if (!Evaluate(condition.SubConditions[i], context)) return false;
                    }
                    return true;

                case ConditionType.Any:
                    if (condition.SubConditions == null || condition.SubConditions.Count == 0) return false;
                    for (int i = 0; i < condition.SubConditions.Count; i++)
                    {
                        if (Evaluate(condition.SubConditions[i], context)) return true;
                    }
                    return false;

                case ConditionType.WorldMetricMin:
                    return Enum.TryParse<WorldMetricType>(condition.TargetId, true, out var minMetric)
                           && context.GetWorldMetric(minMetric) >= condition.RequiredValue;

                case ConditionType.WorldMetricMax:
                    return Enum.TryParse<WorldMetricType>(condition.TargetId, true, out var maxMetric)
                           && context.GetWorldMetric(maxMetric) <= condition.RequiredValue;

                default:
                    return false;
            }
        }

        public static bool CanUnsealTechnique(TechniqueSO technique, IConditionContext context)
        {
            if (technique == null) return false;
            var aid = technique.ReincarnationAid;
            if (aid == null || !aid.RequiresAidAfterReincarnation) return true;
            return Evaluate(aid.UnlockCondition, context);
        }
    }
}
