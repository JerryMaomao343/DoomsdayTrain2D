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
    private float waveEndTime;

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
        if (!isWaveActive)
            return;

        if (Time.time < waveEndTime)
            return;

        EndWave();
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
                StopSpawning();
                break;
        }
    }

    void HandleEnemyCleanupRequested()
    {
        isWaveActive = false;
        StopSpawning();

        if (enemyRegistry != null)
            enemyRegistry.ClearAll();
    }

    void StartWave()
    {
        if (isWaveActive)
            return;

        isWaveActive = true;
        waveEndTime = Time.time + Mathf.Max(0.1f, stoppedCombatDuration);
        StartSpawning();
    }

    void EndWave()
    {
        if (!isWaveActive)
            return;

        isWaveActive = false;
        StopSpawning();
        encounterController?.ResolveEncounterWave();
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
            encounterController = FindObjectOfType<DebugEncounterEventController>();

        if (trainController == null)
            trainController = FindObjectOfType<TrainController>();

        if (groundScroller == null)
            groundScroller = FindObjectOfType<GroundScroller>();

        if (enemyRegistry == null)
            enemyRegistry = EnemyRegistry.Instance;

        if (spawners == null || spawners.Length == 0)
            spawners = GetComponentsInChildren<EnemySpawner>(true);
    }
}
