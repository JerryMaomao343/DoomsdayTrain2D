using System.Collections.Generic;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider2D))]
    public sealed class EnemyMover2D : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float moveSpeed = 1.5f;
        [SerializeField] private Transform targetTrain;
        [SerializeField] private Transform trainRoot;
        [SerializeField] private GroundChunkScroller2D groundScroller;
        [SerializeField] private bool inheritGroundMotion = true;
        [SerializeField] private bool useParentGroundMotion = true;
        [SerializeField, Min(0f)] private float groundMotionMultiplier = 1f;
        [InspectorName("View Range")]
        [SerializeField, Min(0f)] private float acquireDistance = 18f;
        [SerializeField, Min(0.01f)] private float destroyDistance = 24f;
        [SerializeField] private bool drawViewRange = true;
        [SerializeField] private Color viewRangeGizmoColor = new(0f, 0.55f, 1f, 0.8f);

        public Transform TargetTrain => targetTrain;
        public float MoveSpeed => moveSpeed;
        public Vector2 CurrentVelocity { get; private set; }
        public Vector2 WorldVelocity { get; private set; }
        public float CurrentTargetDistance { get; private set; } = float.PositiveInfinity;
        public bool HasReachedTarget { get; private set; }
        public bool IsWeaponTargetable
        {
            get
            {
                ResolveReferences();
                return gameObject.activeInHierarchy && (enemyHealth == null || !enemyHealth.IsDead);
            }
        }
        public ITrainThreatState2D TrainThreatState
        {
            get
            {
                ResolveReferences();
                return trainThreatState;
            }
        }
        public float ThreatDistanceToTrain
        {
            get
            {
                if (IsImmediateTrainThreat())
                {
                    return 0f;
                }

                if (HasReachedTarget)
                {
                    return 0f;
                }

                if (!float.IsInfinity(CurrentTargetDistance))
                {
                    return Mathf.Max(0f, CurrentTargetDistance);
                }

                Transform target = targetTrain != null ? targetTrain : trainRoot;
                if (target == null)
                {
                    return float.PositiveInfinity;
                }

                Vector3 toTarget = target.position - transform.position;
                toTarget.z = 0f;
                return toTarget.magnitude;
            }
        }

        private Vector3 previousWorldPosition;
        private bool hasWorldVelocitySample;
        private EnemyHealth2D enemyHealth;
        private ITrainThreatState2D trainThreatState;
        private bool hasResolvedTrainThreatState;

        private void Awake()
        {
            ResolveReferences();
            ResolveTargetIfNeeded();
        }

        private void OnEnable()
        {
            ResolveReferences();
            ResolveTargetIfNeeded();
            previousWorldPosition = transform.position;
            WorldVelocity = Vector2.zero;
            hasWorldVelocitySample = true;
            SceneYSortBootstrap2D.ConfigureEnemy(this);
        }

        private void LateUpdate()
        {
            UpdateWorldVelocitySample();
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawViewRange)
            {
                return;
            }

            Color previousColor = Gizmos.color;
            Gizmos.color = viewRangeGizmoColor;
            Gizmos.DrawWireSphere(transform.position, Mathf.Max(0f, acquireDistance));
            Gizmos.color = previousColor;
        }

        private void Update()
        {
            if (targetTrain == null)
            {
                UpdateWaitingForTrain();
                return;
            }

            Vector3 previousPosition = transform.position;
            Vector3 targetPosition = targetTrain.position;
            Vector3 toTarget = targetPosition - transform.position;
            toTarget.z = 0f;

            float distance = toTarget.magnitude;
            CurrentTargetDistance = distance;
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
                CurrentTargetDistance = 0f;
                HasReachedTarget = true;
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
            UpdateTargetDistance();
        }

        public void SetTarget(Transform trainTarget)
        {
            targetTrain = trainTarget;
        }

        public void ClearTarget()
        {
            targetTrain = null;
            CurrentTargetDistance = float.PositiveInfinity;
            HasReachedTarget = false;
        }

        public void SetTrainRoot(Transform value)
        {
            trainRoot = value;
            if (targetTrain == trainRoot)
            {
                targetTrain = null;
            }
        }

        public void SetGroundScroller(GroundChunkScroller2D scroller)
        {
            groundScroller = scroller;
        }

        public void SetUseParentGroundMotion(bool value)
        {
            useParentGroundMotion = value;
        }

        public void SetAcquireDistance(float distance)
        {
            acquireDistance = Mathf.Max(0f, distance);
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
            if (useParentGroundMotion || !inheritGroundMotion || groundScroller == null || !groundScroller.IsMoving)
            {
                return Vector3.zero;
            }

            return groundScroller.ScrollDirection * (groundScroller.ScrollSpeed * groundMotionMultiplier * Time.deltaTime);
        }

        private void UpdateWaitingForTrain()
        {
            Vector3 previousPosition = transform.position;
            Vector3 nextPosition = transform.position + GetGroundMotionDelta();
            nextPosition.z = transform.position.z;
            transform.position = nextPosition;
            UpdateCurrentVelocity(previousPosition);

            Transform root = GetTrainRoot();
            if (root == null)
            {
                CurrentTargetDistance = float.PositiveInfinity;
                HasReachedTarget = false;
                return;
            }

            Vector3 toTrain = root.position - transform.position;
            toTrain.z = 0f;
            CurrentTargetDistance = toTrain.magnitude;
            HasReachedTarget = false;
            targetTrain = GetVisibleCarriageTarget(root, acquireDistance);
        }

        private void UpdateCurrentVelocity(Vector3 previousPosition)
        {
            CurrentVelocity = Time.deltaTime > 0.000001f
                ? ((Vector2)(transform.position - previousPosition)) / Time.deltaTime
                : Vector2.zero;
        }

        private void UpdateWorldVelocitySample()
        {
            Vector3 currentPosition = transform.position;
            if (!hasWorldVelocitySample)
            {
                previousWorldPosition = currentPosition;
                WorldVelocity = Vector2.zero;
                hasWorldVelocitySample = true;
                return;
            }

            WorldVelocity = Time.deltaTime > 0.000001f
                ? ((Vector2)(currentPosition - previousWorldPosition)) / Time.deltaTime
                : Vector2.zero;
            previousWorldPosition = currentPosition;
        }

        private void UpdateTargetDistance()
        {
            if (targetTrain == null)
            {
                CurrentTargetDistance = float.PositiveInfinity;
                HasReachedTarget = false;
                return;
            }

            Vector3 toTarget = targetTrain.position - transform.position;
            toTarget.z = 0f;
            CurrentTargetDistance = toTarget.magnitude;
            HasReachedTarget = CurrentTargetDistance <= 0.01f;
        }

        private void ResolveTargetIfNeeded()
        {
            if (trainRoot == null)
            {
                TrainRuntimeController2D train = ResolveTrainController();
                if (train != null)
                {
                    trainRoot = train.transform;
                }
            }

            groundScroller ??= ResolveGroundScroller();
        }

        private void ResolveReferences()
        {
            enemyHealth ??= GetComponent<EnemyHealth2D>();
            if (!hasResolvedTrainThreatState)
            {
                trainThreatState = EnemyRuntimeUtility2D.FindTrainThreatState(this);
                hasResolvedTrainThreatState = true;
            }
        }

        private bool IsImmediateTrainThreat()
        {
            ResolveReferences();
            if (trainThreatState != null && trainThreatState.IsThreateningTrain)
            {
                return true;
            }

            return transform.parent != null
                && transform.parent.GetComponentInParent<TrainCarHealth2D>() != null;
        }

        private Transform GetTrainRoot()
        {
            if (trainRoot != null)
            {
                return trainRoot;
            }

            if (targetTrain != null)
            {
                return targetTrain;
            }

            TrainRuntimeController2D train = ResolveTrainController();
            if (train != null)
            {
                trainRoot = train.transform;
            }

            return trainRoot;
        }

        private Transform GetVisibleCarriageTarget(Transform root, float viewRange)
        {
            if (root == null || viewRange < 0f)
            {
                return null;
            }

            List<TrainCarHealth2D> carriageTargets = new();
            CollectCarriageHealthTargets(root, carriageTargets);
            List<TrainCarHealth2D> visibleTargets = new();
            for (int i = 0; i < carriageTargets.Count; i++)
            {
                TrainCarHealth2D carriage = carriageTargets[i];
                if (carriage == null)
                {
                    continue;
                }

                if (carriage.OverlapsDamageCircle(transform.position, viewRange))
                {
                    visibleTargets.Add(carriage);
                }
            }

            if (visibleTargets.Count == 0)
            {
                return null;
            }

            return visibleTargets[Random.Range(0, visibleTargets.Count)].transform;
        }

        private static void CollectCarriageHealthTargets(Transform root, List<TrainCarHealth2D> results)
        {
            TrainHealth2D trainHealth = root.GetComponentInParent<TrainHealth2D>();
            trainHealth ??= root.GetComponentInChildren<TrainHealth2D>(true);
            if (trainHealth != null)
            {
                trainHealth.RefreshCarriages();
                IReadOnlyList<TrainCarHealth2D> carHealthItems = trainHealth.CarHealthItems;
                for (int i = 0; i < carHealthItems.Count; i++)
                {
                    TrainCarHealth2D carHealth = carHealthItems[i];
                    if (carHealth != null && !results.Contains(carHealth))
                    {
                        results.Add(carHealth);
                    }
                }
            }

            TrainCarHealth2D[] childHealthItems = root.GetComponentsInChildren<TrainCarHealth2D>(true);
            for (int i = 0; i < childHealthItems.Length; i++)
            {
                TrainCarHealth2D carHealth = childHealthItems[i];
                if (carHealth != null && !results.Contains(carHealth))
                {
                    results.Add(carHealth);
                }
            }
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
