using System;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class GroundChunkScroller2D : MonoBehaviour
    {
        private static readonly Vector3 DefaultScrollDirection = new(0.8660254f, 0.5f, 0f);
        private const float MovingThreshold = 0.001f;

        [Header("Scroll")]
        [SerializeField] private float scrollSpeed = 6f;
        [SerializeField] private Vector3 scrollDirection = new(0.8660254f, 0.5f, 0f);
        [SerializeField, Min(0.01f)] private float chunkSpacing = 100f;

        [Header("Dynamics")]
        [SerializeField, Min(0.01f)] private float startStopDuration = 1f;

        [Header("Chunk Slots")]
        [SerializeField] private Transform backChunk;
        [SerializeField] private Transform middleChunk;
        [SerializeField] private Transform frontChunk;
        [SerializeField] private bool autoDiscoverChunks = true;

        private Vector3 middleAnchorPosition;
        private float currentScrollSpeed;
        private float targetScrollSpeed;
        private float referenceScrollSpeed;
        private bool motionRequested = true;
        private bool pauseAtCenterRequested;
        private bool brakingToCenter;
        private float centerBrakeRate;
        private TrainCarShakeController2D shakeController;

        public event Action<Transform> FrontChunkRecycled;
        public event Action CenterReached;

        public Transform BackChunk => backChunk;
        public Transform MiddleChunk => middleChunk;
        public Transform FrontChunk => frontChunk;
        public float ScrollSpeed => currentScrollSpeed;
        public float ConfiguredScrollSpeed => scrollSpeed;
        public float StartStopDuration => startStopDuration;
        public float ChunkSpacing => chunkSpacing;
        public Vector3 ScrollDirection => GetScrollAxis();
        public Vector3 MiddleAnchorPosition => middleAnchorPosition;
        public bool IsMoving => currentScrollSpeed > MovingThreshold;

        private void Reset()
        {
            AutoDiscoverChunkReferences();
            SnapChunks();
        }

        private void OnValidate()
        {
            AutoDiscoverChunkReferences();
            scrollSpeed = Mathf.Max(0f, scrollSpeed);
            chunkSpacing = Mathf.Max(0.01f, chunkSpacing);
            startStopDuration = Mathf.Max(0.01f, startStopDuration);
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
            scrollSpeed = Mathf.Max(0f, scrollSpeed);
            currentScrollSpeed = scrollSpeed;
            targetScrollSpeed = scrollSpeed;
            referenceScrollSpeed = Mathf.Max(0.01f, scrollSpeed);
            motionRequested = scrollSpeed > MovingThreshold;
            if (HasValidChunks())
            {
                SnapChunks();
            }
            CacheAnchor();
        }

        private void Update()
        {
            UpdateCenterBrakeState();
            UpdateMotion(Time.deltaTime);
            PushRuntimeOutputs();

            if (brakingToCenter && currentScrollSpeed <= MovingThreshold)
            {
                SnapChunks();
                StopImmediateInternal(clearPauseRequest: true);
                CenterReached?.Invoke();
                return;
            }

            if (!HasValidChunks() || currentScrollSpeed <= MovingThreshold)
            {
                return;
            }

            Vector3 delta = GetScrollAxis() * (currentScrollSpeed * Time.deltaTime);
            backChunk.position += delta;
            middleChunk.position += delta;
            frontChunk.position += delta;

            float frontOffset = Vector3.Dot(frontChunk.position - middleAnchorPosition, GetScrollAxis());
            if (frontOffset >= 0f)
            {
                RecycleChunks();
            }
        }

        private void OnDisable()
        {
            PushRuntimeOutputs(0f);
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
            scrollSpeed = Mathf.Max(0f, speed);
            currentScrollSpeed = scrollSpeed;
            targetScrollSpeed = scrollSpeed;
            referenceScrollSpeed = Mathf.Max(referenceScrollSpeed, Mathf.Max(0.01f, scrollSpeed));
            motionRequested = scrollSpeed > MovingThreshold;
        }

        public void SetChunkSpacing(float spacing)
        {
            chunkSpacing = Mathf.Max(0.01f, spacing);
        }

        public void Pause()
        {
            pauseAtCenterRequested = false;
            motionRequested = false;
            targetScrollSpeed = 0f;
            brakingToCenter = false;
        }

        public void Resume()
        {
            pauseAtCenterRequested = false;
            motionRequested = scrollSpeed > MovingThreshold;
            targetScrollSpeed = motionRequested ? scrollSpeed : 0f;
            brakingToCenter = false;
        }

        public void SetScrollSpeed(float speed)
        {
            scrollSpeed = Mathf.Max(0f, speed);
            referenceScrollSpeed = Mathf.Max(referenceScrollSpeed, Mathf.Max(0.01f, scrollSpeed));
            if (motionRequested)
            {
                targetScrollSpeed = scrollSpeed;
            }

            if (scrollSpeed <= MovingThreshold)
            {
                motionRequested = false;
                pauseAtCenterRequested = false;
                targetScrollSpeed = 0f;
                brakingToCenter = false;
            }
        }

        public void RequestPauseAtCenter()
        {
            if (!HasValidChunks() || currentScrollSpeed <= MovingThreshold)
            {
                StopImmediateInternal(clearPauseRequest: true);
                CenterReached?.Invoke();
                return;
            }

            pauseAtCenterRequested = true;
            brakingToCenter = false;
        }

        public void CancelPauseAtCenterRequest()
        {
            pauseAtCenterRequested = false;
            brakingToCenter = false;
        }

        public void StopImmediate()
        {
            StopImmediateInternal(clearPauseRequest: true);
            PushRuntimeOutputs();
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

        private void UpdateMotion(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            float step = brakingToCenter
                ? centerBrakeRate * deltaTime
                : referenceScrollSpeed / startStopDuration * deltaTime;
            currentScrollSpeed = Mathf.MoveTowards(currentScrollSpeed, targetScrollSpeed, step);
        }

        private void UpdateCenterBrakeState()
        {
            if (!pauseAtCenterRequested || brakingToCenter || currentScrollSpeed <= MovingThreshold)
            {
                return;
            }

            float remainingDistance = ResolveDistanceToCenter();
            float requiredBrakeDistance = currentScrollSpeed * startStopDuration * 0.5f;
            if (remainingDistance > requiredBrakeDistance)
            {
                return;
            }

            brakingToCenter = true;
            motionRequested = false;
            targetScrollSpeed = 0f;
            centerBrakeRate = Mathf.Max(currentScrollSpeed / startStopDuration, MovingThreshold);
        }

        private float ResolveDistanceToCenter()
        {
            if (!HasValidChunks())
            {
                return 0f;
            }

            return Mathf.Max(0f, -Vector3.Dot(frontChunk.position - middleAnchorPosition, GetScrollAxis()));
        }

        private void PushRuntimeOutputs()
        {
            PushRuntimeOutputs(ResolveMotionBlend());
        }

        private void PushRuntimeOutputs(float blend)
        {
            float clampedBlend = Mathf.Clamp01(blend);
            RuntimeAudioSystem2D.SetRailwaySpeed(clampedBlend);
            ResolveShakeController()?.SetMotionBlend(clampedBlend);
        }

        private float ResolveMotionBlend()
        {
            float referenceSpeed = Mathf.Max(0.01f, referenceScrollSpeed);
            return currentScrollSpeed <= MovingThreshold ? 0f : currentScrollSpeed / referenceSpeed;
        }

        private TrainCarShakeController2D ResolveShakeController()
        {
            if (shakeController != null)
            {
                return shakeController;
            }

            RuntimeSceneRefs2D sceneRefs = RuntimeSceneRefs2D.Existing;
            TrainRuntimeController2D trainController = sceneRefs != null ? sceneRefs.TrainController : null;
            if (trainController != null)
            {
                shakeController = trainController.GetComponent<TrainCarShakeController2D>();
            }

            return shakeController;
        }

        private void StopImmediateInternal(bool clearPauseRequest)
        {
            currentScrollSpeed = 0f;
            targetScrollSpeed = 0f;
            motionRequested = false;
            brakingToCenter = false;
            centerBrakeRate = 0f;
            if (clearPauseRequest)
            {
                pauseAtCenterRequested = false;
            }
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
