using System;
using ShroudedRuins.Core;

namespace ShroudedRuins.Systems
{
    /// <summary>
    /// Manages treasures, consumables, breakthrough materials, and formation media in GameStateStore.
    /// </summary>
    public sealed class InventorySystem
    {
        private readonly GameStateStore _stateStore;

        public InventorySystem(GameStateStore stateStore)
        {
            _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
        }

        public void AddItem(string itemId, int amount)
        {
            if (string.IsNullOrEmpty(itemId) || amount <= 0) return;
            int current = _stateStore.Snapshot.GetItemCount(itemId);
            _stateStore.SetItemCount(itemId, current + amount);
        }

        public bool ConsumeItem(string itemId, int amount)
        {
            if (string.IsNullOrEmpty(itemId) || amount <= 0) return false;
            int current = _stateStore.Snapshot.GetItemCount(itemId);
            if (current < amount) return false;

            _stateStore.SetItemCount(itemId, current - amount);
            return true;
        }

        public int GetItemCount(string itemId) => _stateStore.Snapshot.GetItemCount(itemId);

        public void AddTreasure(string treasureId)
        {
            _stateStore.AddTreasure(treasureId);
        }

        public bool HasTreasure(string treasureId) => _stateStore.Snapshot.HasTreasure(treasureId);
    }
}
