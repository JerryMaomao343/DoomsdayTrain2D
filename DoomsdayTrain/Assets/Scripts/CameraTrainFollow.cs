using UnityEngine;
using DG.Tweening;

/// <summary>
/// 镜头微晃效果，模拟在火车上拍摄的感觉。
/// </summary>
public class CameraTrainFollow : MonoBehaviour
{
    [Header("镜头微晃")]
    [Tooltip("位置抖动强度")]
    public float shakeAmount = 0.015f;
    [Tooltip("位置抖动周期（秒）")]
    public float shakeDuration = 0.25f;

    [Tooltip("旋转抖动角度")]
    public float rotShakeAmount = 0.1f;
    [Tooltip("旋转抖动周期（秒）")]
    public float rotShakeDuration = 0.6f;

    private Vector3 originalPos;
    private Vector3 originalRot;

    void Start()
    {
        originalPos = transform.localPosition;
        originalRot = transform.localEulerAngles;

        // 轻微上下晃动
        transform.DOLocalMoveY(originalPos.y + shakeAmount, shakeDuration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo);

        // 轻微左右晃动
        transform.DOLocalMoveX(originalPos.x + shakeAmount * 0.5f, shakeDuration * 1.3f)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo);

        // 轻微旋转
        transform.DOLocalRotate(
            new Vector3(originalRot.x + rotShakeAmount, originalRot.y, originalRot.z + rotShakeAmount * 0.5f),
            rotShakeDuration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo);
    }

    void OnDestroy()
    {
        transform.DOKill();
    }
}
