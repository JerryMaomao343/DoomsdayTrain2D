using UnityEngine;

public class Enemy : MonoBehaviour, IDamageable
{
    private const string EnemyDeadEffectResourcePath = "EnemyDeadEffect";

    [SerializeField] private float maxHp = 100f;
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float pounceInterval = 3f;
    [SerializeField] private float pounceAngle = 60f;
    [SerializeField] private float pounceDistance = 3f;
    [SerializeField] private float pounceSpeedMultiplier = 20f;
    [SerializeField] private float turnSpeed = 8f;
    [Header("Quad Wobble")]
    [SerializeField] private string wobbleChildName = "Quad";
    [SerializeField] private Vector2 twitchIntervalRange = new Vector2(0.015f, 0.05f);
    [SerializeField] private float twitchScaleAmountX = 0.24f;
    [SerializeField] private float twitchScaleAmountY = 0.38f;
    [SerializeField] private float twitchSnapSpeed = 55f;
    [SerializeField] private TrainController trainController;
    [SerializeField] private GroundScroller groundScroller;

    private static GameObject enemyDeadEffectPrefab;
    private float currentHp;
    private Vector3 currentPounceTarget;
    private bool isPouncing;
    private float nextPounceTime;
    private Transform wobbleTarget;
    private Vector3 wobbleBaseScale;
    private Vector3 currentWobbleScale;
    private Vector3 targetWobbleScale;
    private float nextTwitchTime;

    void Awake()
    {
        currentHp = maxHp;
        CacheReferences();
        CacheWobbleTarget();
    }

    void OnEnable()
    {
        currentHp = maxHp;
        currentPounceTarget = transform.position;
        isPouncing = false;
        nextPounceTime = Time.time + pounceInterval;
        RandomizeWobble();
        ApplyQuadWobble();
        EnemyRegistry.Instance?.Register(this);
    }

    void OnDisable()
    {
        RestoreWobbleScale();
        EnemyRegistry.Instance?.Unregister(this);
    }

    public void Initialize(TrainController controller, GroundScroller scroller)
    {
        trainController = controller;
        groundScroller = scroller;
        currentPounceTarget = transform.position;
        isPouncing = false;
        nextPounceTime = Time.time + pounceInterval;
        CacheWobbleTarget();
        RandomizeWobble();
        ApplyQuadWobble();
    }

    void OnValidate()
    {
        CacheReferences();
        CacheWobbleTarget();
    }

    void Update()
    {
        if (trainController == null)
            return;

        Vector3 position = transform.position;

        if (trainController.IsDeparting && groundScroller != null)
            position += groundScroller.GetScrollDelta(Time.deltaTime);

        Vector3 moveDirection = GetBaseMoveDirection(position);
        if (moveDirection.sqrMagnitude > 0.0001f)
            position += moveDirection * (moveSpeed * Time.deltaTime);

        Vector3 pounceDirection = UpdatePounceMove(position);
        if (pounceDirection.sqrMagnitude > 0.0001f)
        {
            Vector3 targetPosition = currentPounceTarget;
            targetPosition.y = position.y;
            float maxStep = moveSpeed * pounceSpeedMultiplier * Time.deltaTime;
            position = Vector3.MoveTowards(position, targetPosition, maxStep);
        }

        Vector3 facingDirection = isPouncing ? pounceDirection : moveDirection;
        if (facingDirection.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(facingDirection.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
        }

        transform.position = position;
        ApplyQuadWobble();
    }

    public void TakeDamage(float amount)
    {
        currentHp -= amount;
        if (currentHp <= 0f)
        {
            SpawnDeathEffect();
            Destroy(gameObject);
        }
    }

    private void SpawnDeathEffect()
    {
        if (enemyDeadEffectPrefab == null)
            enemyDeadEffectPrefab = Resources.Load<GameObject>(EnemyDeadEffectResourcePath);

        if (enemyDeadEffectPrefab == null)
            return;

        GameObject effectInstance = Instantiate(enemyDeadEffectPrefab, transform.position, transform.rotation);
        if (effectInstance.GetComponent<EnemyDeadEffectBurst>() == null)
            effectInstance.AddComponent<EnemyDeadEffectBurst>();
    }

    void CacheReferences()
    {
        if (trainController == null)
            trainController = TrainController.Instance;

        if (groundScroller == null && trainController != null)
            groundScroller = trainController.GroundScroller;
    }

    void CacheWobbleTarget()
    {
        if (wobbleTarget == null)
        {
            Transform child = transform.Find(wobbleChildName);
            if (child != null)
            {
                wobbleTarget = child;
                wobbleBaseScale = wobbleTarget.localScale;
            }
        }
    }

    void RandomizeWobble()
    {
        currentWobbleScale = wobbleBaseScale;
        targetWobbleScale = wobbleBaseScale;
        nextTwitchTime = Time.time + Random.Range(twitchIntervalRange.x, twitchIntervalRange.y);
    }

    void ApplyQuadWobble()
    {
        if (wobbleTarget == null)
            return;

        if (Time.time >= nextTwitchTime)
        {
            float scaleX = 1f + Random.Range(-twitchScaleAmountX, twitchScaleAmountX);
            float scaleY = 1f + Random.Range(-twitchScaleAmountY, twitchScaleAmountY);
            targetWobbleScale = new Vector3(
                wobbleBaseScale.x * scaleX,
                wobbleBaseScale.y * scaleY,
                wobbleBaseScale.z);
            nextTwitchTime = Time.time + Random.Range(twitchIntervalRange.x, twitchIntervalRange.y);
        }

        currentWobbleScale = Vector3.Lerp(currentWobbleScale, targetWobbleScale, twitchSnapSpeed * Time.deltaTime);
        wobbleTarget.localScale = currentWobbleScale;
    }

    void RestoreWobbleScale()
    {
        if (wobbleTarget != null)
            wobbleTarget.localScale = wobbleBaseScale;
    }

    Vector3 GetBaseMoveDirection(Vector3 position)
    {
        Vector3 trainTarget = trainController.GetEnemyTargetPosition();
        Vector3 toTrain = trainTarget - position;
        toTrain.y = 0f;
        return toTrain.sqrMagnitude <= 0.0001f ? Vector3.zero : toTrain.normalized;
    }

    Vector3 UpdatePounceMove(Vector3 position)
    {
        Vector3 toPounceTarget = currentPounceTarget - position;
        toPounceTarget.y = 0f;

        if (isPouncing)
        {
            if (toPounceTarget.sqrMagnitude <= 0.09f)
            {
                isPouncing = false;
                nextPounceTime = Time.time + pounceInterval;
                return Vector3.zero;
            }

            return toPounceTarget.normalized;
        }

        if (Time.time < nextPounceTime)
            return Vector3.zero;

        Vector3 baseDirection = GetBaseMoveDirection(position);
        if (baseDirection.sqrMagnitude <= 0.0001f)
        {
            nextPounceTime = Time.time + pounceInterval;
            return Vector3.zero;
        }

        float halfAngle = Mathf.Max(0f, pounceAngle * 0.5f);
            float signedAngle = Random.Range(-halfAngle, halfAngle);
        Vector3 burstDirection = Quaternion.AngleAxis(signedAngle, Vector3.up) * baseDirection;
        currentPounceTarget = position + burstDirection.normalized * pounceDistance;
        currentPounceTarget.y = position.y;
        isPouncing = true;

        return burstDirection.normalized;
    }
}
