using UnityEngine;
using DG.Tweening;

public class GroundScroller : MonoBehaviour
{
    [Header("滚动设置")]
    [Tooltip("地面移动速度（米/秒）")]
    public float scrollSpeed = 15f;

    [Tooltip("单段铁轨长度，移动超过此距离后回弹")]
    public float segmentLength = 44.18f;

    private Vector3 startPos;
    private float originalSpeed;
    private Tween speedTween;

    public Vector3 ScrollVelocity => Vector3.forward * scrollSpeed;

    void Start()
    {
        startPos = transform.position;
        originalSpeed = scrollSpeed;
    }

    void Update()
    {
        transform.position += ScrollVelocity * Time.deltaTime;

        float moved = transform.position.z - startPos.z;
        if (moved >= segmentLength)
        {
            Vector3 pos = transform.position;
            pos.z -= segmentLength;
            transform.position = pos;
        }
    }

    public void StartBrake(float duration)
    {
        speedTween?.Kill();
        speedTween = DOTween.To(() => scrollSpeed, x => scrollSpeed = x, 0f, duration)
            .SetEase(Ease.InOutSine);
    }

    public void Resume(float duration)
    {
        speedTween?.Kill();
        speedTween = DOTween.To(() => scrollSpeed, x => scrollSpeed = x, originalSpeed, duration)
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
