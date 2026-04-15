using DG.Tweening;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class AudioReactiveScalePulse : MonoBehaviour
{
    [SerializeField] private AudioSource targetAudioSource;
    [SerializeField] private float pulseScaleMultiplier = 1.04f;
    [SerializeField] private float pulseDuration = 0.65f;

    private Tween pulseTween;
    private Vector3 baseScale;

    private void Awake()
    {
        baseScale = transform.localScale;

        if (targetAudioSource == null)
            targetAudioSource = GetComponent<AudioSource>();
    }

    private void OnEnable()
    {
        RefreshPulseState();
    }

    private void Update()
    {
        RefreshPulseState();
    }

    private void OnDisable()
    {
        StopPulse();
    }

    private void OnDestroy()
    {
        pulseTween?.Kill();
    }

    private void RefreshPulseState()
    {
        bool shouldPulse = targetAudioSource != null && targetAudioSource.isPlaying;
        if (shouldPulse)
        {
            if (pulseTween == null || !pulseTween.IsActive())
                StartPulse();
        }
        else
        {
            StopPulse();
        }
    }

    private void StartPulse()
    {
        pulseTween?.Kill();
        transform.localScale = baseScale;

        pulseTween = transform
            .DOScale(baseScale * Mathf.Max(1f, pulseScaleMultiplier), Mathf.Max(0.05f, pulseDuration))
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo);
    }

    private void StopPulse()
    {
        if (pulseTween != null)
        {
            pulseTween.Kill();
            pulseTween = null;
        }

        transform.localScale = baseScale;
    }
}
