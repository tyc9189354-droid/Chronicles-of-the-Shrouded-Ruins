using ShroudedRuins.Core;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Engine
{
    /// <summary>
    /// Marks a 3D Collider as a damageable Hurtbox linked to an EntityId.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class HurtboxTarget : MonoBehaviour
    {
        [SerializeField] private EntityActorTag actorTag;
        private Collider _collider;

        public EntityId EntityId => actorTag != null ? actorTag.Id : EntityId.Invalid;
        public Vector3 WorldCenter => _collider != null ? _collider.bounds.center : transform.position;

        private void Awake()
        {
            _collider = GetComponent<Collider>();
            if (actorTag == null) actorTag = GetComponentInParent<EntityActorTag>();
        }

        public Vector3 ClosestPoint(Vector3 fromPosition)
        {
            return _collider != null ? _collider.ClosestPoint(fromPosition) : transform.position;
        }
    }
}
