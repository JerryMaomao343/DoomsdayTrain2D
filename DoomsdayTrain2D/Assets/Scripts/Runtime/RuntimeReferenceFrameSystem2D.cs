using System.Collections.Generic;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    public enum RuntimeReferenceFrame2D
    {
        None = 0,
        Ground = 10,
        Train = 20
    }

    public sealed class RuntimeReferenceFrameSystem2D : MonoBehaviour
    {
        private static RuntimeReferenceFrameSystem2D instance;

        [SerializeField] private GroundChunkScroller2D groundScroller;

        private readonly HashSet<Transform> groundObjects = new();
        private readonly List<Transform> updateBuffer = new();

        public static RuntimeReferenceFrameSystem2D Instance
        {
            get
            {
                if (instance == null)
                {
                    GameObject systemObject = new("RuntimeReferenceFrameSystem2D");
                    instance = systemObject.AddComponent<RuntimeReferenceFrameSystem2D>();
                }

                return instance;
            }
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            ResolveGroundScroller();
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        private void LateUpdate()
        {
            if (groundObjects.Count == 0)
            {
                return;
            }

            if (groundScroller == null)
            {
                ResolveGroundScroller();
            }

            if (groundScroller == null || !groundScroller.IsMoving)
            {
                return;
            }

            Vector3 delta = groundScroller.ScrollDirection * (groundScroller.ScrollSpeed * Time.deltaTime);
            if (delta.sqrMagnitude <= 0.0000001f)
            {
                return;
            }

            updateBuffer.Clear();
            foreach (Transform target in groundObjects)
            {
                updateBuffer.Add(target);
            }

            for (int i = 0; i < updateBuffer.Count; i++)
            {
                Transform target = updateBuffer[i];
                if (target == null)
                {
                    groundObjects.Remove(target);
                    continue;
                }

                target.position += delta;
            }
        }

        public static void SetFrame(Transform target, RuntimeReferenceFrame2D frame)
        {
            if (target == null)
            {
                return;
            }

            RuntimeReferenceFrameSystem2D system = Instance;
            system.ResolveGroundScroller();
            system.groundObjects.Remove(target);

            if (frame == RuntimeReferenceFrame2D.Ground && !system.IsAlreadyInGroundFrame(target))
            {
                system.groundObjects.Add(target);
            }
        }

        public static void Clear(Transform target)
        {
            if (target == null || instance == null)
            {
                return;
            }

            instance.groundObjects.Remove(target);
        }

        private void ResolveGroundScroller()
        {
            RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
            groundScroller = refs != null ? refs.GroundScroller : null;
        }

        private bool IsAlreadyInGroundFrame(Transform target)
        {
            if (target == null)
            {
                return false;
            }

            Transform parent = target.parent;
            while (parent != null)
            {
                if (IsGroundFrameTransform(parent))
                {
                    return true;
                }

                parent = parent.parent;
            }

            return false;
        }

        private bool IsGroundFrameTransform(Transform candidate)
        {
            if (candidate == null)
            {
                return false;
            }

            if (candidate.GetComponent<GroundMotionFollower2D>() != null)
            {
                return true;
            }

            if (groundObjects.Contains(candidate))
            {
                return true;
            }

            GroundChunkScroller2D candidateScroller = candidate.GetComponent<GroundChunkScroller2D>();
            if (candidateScroller != null)
            {
                return groundScroller == null || candidateScroller == groundScroller;
            }

            if (groundScroller == null)
            {
                return false;
            }

            return candidate == groundScroller.transform
                || candidate == groundScroller.BackChunk
                || candidate == groundScroller.MiddleChunk
                || candidate == groundScroller.FrontChunk;
        }
    }
}
