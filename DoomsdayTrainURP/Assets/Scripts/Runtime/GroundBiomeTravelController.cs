using System;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class GroundBiomeTravelController : MonoBehaviour
{
    [Serializable]
    private struct BiomePrefabSet
    {
        public GroundBiome from;
        public GroundBiome to;
        public GameObject prefab;
    }

    private struct PendingChunk
    {
        public GameObject prefab;
        public GroundBiome effectiveBiome;
    }

    [Header("References")]
    [SerializeField] private TrainController trainController;
    [SerializeField] private GroundScroller groundScroller;

    [Header("Main Biome Chunks")]
    [SerializeField] private GameObject grassPrefab;
    [SerializeField] private GameObject snowPrefab;
    [SerializeField] private GameObject breakPrefab;

    [Header("Transition Chunks")]
    [SerializeField] private BiomePrefabSet[] transitionPrefabs;

    [Header("State")]
    [SerializeField] private GroundBiome currentBiome = GroundBiome.Grass;

    private readonly Queue<PendingChunk> pendingPrefabs = new Queue<PendingChunk>();
    private GroundBiome pendingDestination;
    private GroundBiome travelDeparture;
    private GroundBiome travelDestination;
    private bool hasPendingDestination;
    private float travelInitialDistance;

    // Tracks the biome each chunk slot represents for effect-trigger purposes.
    // Index 0 = last (behind train), 1 = middle (under train), 2 = front (ahead).
    private readonly GroundBiome[] slotBiomes = new GroundBiome[3];

    public event Action OnTravelStateChanged;
    public event Action OnEffectiveBiomeChanged;

    public GroundBiome ArrivedBiome => currentBiome;
    public GroundBiome CurrentBiome => currentBiome;
    public GroundBiome PendingDestination => hasPendingDestination ? pendingDestination : currentBiome;
    public GroundBiome TravelDeparture => hasPendingDestination ? travelDeparture : currentBiome;
    public GroundBiome TravelDestination => hasPendingDestination ? travelDestination : currentBiome;

    // The biome whose effects should currently be active — driven by what is actually under the train.
    public GroundBiome EffectiveBiome => slotBiomes[1];

    public bool IsTravelTransitionActive => pendingPrefabs.Count > 0;
    public bool IsTraveling => hasPendingDestination;
    public bool HasPendingDestination => hasPendingDestination;
    public int QueuedChunkCount => pendingPrefabs.Count;
    public GroundBiome LastRecycledChunkBiome => slotBiomes[1];
    public GroundBiome MiddleVisibleBiome => slotBiomes[1];
    public GroundBiome FrontQueuedBiome => slotBiomes[2];
    public float TravelProgress01 => hasPendingDestination && travelInitialDistance > 0.001f
        ? Mathf.Clamp01(1f - CalculateTravelRemainingDistance() / travelInitialDistance)
        : 0f;
    public float TravelDistanceRemaining => hasPendingDestination ? CalculateTravelRemainingDistance() : 0f;
    public float TravelSecondsRemaining
    {
        get
        {
            if (!hasPendingDestination)
                return 0f;

            CacheReferences();
            if (groundScroller == null || groundScroller.scrollSpeed <= 0.01f)
                return float.PositiveInfinity;

            return CalculateTravelRemainingDistance() / Mathf.Max(0.01f, groundScroller.scrollSpeed);
        }
    }

    void Reset()
    {
        CacheReferences();
        AssignDefaultPrefabs();
    }

    void OnValidate()
    {
        CacheReferences();
        AssignDefaultPrefabs();
    }

    void Awake()
    {
        CacheReferences();
        for (int i = 0; i < slotBiomes.Length; i++)
            slotBiomes[i] = currentBiome;
    }

    void Start()
    {
        if (!IsActiveTravelController())
            return;

        GameObject mainPrefab = GetMainPrefab(currentBiome);
        if (mainPrefab == null)
            return;

        groundScroller.SetChunkPrefab(groundScroller.LastChunk, mainPrefab);
        groundScroller.SetChunkPrefab(groundScroller.MiddleChunk, mainPrefab);
        groundScroller.SetChunkPrefab(groundScroller.FrontChunk, mainPrefab);

        for (int i = 0; i < slotBiomes.Length; i++)
            slotBiomes[i] = currentBiome;
        OnEffectiveBiomeChanged?.Invoke();
    }

    void OnEnable()
    {
        CacheReferences();

        if (!IsActiveTravelController())
        {
            enabled = false;
            return;
        }

        groundScroller.FrontChunkRecycled += HandleFrontChunkRecycled;
    }

    void OnDisable()
    {
        if (groundScroller != null)
            groundScroller.FrontChunkRecycled -= HandleFrontChunkRecycled;
    }

    public bool RequestTravel(GroundBiome destination)
    {
        CacheReferences();

        if (trainController == null || trainController.CurrentState != TrainCycleState.Moving)
            return false;

        if (hasPendingDestination || destination == currentBiome)
            return false;

        GameObject transitionPrefab = GetTransitionPrefab(currentBiome, destination);
        GameObject destinationPrefab = GetMainPrefab(destination);
        if (transitionPrefab == null || destinationPrefab == null)
        {
            Debug.LogWarning($"Missing ground biome prefab for {currentBiome} -> {destination}.", this);
            return false;
        }

        // Both transition and destination chunks count as the destination biome for
        // effect purposes — effects kick in once the transition chunk is under the train.
        pendingPrefabs.Clear();
        pendingPrefabs.Enqueue(new PendingChunk { prefab = transitionPrefab, effectiveBiome = destination });
        pendingPrefabs.Enqueue(new PendingChunk { prefab = destinationPrefab, effectiveBiome = destination });

        travelDeparture = currentBiome;
        travelDestination = destination;
        pendingDestination = destination;
        hasPendingDestination = true;
        travelInitialDistance = Mathf.Max(0.001f, CalculateTravelRemainingDistance());
        OnTravelStateChanged?.Invoke();
        return true;
    }

    private void HandleFrontChunkRecycled(Transform frontChunk)
    {
        if (frontChunk == null)
            return;

        // GroundScroller has already rotated the slots. Mirror that rotation in our biome tracking.
        GroundBiome previousMiddle = slotBiomes[1];
        slotBiomes[0] = slotBiomes[1];
        slotBiomes[1] = slotBiomes[2];

        GameObject prefab;
        GroundBiome newFrontBiome;
        if (pendingPrefabs.Count > 0)
        {
            PendingChunk entry = pendingPrefabs.Dequeue();
            prefab = entry.prefab;
            newFrontBiome = entry.effectiveBiome;

            if (pendingPrefabs.Count == 0 && hasPendingDestination)
            {
                currentBiome = pendingDestination;
                hasPendingDestination = false;
                travelInitialDistance = 0f;
                OnTravelStateChanged?.Invoke();
            }
        }
        else
        {
            prefab = GetMainPrefab(currentBiome);
            newFrontBiome = currentBiome;
        }

        slotBiomes[2] = newFrontBiome;

        if (prefab != null)
            groundScroller.SetChunkPrefab(frontChunk, prefab);

        if (slotBiomes[1] != previousMiddle)
            OnEffectiveBiomeChanged?.Invoke();
    }

    private float CalculateTravelRemainingDistance()
    {
        CacheReferences();
        if (!hasPendingDestination || groundScroller == null || groundScroller.FrontChunk == null)
            return 0f;

        float distanceToNextRecycle = Mathf.Max(0f, groundScroller.MiddleAnchorZ - groundScroller.FrontChunk.position.z);
        int additionalChunkIntervals = Mathf.Max(0, pendingPrefabs.Count - 1);
        return distanceToNextRecycle + additionalChunkIntervals * Mathf.Max(0f, groundScroller.ChunkSpacing);
    }

    private GameObject GetMainPrefab(GroundBiome biome)
    {
        switch (biome)
        {
            case GroundBiome.Grass: return grassPrefab;
            case GroundBiome.Snow: return snowPrefab;
            case GroundBiome.Break: return breakPrefab;
            default: return null;
        }
    }

    private GameObject GetTransitionPrefab(GroundBiome from, GroundBiome to)
    {
        if (from == to)
            return GetMainPrefab(to);

        if (transitionPrefabs == null)
            return null;

        for (int i = 0; i < transitionPrefabs.Length; i++)
        {
            if (transitionPrefabs[i].from == from && transitionPrefabs[i].to == to)
                return transitionPrefabs[i].prefab;
        }

        return null;
    }

    private bool IsActiveTravelController()
    {
        if (trainController == null || groundScroller == null)
            return false;

        return trainController.GroundScroller == groundScroller;
    }

    private void CacheReferences()
    {
        if (trainController == null)
            trainController = TrainController.Instance;

        if (groundScroller == null && trainController != null)
            groundScroller = trainController.GroundScroller;

        if (groundScroller == null)
            groundScroller = DoomsdayTrainSceneReferences.Resolve(groundScroller, r => r.GroundScroller);
    }

    private void AssignDefaultPrefabs()
    {
#if UNITY_EDITOR
        if (grassPrefab == null)
            grassPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Ground/Ground_MainGrass.prefab");

        if (snowPrefab == null)
            snowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Ground/Ground_MainSnow.prefab");

        if (breakPrefab == null)
            breakPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Ground/Ground_MainBreak.prefab");

        if (transitionPrefabs == null || transitionPrefabs.Length == 0)
        {
            transitionPrefabs = new[]
            {
                new BiomePrefabSet { from = GroundBiome.Grass, to = GroundBiome.Snow, prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Ground/Ground_MainGrass_ToSonw.prefab") },
                new BiomePrefabSet { from = GroundBiome.Grass, to = GroundBiome.Break, prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Ground/Ground_MainGrass_ToBreak.prefab") },
                new BiomePrefabSet { from = GroundBiome.Snow, to = GroundBiome.Grass, prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Ground/Ground_MainSnow_ToGrass.prefab") },
                new BiomePrefabSet { from = GroundBiome.Snow, to = GroundBiome.Break, prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Ground/Ground_MainSnow_ToBreak.prefab") },
                new BiomePrefabSet { from = GroundBiome.Break, to = GroundBiome.Grass, prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Ground/Ground_MainBreak_ToGrass.prefab") },
                new BiomePrefabSet { from = GroundBiome.Break, to = GroundBiome.Snow, prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Ground/Ground_MainBreak_ToSnow.prefab") }
            };
        }
#endif
    }
}
