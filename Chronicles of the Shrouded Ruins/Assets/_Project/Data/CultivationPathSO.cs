using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShroudedRuins.Data
{
    [Serializable]
    public struct RealmTierConfig
    {
        public string RealmName;
        public int RealmLevel;
        public float RequiredCultivationExp;
        public float LifespanBonusYears;
        public int TribulationWaveCount;
        public float TribulationDamageMultiplier;
    }

    [CreateAssetMenu(fileName = "CultivationPath_", menuName = "ShroudedRuins/Data/Cultivation Path")]
    public class CultivationPathSO : IdentifiableSO
    {
        [SerializeField] private CultivationPathType pathType;
        [SerializeField] private List<RealmTierConfig> tiers = new List<RealmTierConfig>();

        public CultivationPathType PathType => pathType;
        public IReadOnlyList<RealmTierConfig> Tiers => tiers;
    }
}
