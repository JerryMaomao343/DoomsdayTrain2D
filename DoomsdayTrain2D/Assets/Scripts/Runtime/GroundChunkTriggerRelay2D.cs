using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class GroundChunkTriggerRelay2D : MonoBehaviour
    {
        [SerializeField] private GroundChunkContentController2D owner;
        [SerializeField] private Transform chunk;
        [SerializeField] private string groundName;

        public void Configure(GroundChunkContentController2D owner, Transform chunk, string groundName)
        {
            this.owner = owner;
            this.chunk = chunk;
            this.groundName = groundName;
        }

        public void NotifyTrigger(GroundChunkRouteTrigger2D.TriggerKind triggerKind, string colliderName)
        {
            if (owner == null)
            {
                return;
            }

            owner.NotifyGroundTrigger(triggerKind, chunk, groundName, colliderName);
        }
    }
}
