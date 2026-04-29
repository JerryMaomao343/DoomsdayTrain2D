using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider2D))]
    public sealed class EnemyMover2D : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float moveSpeed = 1.5f;
        [SerializeField] private Transform targetTrain;
        [SerializeField] private GroundChunkScroller2D groundScroller;
        [SerializeField] private bool inheritGroundMotion = true;
        [SerializeField, Min(0f)] private float groundMotionMultiplier = 1f;
        [SerializeField, Min(0.01f)] private float destroyDistance = 24f;

        public Transform TargetTrain => targetTrain;
        public float MoveSpeed => moveSpeed;
        public Vector2 CurrentVelocity { get; private set; }

        private void Awake()
        {
            ResolveTargetIfNeeded();
        }

        private void OnEnable()
        {
            ResolveTargetIfNeeded();
        }

        private void Update()
        {
            if (targetTrain == null)
            {
                CurrentVelocity = Vector2.zero;
                return;
            }

            Vector3 previousPosition = transform.position;
            Vector3 targetPosition = targetTrain.position;
            Vector3 toTarget = targetPosition - transform.position;
            toTarget.z = 0f;

            float distance = toTarget.magnitude;
            if (distance > destroyDistance)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 nextPosition = transform.position + GetGroundMotionDelta();
            if (distance <= 0.001f || moveSpeed <= 0.001f)
            {
                nextPosition.z = transform.position.z;
                transform.position = nextPosition;
                UpdateCurrentVelocity(previousPosition);
                return;
            }

            Vector3 toTargetAfterGround = targetPosition - nextPosition;
            toTargetAfterGround.z = 0f;
            if (toTargetAfterGround.sqrMagnitude > 0.000001f)
            {
                nextPosition += toTargetAfterGround.normalized * Mathf.Min(moveSpeed * Time.deltaTime, toTargetAfterGround.magnitude);
            }

            nextPosition.z = transform.position.z;
            transform.position = nextPosition;
            UpdateCurrentVelocity(previousPosition);
        }

        public void SetTarget(Transform trainTarget)
        {
            targetTrain = trainTarget;
        }

        public void SetGroundScroller(GroundChunkScroller2D scroller)
        {
            groundScroller = scroller;
        }

        public void SetDestroyDistance(float distance)
        {
            destroyDistance = Mathf.Max(0.01f, distance);
        }

        public void ApplyGroundMotionOnly()
        {
            Vector3 previousPosition = transform.position;
            Vector3 nextPosition = transform.position + GetGroundMotionDelta();
            nextPosition.z = transform.position.z;
            transform.position = nextPosition;
            UpdateCurrentVelocity(previousPosition);
        }

        private Vector3 GetGroundMotionDelta()
        {
            if (!inheritGroundMotion || groundScroller == null || !groundScroller.IsMoving)
            {
                return Vector3.zero;
            }

            return groundScroller.ScrollDirection * (groundScroller.ScrollSpeed * groundMotionMultiplier * Time.deltaTime);
        }

        private void UpdateCurrentVelocity(Vector3 previousPosition)
        {
            CurrentVelocity = Time.deltaTime > 0.000001f
                ? ((Vector2)(transform.position - previousPosition)) / Time.deltaTime
                : Vector2.zero;
        }

        private void ResolveTargetIfNeeded()
        {
            if (targetTrain == null)
            {
                TrainRuntimeController2D train = ResolveTrainController();
                if (train != null)
                {
                    targetTrain = train.transform;
                }
            }

            groundScroller ??= ResolveGroundScroller();
        }

        private static GroundChunkScroller2D ResolveGroundScroller()
        {
            GroundChunkScroller2D[] scrollers = Resources.FindObjectsOfTypeAll<GroundChunkScroller2D>();
            for (int i = 0; i < scrollers.Length; i++)
            {
                GroundChunkScroller2D scroller = scrollers[i];
                if (scroller != null && scroller.gameObject.scene.IsValid())
                {
                    return scroller;
                }
            }

            return null;
        }

        private static TrainRuntimeController2D ResolveTrainController()
        {
            TrainRuntimeController2D[] trains = Resources.FindObjectsOfTypeAll<TrainRuntimeController2D>();
            for (int i = 0; i < trains.Length; i++)
            {
                TrainRuntimeController2D train = trains[i];
                if (train != null && train.gameObject.scene.IsValid())
                {
                    return train;
                }
            }

            return null;
        }
    }
}
