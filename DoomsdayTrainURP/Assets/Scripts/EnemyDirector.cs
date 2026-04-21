using UnityEngine;

public class EnemyDirector : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TrainController trainController;
    [SerializeField] private GroundScroller groundScroller;
    [SerializeField] private EnemyRegistry enemyRegistry;
    [SerializeField] private DebugEncounterEventController encounterController;
    [SerializeField] private EnemySpawner[] spawners;

    [Header("Wave")]
    [SerializeField] private float stoppedCombatDuration = 60f;

    private bool isWaveActive;
    private bool isMovingChaseWaveActive;
    private float waveEndTime;
    private float movingChaseEndTime;

    public bool IsMovingChaseWaveActive => isMovingChaseWaveActive;

    void Reset()
    {
        CacheReferences();
    }

    void OnValidate()
    {
        CacheReferences();
    }

    void Awake()
    {
        CacheReferences();
        ConfigureSpawners();
    }

    void OnEnable()
    {
        CacheReferences();

        if (trainController == null)
            return;

        trainController.OnStateChanged += HandleStateChanged;
        trainController.OnEnemyCleanupRequested += HandleEnemyCleanupRequested;
    }

    void Start()
    {
        if (trainController == null)
            return;

        if (trainController.CurrentState == TrainCycleState.Stopped || trainController.CurrentState == TrainCycleState.Countdown)
            StartWave();
    }

    void Update()
    {
        if (isWaveActive && Time.time >= waveEndTime)
            EndWave();

        if (isMovingChaseWaveActive && Time.time >= movingChaseEndTime)
            StopMovingChaseWave();
    }

    void OnDisable()
    {
        if (trainController == null)
            return;

        trainController.OnStateChanged -= HandleStateChanged;
        trainController.OnEnemyCleanupRequested -= HandleEnemyCleanupRequested;
    }

    void HandleStateChanged(TrainCycleState previousState, TrainCycleState nextState)
    {
        if (isMovingChaseWaveActive && nextState != TrainCycleState.Moving)
            StopMovingChaseWave();

        switch (nextState)
        {
            case TrainCycleState.Stopped:
                StartWave();
                break;
            case TrainCycleState.Braking:
            case TrainCycleState.Departing:
            case TrainCycleState.Moving:
            case TrainCycleState.CleanupPending:
                isWaveActive = false;
                if (!isMovingChaseWaveActive)
                    StopSpawning();
                break;
        }
    }

    void HandleEnemyCleanupRequested()
    {
        isWaveActive = false;
        if (isMovingChaseWaveActive)
            StopMovingChaseWave();

        StopSpawning();

        if (enemyRegistry != null)
            enemyRegistry.ClearAll();
    }

    void StartWave()
    {
        if (isWaveActive || isMovingChaseWaveActive)
            return;

        isWaveActive = true;
        waveEndTime = Time.time + Mathf.Max(0.1f, stoppedCombatDuration);
        StartSpawning();
    }

    public void StartMovingChaseWave(float duration)
    {
        if (isMovingChaseWaveActive || isWaveActive)
            return;

        isMovingChaseWaveActive = true;
        movingChaseEndTime = Time.time + Mathf.Max(0.1f, duration);
        StartMovingChaseSpawning();
    }

    void EndWave()
    {
        if (!isWaveActive)
            return;

        isWaveActive = false;
        StopSpawning();
        encounterController?.ResolveEncounterWave();
    }

    public void StopMovingChaseWave(bool notifyEncounterController = true)
    {
        if (!isMovingChaseWaveActive)
            return;

        isMovingChaseWaveActive = false;
        StopSpawning();

        if (notifyEncounterController)
            encounterController?.CompleteMovingChaseEncounter();
    }

    void StartSpawning()
    {
        if (spawners == null || spawners.Length == 0)
            return;

        for (int i = 0; i < spawners.Length; i++)
        {
            if (spawners[i] != null)
                spawners[i].BeginSpawning();
        }
    }

    void StartMovingChaseSpawning()
    {
        if (spawners == null || spawners.Length == 0)
            return;

        for (int i = 0; i < spawners.Length; i++)
        {
            if (spawners[i] != null)
                spawners[i].BeginMovingChaseSpawning();
        }
    }

    void StopSpawning()
    {
        if (spawners == null || spawners.Length == 0)
            return;

        for (int i = 0; i < spawners.Length; i++)
        {
            if (spawners[i] != null)
                spawners[i].StopSpawning();
        }
    }

    void ConfigureSpawners()
    {
        for (int i = 0; i < spawners.Length; i++)
        {
            if (spawners[i] != null)
                spawners[i].Configure(trainController, groundScroller);
        }
    }

    void CacheReferences()
    {
        if (enemyRegistry == null)
            enemyRegistry = GetComponent<EnemyRegistry>();

        if (encounterController == null)
            encounterController = DoomsdayTrainSceneReferences.Resolve(encounterController, r => null);

        if (trainController == null)
            trainController = TrainController.Instance;

        if (groundScroller == null)
            groundScroller = DoomsdayTrainSceneReferences.Resolve(groundScroller, r => r.GroundScroller);

        if (enemyRegistry == null)
            enemyRegistry = EnemyRegistry.Instance;

        if (spawners == null || spawners.Length == 0)
            spawners = GetComponentsInChildren<EnemySpawner>(true);
    }
}
