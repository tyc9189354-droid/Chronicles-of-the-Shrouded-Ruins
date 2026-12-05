using ShroudedRuins.Core;
using ShroudedRuins.Engine;
using UnityEngine;

namespace ShroudedRuins.View
{
    /// <summary>
    /// Subscribes to EventBus to trigger 3D spatial audio at event world positions.
    /// </summary>
    public sealed class SpatialAudioController : MonoBehaviour
    {
        [SerializeField] private AudioClip hitClip;
        [SerializeField] private AudioClip formationClip;
        [SerializeField] private AudioClip tribulationClip;

        private void Start()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return;
            ctx.Bus.Subscribe<HitResolvedEvent>(OnHitResolved);
            ctx.Bus.Subscribe<FormationPlacedEvent>(OnFormationPlaced);
            ctx.Bus.Subscribe<TribulationLightningTelegraphEvent>(OnLightningTelegraph);
        }

        private void OnDestroy()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return;
            ctx.Bus.Unsubscribe<HitResolvedEvent>(OnHitResolved);
            ctx.Bus.Unsubscribe<FormationPlacedEvent>(OnFormationPlaced);
            ctx.Bus.Unsubscribe<TribulationLightningTelegraphEvent>(OnLightningTelegraph);
        }

        private void OnHitResolved(HitResolvedEvent evt)
        {
            if (hitClip != null) AudioSource.PlayClipAtPoint(hitClip, evt.HitPoint);
        }

        private void OnFormationPlaced(FormationPlacedEvent evt)
        {
            if (formationClip != null) AudioSource.PlayClipAtPoint(formationClip, evt.Center);
        }

        private void OnLightningTelegraph(TribulationLightningTelegraphEvent evt)
        {
            if (tribulationClip != null) AudioSource.PlayClipAtPoint(tribulationClip, evt.StrikePosition);
        }
    }
}
