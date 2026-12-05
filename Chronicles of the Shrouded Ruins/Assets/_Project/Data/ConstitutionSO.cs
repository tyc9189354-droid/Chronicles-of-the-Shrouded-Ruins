using System.Collections.Generic;
using UnityEngine;

namespace ShroudedRuins.Data
{
    [CreateAssetMenu(fileName = "Constitution_", menuName = "ShroudedRuins/Data/Constitution")]
    public class ConstitutionSO : IdentifiableSO
    {
        [Range(1, 5)]
        [SerializeField] private int rarityTier = 1;
        [SerializeField] private float cultivationSpeedMultiplier = 1f;
        [SerializeField] private float tribulationResistance = 0f;
        [SerializeField] private List<StatModifier> passiveModifiers = new List<StatModifier>();

        public int RarityTier => rarityTier;
        public float CultivationSpeedMultiplier => cultivationSpeedMultiplier;
        public float TribulationResistance => tribulationResistance;
        public IReadOnlyList<StatModifier> PassiveModifiers => passiveModifiers;
    }
}
