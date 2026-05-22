using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class GroundChunkRouteTrigger2D : MonoBehaviour
    {
        public enum TriggerKind
        {
            Enter,
            Exit
        }

        [SerializeField] private GroundChunkTriggerRelay2D relay;
        [SerializeField] private TriggerKind triggerKind;

        public void Configure(GroundChunkTriggerRelay2D relay, TriggerKind triggerKind)
        {
            this.relay = relay;
            this.triggerKind = triggerKind;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (relay == null || !IsTrainCollider(other))
            {
                return;
            }

            relay.NotifyTrigger(triggerKind, other.name);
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
