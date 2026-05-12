using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class GroundChunkTravelBannerTrigger2D : MonoBehaviour
    {
        [SerializeField] private GroundChunkTravelBanner2D owner;
        [SerializeField] private GroundChunkTravelBanner2D.TriggerKind triggerKind;

        public void Configure(GroundChunkTravelBanner2D owner, GroundChunkTravelBanner2D.TriggerKind triggerKind)
        {
            this.owner = owner;
            this.triggerKind = triggerKind;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (owner == null || !IsTrainCollider(other))
            {
                return;
            }

            owner.Show(triggerKind);
        }

        private static bool IsTrainCollider(Collider2D collider)
        {
            if (collider == null)
            {
                return false;
            }

            return collider.GetComponentInParent<TrainRuntimeController2D>() != null
                || collider.GetComponentInParent<TrainHealth2D>() != null
                || collider.GetComponentInParent<TrainCarHealth2D>() != null;
        }
    }
}
