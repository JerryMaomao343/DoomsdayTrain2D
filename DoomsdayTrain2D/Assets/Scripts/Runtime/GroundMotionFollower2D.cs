using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    public sealed class GroundMotionFollower2D : MonoBehaviour
    {
        private GroundChunkScroller2D groundScroller;

        private void Awake()
        {
            ResolveGroundScroller();
        }

        private void Update()
        {
            if (groundScroller == null)
            {
                ResolveGroundScroller();
            }

            if (groundScroller == null || !groundScroller.IsMoving)
            {
                return;
            }

            transform.position += groundScroller.ScrollDirection * (groundScroller.ScrollSpeed * Time.deltaTime);
        }

        private void ResolveGroundScroller()
        {
            RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
            groundScroller = refs != null ? refs.GroundScroller : null;
        }
    }
}
