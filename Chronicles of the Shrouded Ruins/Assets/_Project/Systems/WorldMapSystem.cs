using System;
using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;

namespace ShroudedRuins.Systems
{
    /// <summary>
    /// Manages the 3D Star Map nodes across DaHuang, Beidou, and Kunlun.
    /// </summary>
    public sealed class WorldMapSystem
    {
        private readonly EventBus _eventBus;
        private readonly GameStateStore _stateStore;
        private readonly Dictionary<string, WorldNodeSO> _nodes = new Dictionary<string, WorldNodeSO>();

        public WorldMapSystem(EventBus eventBus, GameStateStore stateStore, IEnumerable<WorldNodeSO> initialNodes = null)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));

            if (initialNodes != null)
            {
                foreach (var n in initialNodes) RegisterNode(n);
            }
        }

        public void RegisterNode(WorldNodeSO node)
        {
            if (node != null && !string.IsNullOrEmpty(node.Id))
            {
                _nodes[node.Id] = node;
            }
        }

        public bool CanTravelTo(string targetNodeId)
        {
            if (string.IsNullOrEmpty(targetNodeId) || !_nodes.TryGetValue(targetNodeId, out var target)) return false;

            string currentId = _stateStore.Snapshot.CurrentNodeId;
            if (!string.IsNullOrEmpty(currentId) && _nodes.TryGetValue(currentId, out var current))
            {
                bool connected = false;
                if (current.ConnectedNodeIds != null)
                {
                    for (int i = 0; i < current.ConnectedNodeIds.Count; i++)
                    {
                        if (current.ConnectedNodeIds[i] == targetNodeId)
                        {
                            connected = true;
                            break;
                        }
                    }
                }
                if (!connected) return false;
            }

            return ConditionEvaluator.Evaluate(target.UnlockCondition, _stateStore.Snapshot);
        }

        public bool TravelTo(string targetNodeId)
        {
            if (!CanTravelTo(targetNodeId)) return false;

            var target = _nodes[targetNodeId];
            string fromId = _stateStore.Snapshot.CurrentNodeId;

            _stateStore.SetIdentity(
                _stateStore.Snapshot.OriginId,
                _stateStore.Snapshot.ConstitutionId,
                target.EraRealm,
                target.Id,
                _stateStore.Snapshot.LifespanRemainingYears);

            _eventBus.Publish(new WorldNodeTravelRequestedEvent
            {
                FromNodeId = fromId,
                TargetNodeId = target.Id,
                TargetEra = target.EraRealm,
                SceneName = target.SceneName
            });
            return true;
        }
    }
}
