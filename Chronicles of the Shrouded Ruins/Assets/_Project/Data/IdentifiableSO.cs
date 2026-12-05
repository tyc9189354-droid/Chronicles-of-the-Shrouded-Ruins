using UnityEngine;

namespace ShroudedRuins.Data
{
    /// <summary>
    /// Base class for all static ScriptableObject assets with a stable string Id.
    /// Never rely on Unity InstanceID for persistence.
    /// </summary>
    public abstract class IdentifiableSO : ScriptableObject
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [TextArea(2, 5)]
        [SerializeField] private string description;

        public string Id => id;
        public string DisplayName => displayName;
        public string Description => description;

        /// <summary>
        /// Assigns metadata programmatically (primarily for unit tests and asset generators).
        /// </summary>
        public void InitializeIdentity(string assetId, string name = "", string desc = "")
        {
            id = assetId;
            if (!string.IsNullOrEmpty(name)) displayName = name;
            if (!string.IsNullOrEmpty(desc)) description = desc;
        }

#if UNITY_EDITOR
        protected virtual void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                id = System.Guid.NewGuid().ToString("N");
            }
        }
#endif
    }
}
