using System;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class GroundChunkScroller2D : MonoBehaviour
    {
        private static readonly Vector3 DefaultScrollDirection = new(0.8660254f, 0.5f, 0f);

        [Header("Scroll")]
        [SerializeField] private float scrollSpeed = 6f;
        [SerializeField] private Vector3 scrollDirection = new(0.8660254f, 0.5f, 0f);
        [SerializeField, Min(0.01f)] private float chunkSpacing = 100f;

        [Header("Chunk Slots")]
        [SerializeField] private Transform backChunk;
        [SerializeField] private Transform middleChunk;
        [SerializeField] private Transform frontChunk;
        [SerializeField] private bool autoDiscoverChunks = true;

        private Vector3 middleAnchorPosition;
        private float configuredScrollSpeed;
        private bool isMoving = true;
        private bool pauseAtCenterRequested;

        public event Action<Transform> FrontChunkRecycled;
        public event Action CenterReached;

        public Transform BackChunk => backChunk;
        public Transform MiddleChunk => middleChunk;
        public Transform FrontChunk => frontChunk;
        public float ScrollSpeed => scrollSpeed;
        public float ChunkSpacing => chunkSpacing;
        public Vector3 ScrollDirection => GetScrollAxis();
        public Vector3 MiddleAnchorPosition => middleAnchorPosition;
        public bool IsMoving => isMoving && scrollSpeed > 0.001f;

        private void Reset()
        {
            AutoDiscoverChunkReferences();
            SnapChunks();
        }

        private void OnValidate()
        {
            AutoDiscoverChunkReferences();
            chunkSpacing = Mathf.Max(0.01f, chunkSpacing);
            configuredScrollSpeed = Mathf.Max(0f, scrollSpeed);
            if (scrollDirection.sqrMagnitude < 0.0001f)
            {
                scrollDirection = DefaultScrollDirection;
            }

            if (!Application.isPlaying && HasValidChunks())
            {
                SnapChunks();
            }
        }

        private void Awake()
        {
            RuntimeSceneRefs2D.Register(this);
            AutoDiscoverChunkReferences();
            configuredScrollSpeed = Mathf.Max(0f, scrollSpeed);
            if (HasValidChunks())
            {
                SnapChunks();
            }
            CacheAnchor();
        }

        private void Update()
        {
            if (!HasValidChunks() || !IsMoving)
            {
                return;
            }

            Vector3 delta = GetScrollAxis() * (scrollSpeed * Time.deltaTime);
            backChunk.position += delta;
            middleChunk.position += delta;
            frontChunk.position += delta;

            float frontOffset = Vector3.Dot(frontChunk.position - middleAnchorPosition, GetScrollAxis());
            if (frontOffset >= 0f)
            {
                RecycleChunks();
                if (pauseAtCenterRequested)
                {
                    SnapChunks();
                    Pause();
                    CenterReached?.Invoke();
                }
            }
        }

        [ContextMenu("Snap Chunks")]
        public void SnapChunks()
        {
            AutoDiscoverChunkReferences();
            if (!HasValidChunks())
            {
                return;
            }

            Vector3 axis = GetScrollAxis();
            Vector3 anchor = transform.position;

            middleChunk.position = PreserveZ(anchor, middleChunk.position.z);
            backChunk.position = PreserveZ(anchor + axis * chunkSpacing, backChunk.position.z);
            frontChunk.position = PreserveZ(anchor - axis * chunkSpacing, frontChunk.position.z);

            CacheAnchor();
        }

        public void Configure(Transform back, Transform middle, Transform front, Vector3 direction, float speed)
        {
            backChunk = back;
            middleChunk = middle;
            frontChunk = front;
            scrollDirection = direction.sqrMagnitude < 0.0001f ? DefaultScrollDirection : direction.normalized;
            configuredScrollSpeed = Mathf.Max(0f, speed);
            scrollSpeed = configuredScrollSpeed;
            isMoving = configuredScrollSpeed > 0.001f;
        }

        public void SetChunkSpacing(float spacing)
        {
            chunkSpacing = Mathf.Max(0.01f, spacing);
        }

        public void Pause()
        {
            pauseAtCenterRequested = false;
            isMoving = false;
        }

        public void Resume()
        {
            configuredScrollSpeed = Mathf.Max(0f, configuredScrollSpeed);
            scrollSpeed = configuredScrollSpeed;
            pauseAtCenterRequested = false;
            isMoving = scrollSpeed > 0.001f;
        }

        public void SetScrollSpeed(float speed)
        {
            configuredScrollSpeed = Mathf.Max(0f, speed);
            scrollSpeed = configuredScrollSpeed;
            if (configuredScrollSpeed <= 0.001f)
            {
                isMoving = false;
            }
        }

        public void RequestPauseAtCenter()
        {
            pauseAtCenterRequested = true;
        }

        public void CancelPauseAtCenterRequest()
        {
            pauseAtCenterRequested = false;
        }

        private void RecycleChunks()
        {
            Vector3 axis = GetScrollAxis();
            Transform recycledBack = backChunk;
            Transform newBack = middleChunk;
            Transform newMiddle = frontChunk;

            Vector3 newFrontPosition = frontChunk.position - axis * chunkSpacing;
            recycledBack.position = PreserveZ(newFrontPosition, recycledBack.position.z);

            backChunk = newBack;
            middleChunk = newMiddle;
            frontChunk = recycledBack;

            FrontChunkRecycled?.Invoke(frontChunk);
        }

        private void AutoDiscoverChunkReferences()
        {
            if (!autoDiscoverChunks)
            {
                return;
            }

            if (backChunk == null)
            {
                backChunk = transform.Find("Chunk_Back");
            }

            if (middleChunk == null)
            {
                middleChunk = transform.Find("Chunk_Middle");
            }

            if (frontChunk == null)
            {
                frontChunk = transform.Find("Chunk_Front");
            }
        }

        private bool HasValidChunks()
        {
            return backChunk != null && middleChunk != null && frontChunk != null;
        }

        private Vector3 GetScrollAxis()
        {
            return scrollDirection.sqrMagnitude < 0.0001f ? DefaultScrollDirection : scrollDirection.normalized;
        }

        private void CacheAnchor()
        {
            middleAnchorPosition = middleChunk != null ? middleChunk.position : transform.position;
        }

        private static Vector3 PreserveZ(Vector3 position, float z)
        {
            position.z = z;
            return position;
        }
    }
}
