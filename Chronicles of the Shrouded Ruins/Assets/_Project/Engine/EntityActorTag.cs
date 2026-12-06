using ShroudedRuins.Core;
using ShroudedRuins.Data;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Engine
{
    public enum ActorRole
    {
        Player = 0,
        Beast = 1,
        Npc = 2,
        LiuShen = 3
    }

    /// <summary>
    /// Sole bridge between Unity 3D GameObjects and pure logic EntityIds.
    /// </summary>
    public sealed class EntityActorTag : MonoBehaviour
    {
        [SerializeField] private bool isPlayer;
        [SerializeField] private ActorRole role = ActorRole.Beast;
        [SerializeField] private int realmLevel = 1;
        [SerializeField] private string npcKey;
        [SerializeField] private string displayName;
        [SerializeField] private Transform lockOnPoint;
        [SerializeField] private DispositionAlignment disposition = DispositionAlignment.Neutral;
        [SerializeField] private BeastIntelligenceTier intelligenceTier = BeastIntelligenceTier.Feral;

        public EntityId Id { get; private set; }
        public bool IsPlayer => isPlayer || role == ActorRole.Player;
        public ActorRole Role => isPlayer ? ActorRole.Player : role;
        public int RealmLevel => realmLevel;
        public string NpcKey => npcKey;
        public string DisplayName => displayName;
        public Transform LockOnPoint => lockOnPoint != null ? lockOnPoint : transform;
        public DispositionAlignment Disposition => disposition;
        public BeastIntelligenceTier IntelligenceTier => intelligenceTier;

        private void Awake()
        {
            if (!Id.IsValid && GameRuntimeContext.Instance != null)
            {
                Id = GameRuntimeContext.Instance.AllocateEntityId();
            }
        }

        public void AssignEntityId(EntityId id) => Id = id;
        public void SetRealmLevel(int level) => realmLevel = Mathf.Max(0, level);

        public void ConfigureActor(ActorRole actorRole, int realm, string key = "", string name = "")
        {
            role = actorRole;
            isPlayer = actorRole == ActorRole.Player;
            realmLevel = Mathf.Max(0, realm);
            npcKey = key;
            displayName = name;
        }

        public void ConfigureEcology(DispositionAlignment align, BeastIntelligenceTier tier = BeastIntelligenceTier.Feral)
        {
            disposition = align;
            intelligenceTier = tier;
        }
    }
}
