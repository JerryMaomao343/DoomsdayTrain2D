using DG.Tweening;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class EnemyDeadEffectBurst : MonoBehaviour
{
    [SerializeField] private float duration = 0.2f;
    [SerializeField] private float startScale = 0.5f;
    [SerializeField] private float peakScale = 1f;

    private Tween scaleTween;
    private Vector3 baseScale;

    private void Awake()
    {
        baseScale = transform.localScale;
    }

    private void OnEnable()
    {
        Play();
    }

    private void OnDisable()
    {
        scaleTween?.Kill();
        scaleTween = null;
    }

    private void OnDestroy()
    {
        scaleTween?.Kill();
    }

    public void Play()
    {
        scaleTween?.Kill();

        float clampedDuration = Mathf.Max(0.01f, duration);
        float halfDuration = clampedDuration * 0.5f;
        float initialScale = Mathf.Max(0f, startScale);
        float targetPeak = Mathf.Max(initialScale, peakScale);
        Vector3 resolvedBaseScale = baseScale == Vector3.zero ? Vector3.one : baseScale;

        transform.localScale = resolvedBaseScale * initialScale;
        scaleTween = DOTween.Sequence()
            .Append(transform.DOScale(resolvedBaseScale * targetPeak, halfDuration).SetEase(Ease.OutQuad))
            .Append(transform.DOScale(Vector3.zero, halfDuration).SetEase(Ease.InQuad))
            .SetUpdate(false)
            .OnComplete(() => CombatObjectPool.Release(gameObject));
    }
}
