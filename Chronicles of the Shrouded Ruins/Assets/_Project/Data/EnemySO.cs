using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShroudedRuins.Data
{
    [Serializable]
    public struct LootDropEntry
    {
        public string ItemId;
        [Range(0f, 1f)]
        public float DropChance;
        public int MinCount;
        public int MaxCount;
    }

    [CreateAssetMenu(fileName = "Enemy_", menuName = "ShroudedRuins/Data/Enemy")]
    public class EnemySO : IdentifiableSO
    {
        [SerializeField] private float maxHealth = 120f;
        [SerializeField] private float defense = 5f;
        [SerializeField] private float moveSpeed = 4.5f;
        [SerializeField] private float aggroRadius = 15f;
        [SerializeField] private bool isSupremeBoss;
        [SerializeField] private BeastIntelligenceTier intelligenceTier = BeastIntelligenceTier.Feral;
        [SerializeField] private DispositionAlignment defaultDisposition = DispositionAlignment.Malicious;
        [SerializeField] private List<string> techniqueIds = new List<string>();
        [SerializeField] private List<LootDropEntry> lootTable = new List<LootDropEntry>();

        public float MaxHealth => maxHealth;
        public float Defense => defense;
        public float MoveSpeed => moveSpeed;
        public float AggroRadius => aggroRadius;
        public bool IsSupremeBoss => isSupremeBoss;
        public BeastIntelligenceTier IntelligenceTier => intelligenceTier;
        public DispositionAlignment DefaultDisposition => defaultDisposition;
        public IReadOnlyList<string> TechniqueIds => techniqueIds;
        public IReadOnlyList<LootDropEntry> LootTable => lootTable;
    }
}
