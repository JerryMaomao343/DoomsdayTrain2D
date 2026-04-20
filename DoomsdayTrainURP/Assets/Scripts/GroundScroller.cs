using DG.Tweening;
using System;
using UnityEngine;

public class GroundScroller : MonoBehaviour
{
    [Header("Scroll")]
    [Tooltip("Ground scroll speed in meters per second.")]
    public float scrollSpeed = 15f;

    [Tooltip("Fallback chunk spacing if it cannot be inferred from scene placement.")]
    public float segmentLength = 44.18f;

    [Header("Chunk Slots")]
    [Tooltip("The rearmost chunk slot behind the train.")]
    [SerializeField] private Transform lastChunk;
    [Tooltip("The chunk slot currently under the train.")]
    [SerializeField] private Transform middleChunk;
    [Tooltip("The chunk slot in front of the train.")]
    [SerializeField] private Transform frontChunk;
    [SerializeField] private bool autoDiscoverChunks = true;

    private float originalSpeed;
    private float chunkSpacing;
    private float middleAnchorZ;
    private Tween speedTween;

    public event Action<Transform> FrontChunkRecycled;

    public bool IsScrolling => scrollSpeed > 0.01f;
    public Vector3 ScrollVelocity => Vector3.forward * scrollSpeed;
    public float OriginalSpeed => originalSpeed;
    public float SpeedNormalized => originalSpeed > 0.01f ? Mathf.Clamp01(scrollSpeed / originalSpeed) : 0f;
    public Transform LastChunk => lastChunk;
    public Transform MiddleChunk => middleChunk;
    public Transform FrontChunk => frontChunk;
    public float ChunkSpacing => chunkSpacing;
    public float MiddleAnchorZ => middleAnchorZ;

    void Reset()
    {
        AutoDiscoverChunkReferences();
    }

    void OnValidate()
    {
        AutoDiscoverChunkReferences();
    }

    void Awake()
    {
        AutoDiscoverChunkReferences();
        originalSpeed = scrollSpeed;
        chunkSpacing = ResolveChunkSpacing();
        middleAnchorZ = middleChunk != null ? middleChunk.position.z : transform.position.z;
    }

    void AutoDiscoverChunkReferences()
    {
        if (!autoDiscoverChunks)
            return;

        GroundScroller[] scrollers = FindObjectsOfType<GroundScroller>(true);
        if (lastChunk == null)
            lastChunk = FindChunk(scrollers, "Last", "Back");

        if (middleChunk == null)
            middleChunk = FindChunk(scrollers, "Mid", "Middle");

        if (frontChunk == null)
            frontChunk = FindChunk(scrollers, "Front");
    }

    Transform FindChunk(GroundScroller[] scrollers, params string[] keywords)
    {
        for (int i = 0; i < scrollers.Length; i++)
        {
            Transform candidate = scrollers[i].transform;
            for (int j = 0; j < keywords.Length; j++)
            {
                if (candidate.name.IndexOf(keywords[j], System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return candidate;
            }
        }

        return null;
    }

    float ResolveChunkSpacing()
    {
        float distanceToFront = middleChunk != null && frontChunk != null
            ? Mathf.Abs(middleChunk.position.z - frontChunk.position.z)
            : 0f;

        float distanceToLast = middleChunk != null && lastChunk != null
            ? Mathf.Abs(lastChunk.position.z - middleChunk.position.z)
            : 0f;

        float inferred = Mathf.Max(distanceToFront, distanceToLast);
        return inferred > 0.01f ? inferred : Mathf.Max(segmentLength, 1f);
    }

    bool IsController => lastChunk != null && middleChunk != null && frontChunk != null;

    void Update()
    {
        if (!IsController)
            return;

        Vector3 delta = ScrollVelocity * Time.deltaTime;
        lastChunk.position += delta;
        middleChunk.position += delta;
        frontChunk.position += delta;

        if (frontChunk.position.z >= middleAnchorZ)
            RecycleChunks();
    }

    void RecycleChunks()
    {
        Transform newLast = middleChunk;
        Transform newMiddle = frontChunk;
        Transform recycled = lastChunk;

        Vector3 recycledPosition = frontChunk.position;
        recycledPosition.z -= chunkSpacing;
        recycled.position = recycledPosition;

        lastChunk = newLast;
        middleChunk = newMiddle;
        frontChunk = recycled;
        FrontChunkRecycled?.Invoke(frontChunk);
    }

    public void StartBrake(float duration)
    {
        speedTween?.Kill();
        speedTween = DOTween.To(() => scrollSpeed, value => scrollSpeed = value, 0f, duration)
            .SetEase(Ease.InOutSine);
    }

    public void Resume(float duration)
    {
        speedTween?.Kill();
        speedTween = DOTween.To(() => scrollSpeed, value => scrollSpeed = value, originalSpeed, duration)
            .SetEase(Ease.InOutSine);
    }

    public Vector3 GetScrollDelta(float deltaTime)
    {
        return ScrollVelocity * deltaTime;
    }

    public void SetChunkPrefab(Transform chunk, GameObject prefab)
    {
        if (chunk == null || prefab == null)
            return;

        for (int i = chunk.childCount - 1; i >= 0; i--)
        {
            Transform child = chunk.GetChild(i);
#if UNITY_EDITOR
            if (!Application.isPlaying)
                DestroyImmediate(child.gameObject);
            else
                Destroy(child.gameObject);
#else
            Destroy(child.gameObject);
#endif
        }

        GameObject content = Instantiate(prefab, chunk);
        StripControllerComponents(content);

        Transform contentTransform = content.transform;
        contentTransform.localPosition = Vector3.zero;
        contentTransform.localRotation = Quaternion.identity;
        contentTransform.localScale = Vector3.one;

        chunk.name = prefab.name;

        while (contentTransform.childCount > 0)
        {
            Transform child = contentTransform.GetChild(0);
            child.SetParent(chunk, false);
        }

#if UNITY_EDITOR
        if (!Application.isPlaying)
            DestroyImmediate(content);
        else
            Destroy(content);
#else
        Destroy(content);
#endif
    }

    static void StripControllerComponents(GameObject instance)
    {
        if (instance == null)
            return;

        GroundScroller[] scrollers = instance.GetComponentsInChildren<GroundScroller>(true);
        for (int i = 0; i < scrollers.Length; i++)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) DestroyImmediate(scrollers[i]);
            else Destroy(scrollers[i]);
#else
            Destroy(scrollers[i]);
#endif
        }

        GroundBiomeTravelController[] travels = instance.GetComponentsInChildren<GroundBiomeTravelController>(true);
        for (int i = 0; i < travels.Length; i++)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) DestroyImmediate(travels[i]);
            else Destroy(travels[i]);
#else
            Destroy(travels[i]);
#endif
        }

        GroundBiomeAtmosphereController[] atmos = instance.GetComponentsInChildren<GroundBiomeAtmosphereController>(true);
        for (int i = 0; i < atmos.Length; i++)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) DestroyImmediate(atmos[i]);
            else Destroy(atmos[i]);
#else
            Destroy(atmos[i]);
#endif
        }
    }

    void OnDestroy()
    {
        speedTween?.Kill();
    }
}
