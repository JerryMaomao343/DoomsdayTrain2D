using DG.Tweening;
using UnityEngine;

public class GroundScroller : MonoBehaviour
{
    [Header("Scroll")]
    [Tooltip("Ground scroll speed in meters per second.")]
    public float scrollSpeed = 15f;

    [Tooltip("Segment length before looping the ground mesh.")]
    public float segmentLength = 44.18f;

    private Vector3 startPosition;
    private float originalSpeed;
    private Tween speedTween;

    public bool IsScrolling => scrollSpeed > 0.01f;
    public Vector3 ScrollVelocity => Vector3.forward * scrollSpeed;

    void Start()
    {
        startPosition = transform.position;
        originalSpeed = scrollSpeed;
    }

    void Update()
    {
        transform.position += ScrollVelocity * Time.deltaTime;

        float movedDistance = transform.position.z - startPosition.z;
        if (movedDistance < segmentLength)
            return;

        Vector3 position = transform.position;
        position.z -= segmentLength;
        transform.position = position;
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
