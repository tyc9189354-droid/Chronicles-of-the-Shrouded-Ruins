using ShroudedRuins.Core;
using ShroudedRuins.Data;
using UnityEngine;

namespace ShroudedRuins.Engine
{
    /// <summary>
    /// 3D world pickup for cross-world cultivation manuals (亂古法／秘境法／進化路).
    /// Unlocks the corresponding cultivation path when the player approaches.
    /// </summary>
    public sealed class WorldManualPickup : MonoBehaviour
    {
        [SerializeField] private CultivationPathType unlockPath = CultivationPathType.MiJing;
        [SerializeField] private string manualItemId = "item_manual_mijing";
        [SerializeField] private string manualTitle = "《秘境法・古經玉簡》";
        [SerializeField] private float pickupRadius = 2.8f;

        private Transform _playerTransform;
        private bool _collected;

        public void Configure(CultivationPathType path, string itemId, string title)
        {
            unlockPath = path;
            manualItemId = itemId;
            manualTitle = title;
        }

        private void Update()
        {
            if (_collected) return;

            transform.Rotate(Vector3.up, Time.deltaTime * 45f, Space.World);

            if (_playerTransform == null)
            {
                var actors = FindObjectsByType<EntityActorTag>(FindObjectsSortMode.None);
                for (int i = 0; i < actors.Length; i++)
                {
                    if (actors[i] != null && actors[i].IsPlayer)
                    {
                        _playerTransform = actors[i].transform;
                        break;
                    }
                }
            }

            if (_playerTransform == null) return;
            if (Vector3.Distance(_playerTransform.position, transform.position) <= pickupRadius)
            {
                Collect();
            }
        }

        private void Collect()
        {
            _collected = true;
            var ctx = GameRuntimeContext.Instance;
            if (ctx != null)
            {
                int currentCount = ctx.StateStore.Snapshot.GetItemCount(manualItemId);
                ctx.StateStore.SetItemCount(manualItemId, currentCount + 1);
                ctx.StateStore.UnlockCultivationPath(unlockPath);
                ctx.Bus.Publish(new CultivationManualUnlockedEvent
                {
                    Path = unlockPath,
                    ManualId = manualItemId,
                    DisplayName = manualTitle
                });
            }
            Destroy(gameObject);
        }
    }
}
