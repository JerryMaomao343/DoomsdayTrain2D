using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CountdownUI : MonoBehaviour
{
    [SerializeField] private Image fillRing;
    [SerializeField] private TMP_Text countdownLabel;
    [SerializeField] private Text legacyCountdownLabel;
    [SerializeField] private bool overrideFillColor;
    [SerializeField] private Color fillColor = new Color(0.62f, 0.62f, 0.62f, 0.95f);
    [SerializeField] private int ringTextureSize = 128;
    [SerializeField] [Range(0.1f, 0.95f)] private float innerRadiusRatio = 0.7f;
    [SerializeField] private float popStartScale = 0.82f;
    [SerializeField] private float popDuration = 0.28f;
    [SerializeField] private Ease popEase = Ease.OutBack;

    private Tween countdownTween;
    private Tween popTween;
    private Sprite ringSprite;
    private RectTransform[] popTargets;
    private Vector3[] popTargetScales;

    public event Action Completed;

    void Awake()
    {
        AutoBindReferences();
        CachePopTargets();
        EnsureRingSprite();
        ApplyFillColor();
        gameObject.SetActive(false);
    }

    void OnValidate()
    {
        AutoBindReferences();
        ApplyFillColor();
    }

    public bool Play(float duration)
    {
        AutoBindReferences();
        EnsureRingSprite();
        ApplyFillColor();

        if (fillRing == null || (countdownLabel == null && legacyCountdownLabel == null))
        {
            Debug.LogError("CountdownUI is missing a fill image or countdown label.", this);
            return false;
        }

        countdownTween?.Kill();
        popTween?.Kill();
        gameObject.SetActive(true);
        PlayPopAnimation();
        UpdateVisuals(duration, duration);

        countdownTween = DOVirtual.Float(duration, 0f, duration, remaining =>
        {
            UpdateVisuals(remaining, duration);
        })
        .SetEase(Ease.Linear)
        .OnComplete(() =>
        {
            UpdateVisuals(0f, duration);
            gameObject.SetActive(false);
            Completed?.Invoke();
        });

        return true;
    }

    public void HideImmediate()
    {
        countdownTween?.Kill();
        popTween?.Kill();
        ResetPopTargets();
        gameObject.SetActive(false);
    }

    void UpdateVisuals(float remaining, float duration)
    {
        if (fillRing != null)
            fillRing.fillAmount = duration <= 0f ? 0f : Mathf.Clamp01(remaining / duration);

        string text = Mathf.CeilToInt(Mathf.Max(remaining, 0f)).ToString();
        if (countdownLabel != null)
            countdownLabel.text = text;
        if (legacyCountdownLabel != null)
            legacyCountdownLabel.text = text;
    }

    void AutoBindReferences()
    {
        if (fillRing == null)
        {
            Image[] images = GetComponentsInChildren<Image>(true);
            Image fallback = null;

            for (int i = 0; i < images.Length; i++)
            {
                Image image = images[i];
                if (image == null || image.type != Image.Type.Filled)
                    continue;

                if (image.name.IndexOf("fill", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    fillRing = image;
                    break;
                }

                fallback = image;
            }

            if (fillRing == null)
                fillRing = fallback;
        }

        if (countdownLabel == null)
            countdownLabel = GetComponentInChildren<TMP_Text>(true);

        if (legacyCountdownLabel == null)
            legacyCountdownLabel = GetComponentInChildren<Text>(true);
    }

    void ApplyFillColor()
    {
        if (overrideFillColor && fillRing != null)
            fillRing.color = fillColor;
    }

    void PlayPopAnimation()
    {
        CachePopTargets();
        ResetPopTargets(popStartScale);

        Sequence sequence = DOTween.Sequence();
        for (int i = 0; i < popTargets.Length; i++)
        {
            RectTransform target = popTargets[i];
            Vector3 targetScale = popTargetScales[i];
            if (target == null)
                continue;

            sequence.Join(target.DOScale(targetScale, popDuration).SetEase(popEase));
        }

        popTween = sequence;
    }

    void CachePopTargets()
    {
        Image[] images = GetComponentsInChildren<Image>(true);
        popTargets = new RectTransform[images.Length];
        popTargetScales = new Vector3[images.Length];

        for (int i = 0; i < images.Length; i++)
        {
            RectTransform rect = images[i] != null ? images[i].rectTransform : null;
            popTargets[i] = rect;
            popTargetScales[i] = rect != null ? rect.localScale : Vector3.one;
        }
    }

    void ResetPopTargets(float multiplier = 1f)
    {
        if (popTargets == null || popTargetScales == null)
            return;

        for (int i = 0; i < popTargets.Length; i++)
        {
            if (popTargets[i] != null)
                popTargets[i].localScale = popTargetScales[i] * multiplier;
        }
    }

    void EnsureRingSprite()
    {
        if (ringSprite == null)
            ringSprite = CreateRingSprite();

        Image[] images = GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            if (images[i] != null && images[i].type == Image.Type.Filled)
                images[i].sprite = ringSprite;
        }
    }

    Sprite CreateRingSprite()
    {
        Texture2D texture = new Texture2D(ringTextureSize, ringTextureSize, TextureFormat.RGBA32, false);
        float center = ringTextureSize / 2f;
        float outerRadius = center;
        float innerRadius = center * innerRadiusRatio;

        for (int y = 0; y < ringTextureSize; y++)
        {
            for (int x = 0; x < ringTextureSize; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                texture.SetPixel(x, y, distance >= innerRadius && distance <= outerRadius ? Color.white : Color.clear);
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, ringTextureSize, ringTextureSize), new Vector2(0.5f, 0.5f));
    }

    void OnDestroy()
    {
        countdownTween?.Kill();
        popTween?.Kill();
    }
}
