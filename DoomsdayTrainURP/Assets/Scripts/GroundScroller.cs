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

    [Header("Chunks")]
    [Tooltip("The rearmost chunk behind the train.")]
    [SerializeField] private Transform lastChunk;
    [Tooltip("The chunk currently under the train.")]
    [SerializeField] private Transform middleChunk;
    [Tooltip("The chunk in front of the train.")]
    [SerializeField] private Transform frontChunk;
    [SerializeField] private bool autoDiscoverChunks = true;

    [Header("Chunk Content")]
    [Tooltip("Turns initial chunk instances into stable moving slots and swaps visual content on recycled front chunks.")]
    [SerializeField] private bool enableContentSwapping = true;
    [SerializeField] private string contentRootName = "ChunkContent";

    private float originalSpeed;
    private float chunkSpacing;
    private float middleAnchorZ;
    private Tween speedTween;

    public event Action<Transform> FrontChunkRecycled;

    public bool IsScrolling => scrollSpeed > 0.01f;
    public Vector3 ScrollVelocity => Vector3.forward * scrollSpeed;
    public float OriginalSpeed => originalSpeed;
    public float SpeedNormalized => originalSpeed > 0.01f ? Mathf.Clamp01(scrollSpeed / originalSpeed) : 0f;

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
        NormalizeInitialChunkSlots();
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
        Transform recycledChunk = lastChunk;
        Transform newLast = middleChunk;
        Transform newMiddle = frontChunk;

        Vector3 recycledPosition = frontChunk.position;
        recycledPosition.z -= chunkSpacing;
        recycledChunk.position = recycledPosition;

        lastChunk = newLast;
        middleChunk = newMiddle;
        frontChunk = recycledChunk;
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

    public void ReplaceChunkContent(Transform chunk, GameObject contentPrefab)
    {
        if (!enableContentSwapping || chunk == null || contentPrefab == null)
            return;

        Transform contentRoot = EnsureContentRoot(chunk);
        for (int i = contentRoot.childCount - 1; i >= 0; i--)
            Destroy(contentRoot.GetChild(i).gameObject);

        GameObject content = Instantiate(contentPrefab, contentRoot);
        content.name = contentPrefab.name;
        Transform contentTransform = content.transform;
        contentTransform.localPosition = Vector3.zero;
        contentTransform.localRotation = Quaternion.identity;
        contentTransform.localScale = Vector3.one;
        DisableNestedScrollers(content);
    }

    void NormalizeInitialChunkSlots()
    {
        if (!enableContentSwapping || !IsController)
            return;

        NormalizeChunkSlot(lastChunk);
        NormalizeChunkSlot(middleChunk);
        NormalizeChunkSlot(frontChunk);
    }

    void NormalizeChunkSlot(Transform chunk)
    {
        if (chunk == null || chunk.Find(contentRootName) != null)
            return;

        GameObject contentRootObject = new GameObject(contentRootName);
        Transform contentRoot = contentRootObject.transform;
        contentRoot.SetParent(chunk, false);

        for (int i = chunk.childCount - 2; i >= 0; i--)
        {
            Transform child = chunk.GetChild(i);
            child.SetParent(contentRoot, true);
        }
    }

    Transform EnsureContentRoot(Transform chunk)
    {
        Transform contentRoot = chunk.Find(contentRootName);
        if (contentRoot != null)
            return contentRoot;

        GameObject contentRootObject = new GameObject(contentRootName);
        contentRoot = contentRootObject.transform;
        contentRoot.SetParent(chunk, false);
        return contentRoot;
    }

    void DisableNestedScrollers(GameObject content)
    {
        GroundScroller[] nestedScrollers = content.GetComponentsInChildren<GroundScroller>(true);
        for (int i = 0; i < nestedScrollers.Length; i++)
        {
            if (nestedScrollers[i] != this)
                nestedScrollers[i].enabled = false;
        }
    }

    void OnDestroy()
    {
        speedTween?.Kill();
    }
}
