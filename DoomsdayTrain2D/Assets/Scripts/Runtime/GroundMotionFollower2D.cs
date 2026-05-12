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
            if (refs != null && refs.GroundScroller != null)
            {
                groundScroller = refs.GroundScroller;
                return;
            }

            GroundChunkScroller2D[] scrollers = Resources.FindObjectsOfTypeAll<GroundChunkScroller2D>();
            for (int i = 0; i < scrollers.Length; i++)
            {
                GroundChunkScroller2D scroller = scrollers[i];
                if (scroller != null && scroller.gameObject.scene.IsValid())
                {
                    groundScroller = scroller;
                    return;
                }
            }
        }
    }
}
