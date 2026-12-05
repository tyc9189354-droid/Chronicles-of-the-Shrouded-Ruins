using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShroudedRuins.Data
{
    [Serializable]
    public struct ItemStackEntry
    {
        public string ItemId;
        public int Count;
    }

    [CreateAssetMenu(fileName = "Origin_", menuName = "ShroudedRuins/Data/Origin")]
    public class OriginSO : IdentifiableSO
    {
        [SerializeField] private EraRealm startingEra = EraRealm.DaHuang;
        [SerializeField] private float baseLifespanYears = 100f;
        [SerializeField] private List<StatModifier> baseModifiers = new List<StatModifier>();
        [SerializeField] private List<ItemStackEntry> startingItems = new List<ItemStackEntry>();

        public EraRealm StartingEra => startingEra;
        public float BaseLifespanYears => baseLifespanYears;
        public IReadOnlyList<StatModifier> BaseModifiers => baseModifiers;
        public IReadOnlyList<ItemStackEntry> StartingItems => startingItems;
    }
}
