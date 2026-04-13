using DG.Tweening;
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

    private float originalSpeed;
    private float chunkSpacing;
    private float middleAnchorZ;
    private Tween speedTween;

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

    void OnDestroy()
    {
        speedTween?.Kill();
    }
}
