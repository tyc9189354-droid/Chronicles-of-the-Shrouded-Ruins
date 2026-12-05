using UnityEngine;

namespace ShroudedRuins.Data
{
    [CreateAssetMenu(fileName = "Item_", menuName = "ShroudedRuins/Data/Item")]
    public class ItemSO : IdentifiableSO
    {
        [SerializeField] private ItemCategory category;
        [SerializeField] private int maxStack = 99;
        [SerializeField] private float potency = 10f;

        public ItemCategory Category => category;
        public int MaxStack => maxStack;
        public float Potency => potency;
    }
}
