using System.Collections.Generic;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider2D))]
    public sealed class EnemyMover2D : MonoBehaviour, IPooledRuntimeObject2D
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
                return gameObject.activeInHierarchy
                    && (enemyHealth == null || !enemyHealth.IsDead)
                    && (runtimeState == null || runtimeState.IsTargetable);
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
        private EnemyRuntimeState2D runtimeState;
        private ITrainThreatState2D trainThreatState;
        private bool hasResolvedTrainThreatState;
        private bool defaultUseParentGroundMotion;
        private bool hasCachedMotionDefaults;

        private void Awake()
        {
            CacheMotionDefaults();
            ResolveReferences();
            ResolveTargetIfNeeded();
        }

        private void OnEnable()
        {
            ResolveReferences();
            SubscribeRuntimeState();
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
                Release();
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
            runtimeState?.SetChasing(targetTrain);
        }

        public void ClearTarget()
        {
            ClearTarget(setIdleState: true);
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

        public void OnBeforeReturnToPool()
        {
            RestoreMotionDefaults();
            UnsubscribeRuntimeState();
            ClearTarget(setIdleState: false);
            CurrentVelocity = Vector2.zero;
            WorldVelocity = Vector2.zero;
            hasWorldVelocitySample = false;
            RuntimeReferenceFrameSystem2D.Clear(transform);
        }

        public void OnAfterTakeFromPool()
        {
            RestoreMotionDefaults();
            enabled = true;
            RuntimeReferenceFrameSystem2D.Clear(transform);
            hasResolvedTrainThreatState = false;
            ClearTarget(setIdleState: false);
            ResolveReferences();
            SubscribeRuntimeState();
            ResolveTargetIfNeeded();
            previousWorldPosition = transform.position;
            WorldVelocity = Vector2.zero;
            CurrentVelocity = Vector2.zero;
            hasWorldVelocitySample = true;
            YSort2D ySort = GetComponent<YSort2D>();
            if (ySort != null)
            {
                ySort.enabled = true;
            }

            SceneYSortBootstrap2D.ConfigureEnemy(this);
        }

        public void Release()
        {
            if (!RuntimeObjectPool2D.Release(this))
            {
                Destroy(gameObject);
            }
        }

        public void EnterGroundReferenceFrame()
        {
            CurrentVelocity = Vector2.zero;
            WorldVelocity = Vector2.zero;
            ClearTarget(setIdleState: false);
            RuntimeReferenceFrameSystem2D.SetFrame(transform, RuntimeReferenceFrame2D.Ground);
            enabled = false;
        }

        public void EnterTrainReferenceFrame()
        {
            RuntimeReferenceFrameSystem2D.Clear(transform);
            CurrentVelocity = Vector2.zero;
            WorldVelocity = Vector2.zero;
            ClearTarget(setIdleState: false);
            enabled = false;
        }

        private Vector3 GetGroundMotionDelta()
        {
            if (useParentGroundMotion || !inheritGroundMotion)
            {
                return Vector3.zero;
            }

            if (groundScroller == null)
            {
                groundScroller = ResolveGroundScroller();
            }

            if (groundScroller == null || !groundScroller.IsMoving)
            {
                return Vector3.zero;
            }

            return groundScroller.ScrollDirection * (groundScroller.ScrollSpeed * groundMotionMultiplier * Time.deltaTime);
        }

        private void CacheMotionDefaults()
        {
            if (hasCachedMotionDefaults)
            {
                return;
            }

            defaultUseParentGroundMotion = useParentGroundMotion;
            hasCachedMotionDefaults = true;
        }

        private void RestoreMotionDefaults()
        {
            CacheMotionDefaults();
            useParentGroundMotion = defaultUseParentGroundMotion;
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
            Transform visibleTarget = GetVisibleCarriageTarget(root, acquireDistance);
            if (visibleTarget != null)
            {
                SetTarget(visibleTarget);
            }
            else
            {
                runtimeState?.SetIdle();
            }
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
            runtimeState ??= GetComponent<EnemyRuntimeState2D>();
            if (!hasResolvedTrainThreatState)
            {
                trainThreatState = EnemyRuntimeUtility2D.FindTrainThreatState(this);
                hasResolvedTrainThreatState = true;
            }
        }

        private void SubscribeRuntimeState()
        {
            if (runtimeState == null)
            {
                return;
            }

            runtimeState.RuntimeEvent -= HandleRuntimeEvent;
            runtimeState.RuntimeEvent += HandleRuntimeEvent;
        }

        private void UnsubscribeRuntimeState()
        {
            if (runtimeState != null)
            {
                runtimeState.RuntimeEvent -= HandleRuntimeEvent;
            }
        }

        private void HandleRuntimeEvent(EnemyRuntimeEvent2D runtimeEvent)
        {
            if (runtimeEvent.Type != EnemyRuntimeEventType2D.Died)
            {
                return;
            }

            CurrentVelocity = Vector2.zero;
            WorldVelocity = Vector2.zero;
            if (!EnemyRuntimeUtility2D.IsChildOfTrainCar(transform))
            {
                EnterGroundReferenceFrame();
            }

            EnemyRuntimeUtility2D.DisableColliders(this);
            if (TryGetComponent(out Rigidbody2D body))
            {
                EnemyRuntimeUtility2D.DisableRigidbodySimulation(body);
            }
        }

        private void ClearTarget(bool setIdleState)
        {
            targetTrain = null;
            CurrentTargetDistance = float.PositiveInfinity;
            HasReachedTarget = false;
            if (setIdleState)
            {
                runtimeState?.SetIdle();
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
            RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
            if (refs != null && refs.GroundScroller != null)
            {
                return refs.GroundScroller;
            }

            refs = RuntimeSceneRefs2D.GetOrCreate();
            if (refs != null && refs.GroundScroller != null)
            {
                return refs.GroundScroller;
            }

            return null;
        }

        private static TrainRuntimeController2D ResolveTrainController()
        {
            RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
            if (refs != null && refs.TrainController != null)
            {
                return refs.TrainController;
            }

            return null;
        }
    }
}
