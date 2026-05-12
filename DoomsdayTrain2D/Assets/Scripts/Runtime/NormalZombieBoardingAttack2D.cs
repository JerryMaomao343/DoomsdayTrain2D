using System.Collections;
using Spine;
using Spine.Unity;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyMover2D))]
    public sealed class NormalZombieBoardingAttack2D : MonoBehaviour, ITrainThreatState2D
    {
        [SerializeField, Min(0.01f)] private float boardDistance = 0.85f;
        [SerializeField, Min(0.01f)] private float jumpDuration = 0.35f;
        [SerializeField, Min(0f)] private float jumpHeight = 0.35f;
        [SerializeField, Min(1)] private int attackDamage = 2;
        [SerializeField] private string attackAnimationName = "attack";
        [SerializeField] private string[] damageEventNames = { "attack", "attack_2" };
        [SerializeField] private Vector2 attachLocalOffset = Vector2.zero;
        [SerializeField, Min(0f)] private float boardSpreadRadius = 0.45f;
        [SerializeField, Min(1)] private int boardSpreadAttempts = 6;
        [Header("Death Throw")]
        [SerializeField, Min(0.01f)] private float throwOffDuration = 0.35f;
        [SerializeField, Min(0f)] private float throwOffDistance = 1.6f;
        [SerializeField, Min(0f)] private float throwOffHeight = 0.45f;
        [SerializeField] private Vector2 throwSideAxis = new(0.866f, -0.5f);

        private EnemyMover2D enemyMover;
        private EnemyHealth2D enemyHealth;
        private EnemyRuntimeState2D runtimeState;
        private EnemySpineVisual2D spineVisual;
        private TrainCarHealth2D targetCar;
        private TrainHealth2D cachedTrainHealth;
        private SkeletonAnimation skeletonAnimation;
        private Coroutine boardingRoutine;
        private bool isBoarding;
        private bool isAttacking;
        private bool isThrowingOff;

        public bool IsThreateningTrain => targetCar != null && !isThrowingOff && (isBoarding || isAttacking);
        public TrainCarHealth2D ThreatenedCar => IsThreateningTrain ? targetCar : null;

        private void Reset()
        {
            enemyMover = GetComponent<EnemyMover2D>();
            enemyHealth = GetComponent<EnemyHealth2D>();
            runtimeState = GetComponent<EnemyRuntimeState2D>();
            spineVisual = GetComponent<EnemySpineVisual2D>();
        }

        private void Awake()
        {
            ResolveReferences();
            ResolveTrainHealthIfNeeded();
        }

        private void OnEnable()
        {
            isBoarding = false;
            isAttacking = false;
            isThrowingOff = false;
            targetCar = null;
            cachedTrainHealth = null;
            ResolveReferences();
            ResolveTrainHealthIfNeeded();
        }

        private void OnDisable()
        {
            StopBoardingRoutine();
            UnsubscribeAttackEvents();
        }

        private void OnDestroy()
        {
            StopBoardingRoutine();
            UnsubscribeAttackEvents();
        }

        private void Update()
        {
            if (isBoarding || isAttacking || IsInvalidForBoarding())
            {
                return;
            }

            TrainCarHealth2D candidate = ResolveBoardingTarget();
            if (candidate == null)
            {
                return;
            }

            if (!TryGetClosestBoardPoint(candidate, out Vector3 boardPoint, out float distance) || distance > boardDistance)
            {
                return;
            }

            boardingRoutine = StartCoroutine(BoardAndAttack(candidate, boardPoint));
        }

        private IEnumerator BoardAndAttack(TrainCarHealth2D car, Vector3 boardPoint)
        {
            isBoarding = true;
            targetCar = car;
            runtimeState?.SetBoarding(car.transform);

            if (enemyMover != null)
            {
                enemyMover.enabled = false;
            }

            Vector3 start = transform.position;
            Vector3 end = ResolveSpreadBoardPoint(car, boardPoint);
            end.z = start.z;
            spineVisual?.FaceWorldDirection(end - start);
            float duration = Mathf.Max(0.01f, jumpDuration);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (enemyHealth != null && enemyHealth.IsDead)
                {
                    yield break;
                }

                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                Vector3 position = Vector3.Lerp(start, end, t);
                position.y += Mathf.Sin(t * Mathf.PI) * jumpHeight;
                transform.position = position;
                yield return null;
            }

            if (enemyHealth != null && enemyHealth.IsDead)
            {
                yield break;
            }

            transform.position = end;
            transform.SetParent(car.transform, worldPositionStays: true);
            if (attachLocalOffset.sqrMagnitude > 0.000001f)
            {
                transform.localPosition += (Vector3)attachLocalOffset;
            }

            StopRigidbodySimulation();

            SceneYSortBootstrap2D.ConfigureEnemy(enemyMover);
            boardingRoutine = null;
            BeginAttack();
        }

        private IEnumerator ThrowOffAndDie()
        {
            isThrowingOff = true;
            isBoarding = false;
            isAttacking = false;
            UnsubscribeAttackEvents();

            Transform carTransform = targetCar != null ? targetCar.transform : transform.parent;
            Vector3 start = transform.position;
            transform.SetParent(null, worldPositionStays: true);
            spineVisual?.PlayDeathAndDestroy(lowerGroundDeathSorting: false);

            if (enemyMover != null)
            {
                enemyMover.EnterTrainReferenceFrame();
            }

            Vector2 side = throwSideAxis.sqrMagnitude > 0.0001f ? throwSideAxis.normalized : Vector2.right;
            if (carTransform != null)
            {
                Vector2 fromCar = start - carTransform.position;
                if (Vector2.Dot(fromCar, side) < 0f)
                {
                    side = -side;
                }
            }

            Vector3 end = start + (Vector3)(side * throwOffDistance);
            end.z = start.z;
            spineVisual?.FaceWorldDirection(side);

            float duration = Mathf.Max(0.01f, throwOffDuration);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                Vector3 position = Vector3.Lerp(start, end, t);
                position.y += Mathf.Sin(t * Mathf.PI) * throwOffHeight;
                transform.position = position;
                yield return null;
            }

            transform.position = end;
            enemyMover?.EnterGroundReferenceFrame();
            spineVisual?.ApplyGroundDeathSorting();
        }

        private void BeginAttack()
        {
            isBoarding = false;
            isAttacking = true;
            runtimeState?.SetAttackingTrain(targetCar != null ? targetCar.transform : null);
            ResolveReferences();

            skeletonAnimation = spineVisual != null ? spineVisual.SkeletonAnimation : null;
            if (skeletonAnimation == null || skeletonAnimation.AnimationState == null)
            {
                Debug.LogWarning($"{nameof(NormalZombieBoardingAttack2D)} on '{name}' cannot subscribe attack events because SkeletonAnimation is missing.", this);
                return;
            }

            skeletonAnimation.AnimationState.Event -= HandleSpineEvent;
            skeletonAnimation.AnimationState.Event += HandleSpineEvent;
            spineVisual.PlayLoopingAnimation(attackAnimationName);
        }

        private void HandleSpineEvent(TrackEntry trackEntry, Spine.Event spineEvent)
        {
            if (!isAttacking || targetCar == null || spineEvent == null)
            {
                return;
            }

            string eventName = spineEvent.Data != null ? spineEvent.Data.Name : spineEvent.ToString();
            if (!IsDamageEvent(eventName))
            {
                return;
            }

            targetCar.TakeDamage(attackDamage);
        }

        public bool TryHandleDeathFromCoordinator(EnemyDamageSource2D source)
        {
            if (isThrowingOff)
            {
                return true;
            }

            if (isBoarding)
            {
                isBoarding = false;
                targetCar = null;
                StopBoardingRoutine();
                return false;
            }

            if (!isAttacking)
            {
                return false;
            }

            enemyHealth?.MarkDeathHandled();
            StartCoroutine(ThrowOffAndDie());
            return true;
        }

        private bool IsDamageEvent(string eventName)
        {
            if (string.IsNullOrEmpty(eventName) || damageEventNames == null)
            {
                return false;
            }

            for (int i = 0; i < damageEventNames.Length; i++)
            {
                if (eventName == damageEventNames[i])
                {
                    return true;
                }
            }

            return false;
        }

        private TrainCarHealth2D ResolveBoardingTarget()
        {
            TrainCarHealth2D car = enemyMover != null && enemyMover.TargetTrain != null
                ? enemyMover.TargetTrain.GetComponentInParent<TrainCarHealth2D>()
                : null;
            if (car != null)
            {
                return car;
            }

            TrainHealth2D trainHealth = enemyMover != null && enemyMover.TargetTrain != null
                ? enemyMover.TargetTrain.GetComponentInParent<TrainHealth2D>()
                : null;
            if (trainHealth != null)
            {
                cachedTrainHealth = trainHealth;
            }

            if (cachedTrainHealth == null)
            {
                ResolveTrainHealthIfNeeded();
            }

            return cachedTrainHealth != null ? cachedTrainHealth.GetClosestCarriage(transform.position) : null;
        }

        private bool TryGetClosestBoardPoint(TrainCarHealth2D car, out Vector3 boardPoint, out float distance)
        {
            boardPoint = car != null ? car.transform.position : transform.position;
            distance = float.PositiveInfinity;
            if (car == null)
            {
                return false;
            }

            if (car.TryGetClosestDamagePoint(transform.position, out Vector3 closestPoint))
            {
                boardPoint = closestPoint;
                distance = Vector2.Distance(transform.position, closestPoint);
                return true;
            }

            boardPoint = car.transform.position;
            distance = Vector2.Distance(transform.position, boardPoint);
            return true;
        }

        private Vector3 ResolveSpreadBoardPoint(TrainCarHealth2D car, Vector3 basePoint)
        {
            if (car == null || boardSpreadRadius <= 0.001f)
            {
                return basePoint;
            }

            Vector3 bestPoint = basePoint;
            float bestSqrDistance = 0f;
            int attempts = Mathf.Max(1, boardSpreadAttempts);
            for (int i = 0; i < attempts; i++)
            {
                Vector2 offset = Random.insideUnitCircle * boardSpreadRadius;
                Vector3 candidate = basePoint + (Vector3)offset;
                candidate.z = basePoint.z;
                if (!car.IsInsideDamageArea(candidate))
                {
                    continue;
                }

                float sqrDistance = offset.sqrMagnitude;
                if (sqrDistance > bestSqrDistance)
                {
                    bestSqrDistance = sqrDistance;
                    bestPoint = candidate;
                }
            }

            return bestPoint;
        }

        private bool IsInvalidForBoarding()
        {
            return enemyMover == null
                || !enemyMover.isActiveAndEnabled
                || enemyHealth != null && enemyHealth.IsDead
                || GetComponent<BoomerEnemy2D>() != null;
        }

        private void StopRigidbodySimulation()
        {
            if (!TryGetComponent(out Rigidbody2D body))
            {
                return;
            }

            EnemyRuntimeUtility2D.KeepRigidbodyTargetable(body);
        }

        private void ResolveReferences()
        {
            if (enemyMover == null)
            {
                enemyMover = GetComponent<EnemyMover2D>();
            }

            if (enemyHealth == null)
            {
                enemyHealth = GetComponent<EnemyHealth2D>();
            }

            if (runtimeState == null)
            {
                runtimeState = GetComponent<EnemyRuntimeState2D>();
            }

            if (spineVisual == null)
            {
                spineVisual = GetComponent<EnemySpineVisual2D>();
            }
        }

        private void ResolveTrainHealthIfNeeded()
        {
            if (cachedTrainHealth != null)
            {
                return;
            }

            if (enemyMover != null)
            {
                Transform root = enemyMover.TargetTrain;
                if (root != null)
                {
                    cachedTrainHealth = root.GetComponentInParent<TrainHealth2D>()
                        ?? root.GetComponentInChildren<TrainHealth2D>(true);
                    if (cachedTrainHealth != null)
                    {
                        return;
                    }
                }
            }

            RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
            TrainRuntimeController2D train = refs != null ? refs.TrainController : null;
            if (train != null)
            {
                cachedTrainHealth = train.GetComponentInChildren<TrainHealth2D>(true)
                    ?? train.GetComponentInParent<TrainHealth2D>();
                if (cachedTrainHealth != null)
                {
                    return;
                }
            }
        }

        private void UnsubscribeAttackEvents()
        {
            if (skeletonAnimation != null && skeletonAnimation.AnimationState != null)
            {
                skeletonAnimation.AnimationState.Event -= HandleSpineEvent;
            }

            skeletonAnimation = null;
        }

        private void StopBoardingRoutine()
        {
            if (boardingRoutine == null)
            {
                return;
            }

            StopCoroutine(boardingRoutine);
            boardingRoutine = null;
        }
    }
}
