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

    private struct QueuedChunk
    {
        public QueuedChunk(GameObject prefab, GroundBiome biome)
        {
            Prefab = prefab;
            Biome = biome;
        }

        public GameObject Prefab { get; }
        public GroundBiome Biome { get; }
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

    private readonly Queue<QueuedChunk> travelQueue = new Queue<QueuedChunk>();
    private GroundBiome pendingDestination;
    private bool hasPendingDestination;

    public event Action OnTravelStateChanged;

    public GroundBiome CurrentBiome => currentBiome;
    public GroundBiome PendingDestination => hasPendingDestination ? pendingDestination : currentBiome;
    public bool IsTravelTransitionActive => travelQueue.Count > 0;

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
    }

    void OnEnable()
    {
        if (groundScroller != null)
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

        travelQueue.Clear();
        travelQueue.Enqueue(new QueuedChunk(transitionPrefab, currentBiome));
        travelQueue.Enqueue(new QueuedChunk(destinationPrefab, destination));
        travelQueue.Enqueue(new QueuedChunk(destinationPrefab, destination));

        pendingDestination = destination;
        hasPendingDestination = true;
        OnTravelStateChanged?.Invoke();
        return true;
    }

    private void HandleFrontChunkRecycled(Transform frontChunk)
    {
        if (frontChunk == null)
            return;

        QueuedChunk nextChunk;
        if (travelQueue.Count > 0)
        {
            nextChunk = travelQueue.Dequeue();
            groundScroller.ReplaceChunkContent(frontChunk, nextChunk.Prefab);

            if (travelQueue.Count == 0 && hasPendingDestination)
            {
                currentBiome = pendingDestination;
                hasPendingDestination = false;
            }

            OnTravelStateChanged?.Invoke();
            return;
        }

        GameObject mainPrefab = GetMainPrefab(currentBiome);
        if (mainPrefab != null)
            groundScroller.ReplaceChunkContent(frontChunk, mainPrefab);
    }

    private GameObject GetMainPrefab(GroundBiome biome)
    {
        switch (biome)
        {
            case GroundBiome.Grass:
                return grassPrefab;
            case GroundBiome.Snow:
                return snowPrefab;
            case GroundBiome.Break:
                return breakPrefab;
            default:
                return null;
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

    private void CacheReferences()
    {
        if (trainController == null)
            trainController = TrainController.Instance;

        if (trainController == null)
            trainController = FindObjectOfType<TrainController>();

        if (groundScroller == null && trainController != null)
            groundScroller = trainController.GroundScroller;

        if (groundScroller == null)
            groundScroller = FindObjectOfType<GroundScroller>();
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
