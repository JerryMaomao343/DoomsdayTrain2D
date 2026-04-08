using UnityEngine;

public class EnemyDirector : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TrainController trainController;
    [SerializeField] private GroundScroller groundScroller;
    [SerializeField] private EnemyRegistry enemyRegistry;
    [SerializeField] private EnemySpawner[] spawners;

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
            StartSpawning();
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
                StartSpawning();
                break;
            case TrainCycleState.Braking:
            case TrainCycleState.Departing:
            case TrainCycleState.Moving:
            case TrainCycleState.CleanupPending:
                StopSpawning();
                break;
        }
    }

    void HandleEnemyCleanupRequested()
    {
        StopSpawning();

        if (enemyRegistry != null)
            enemyRegistry.ClearAll();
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
