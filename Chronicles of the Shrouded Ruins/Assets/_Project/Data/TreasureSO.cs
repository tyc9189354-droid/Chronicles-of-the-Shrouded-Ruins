using System.Collections.Generic;
using UnityEngine;

namespace ShroudedRuins.Data
{
    [CreateAssetMenu(fileName = "Treasure_", menuName = "ShroudedRuins/Data/Treasure")]
    public class TreasureSO : IdentifiableSO
    {
        [Range(1, 9)]
        [SerializeField] private int grade = 1;
        [SerializeField] private bool canBeInheritedInSamsara = true;
        [SerializeField] private string grantedTechniqueId;
        [SerializeField] private List<StatModifier> passiveModifiers = new List<StatModifier>();

        public int Grade => grade;
        public bool CanBeInheritedInSamsara => canBeInheritedInSamsara;
        public string GrantedTechniqueId => grantedTechniqueId;
        public IReadOnlyList<StatModifier> PassiveModifiers => passiveModifiers;
    }
}
