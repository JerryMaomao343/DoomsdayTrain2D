using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class Enemy : MonoBehaviour, IDamageable, ICombatPoolCallbacks
{
    private const string EnemyDeadEffectResourcePath = "EnemyDeadEffect";
    private const int EnemyDeadEffectPoolPrewarmCount = 12;
    private const int DeathAudioEmitterPoolPrewarmCount = 8;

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
    [Header("Death Audio")]
    [SerializeField] private AudioClip deathGrowlClip;
    [SerializeField] private AudioSource deathGrowlTemplateSource;
    [SerializeField] private float deathGrowlVolume = 0.85f;
    [SerializeField] private Vector2 deathGrowlPitchRange = new Vector2(0.62f, 0.82f);
    [SerializeField] private float deathGrowlMinDistance = 4f;
    [SerializeField] private float deathGrowlMaxDistance = 18f;
    [SerializeField, Range(0f, 1f)] private float deathGrowlObservedVolumeMultiplier = 0.1f;
    [SerializeField] private float deathGrowlObservedLowPassCutoff = 900f;
    [SerializeField] private TrainController trainController;
    [SerializeField] private GroundScroller groundScroller;

    private static GameObject enemyDeadEffectPrefab;
    private static bool combatPoolResourcesPrewarmed;
    private float currentHp;
    private Vector3 currentPounceTarget;
    private bool isPouncing;
    private float nextPounceTime;
    private Transform wobbleTarget;
    private Vector3 wobbleBaseScale;
    private Vector3 currentWobbleScale;
    private Vector3 targetWobbleScale;
    private float nextTwitchTime;
    private float moveSpeedMultiplier = 1f;

    void Awake()
    {
        EnsureCombatPoolResourcesPrewarmed();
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
        moveSpeedMultiplier = 1f;
        currentPounceTarget = transform.position;
        isPouncing = false;
        nextPounceTime = Time.time + pounceInterval;
        CacheWobbleTarget();
        RandomizeWobble();
        ApplyQuadWobble();
    }

    public void OnSpawnedFromPool()
    {
        currentHp = maxHp;
        moveSpeedMultiplier = 1f;
        CacheReferences();
        CacheWobbleTarget();
        RandomizeWobble();
        ApplyQuadWobble();
    }

    public void OnReturnedToPool()
    {
        currentHp = maxHp;
        moveSpeedMultiplier = 1f;
        isPouncing = false;
        currentPounceTarget = Vector3.zero;
        nextPounceTime = 0f;
        RestoreWobbleScale();
    }

    public void SetMoveSpeedMultiplier(float multiplier)
    {
        moveSpeedMultiplier = Mathf.Max(0f, multiplier);
    }

    void OnValidate()
    {
        CacheReferences();
        CacheWobbleTarget();
        AssignDefaultDeathGrowlIfMissing();
    }

    void Update()
    {
        if (trainController == null)
            return;

        Vector3 position = transform.position;
        float currentMoveSpeed = moveSpeed * moveSpeedMultiplier;

        if (trainController.IsDeparting && groundScroller != null)
            position += groundScroller.GetScrollDelta(Time.deltaTime);

        Vector3 moveDirection = GetBaseMoveDirection(position);
        if (moveDirection.sqrMagnitude > 0.0001f)
            position += moveDirection * (currentMoveSpeed * Time.deltaTime);

        Vector3 pounceDirection = UpdatePounceMove(position);
        if (pounceDirection.sqrMagnitude > 0.0001f)
        {
            Vector3 targetPosition = currentPounceTarget;
            targetPosition.y = position.y;
            float maxStep = currentMoveSpeed * pounceSpeedMultiplier * Time.deltaTime;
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
            PlayDeathGrowl();
            SpawnDeathEffect();
            ReturnToPool();
        }
    }

    public void ReturnToPool()
    {
        CombatObjectPool.Release(gameObject);
    }

    private void PlayDeathGrowl()
    {
        if (deathGrowlClip == null)
            return;

        AudioSource templateSource = deathGrowlTemplateSource != null
            ? deathGrowlTemplateSource
            : GetComponent<AudioSource>();

        PooledOneShotAudioEmitter.PlayClipAtPosition(
            transform.position,
            deathGrowlClip,
            Mathf.Max(0f, deathGrowlVolume),
            Random.Range(deathGrowlPitchRange.x, deathGrowlPitchRange.y),
            deathGrowlMinDistance,
            deathGrowlMaxDistance,
            true,
            deathGrowlObservedVolumeMultiplier,
            deathGrowlObservedLowPassCutoff,
            templateSource);
    }

    private void SpawnDeathEffect()
    {
        if (enemyDeadEffectPrefab == null)
            enemyDeadEffectPrefab = Resources.Load<GameObject>(EnemyDeadEffectResourcePath);

        if (enemyDeadEffectPrefab == null)
            return;

        GameObject effectInstance = CombatObjectPool.Spawn(enemyDeadEffectPrefab, transform.position, transform.rotation);
        if (effectInstance.GetComponent<EnemyDeadEffectBurst>() == null)
            effectInstance.AddComponent<EnemyDeadEffectBurst>();
    }

    void EnsureCombatPoolResourcesPrewarmed()
    {
        if (combatPoolResourcesPrewarmed)
            return;

        combatPoolResourcesPrewarmed = true;

        if (enemyDeadEffectPrefab == null)
            enemyDeadEffectPrefab = Resources.Load<GameObject>(EnemyDeadEffectResourcePath);

        if (enemyDeadEffectPrefab != null)
            CombatObjectPool.Prewarm(enemyDeadEffectPrefab, EnemyDeadEffectPoolPrewarmCount);

        PooledOneShotAudioEmitter.Prewarm(DeathAudioEmitterPoolPrewarmCount);
    }

    void CacheReferences()
    {
        if (trainController == null)
            trainController = TrainController.Instance;

        if (groundScroller == null && trainController != null)
            groundScroller = trainController.GroundScroller;

        if (deathGrowlTemplateSource == null)
            deathGrowlTemplateSource = GetComponent<AudioSource>();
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

    private void AssignDefaultDeathGrowlIfMissing()
    {
#if UNITY_EDITOR
        if (deathGrowlClip == null)
            deathGrowlClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Growl.mp3");
#endif

        if (deathGrowlTemplateSource == null)
            deathGrowlTemplateSource = GetComponent<AudioSource>();

        deathGrowlObservedLowPassCutoff = Mathf.Max(10f, deathGrowlObservedLowPassCutoff);
    }

    public static void ResetStaticState()
    {
        enemyDeadEffectPrefab = null;
        combatPoolResourcesPrewarmed = false;
    }
}
