using System.Collections.Generic;
using UnityEngine;

namespace ShroudedRuins.Data
{
    [CreateAssetMenu(fileName = "WorldNode_", menuName = "ShroudedRuins/Data/World Node")]
    public class WorldNodeSO : IdentifiableSO
    {
        [SerializeField] private EraRealm eraRealm;
        [SerializeField] private string sceneName;
        [SerializeField] private bool isForbiddenZone;
        [SerializeField] private Vector3 starMapPosition;
        [SerializeField] private List<string> connectedNodeIds = new List<string>();
        [SerializeField] private ConditionDefinition unlockCondition = new ConditionDefinition();

        public EraRealm EraRealm => eraRealm;
        public string SceneName => sceneName;
        public bool IsForbiddenZone => isForbiddenZone;
        public Vector3 StarMapPosition => starMapPosition;
        public IReadOnlyList<string> ConnectedNodeIds => connectedNodeIds;
        public ConditionDefinition UnlockCondition => unlockCondition;
    }
}
