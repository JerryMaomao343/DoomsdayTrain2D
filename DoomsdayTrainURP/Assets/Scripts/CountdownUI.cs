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
    [SerializeField] private RectTransform popTarget;
    [SerializeField] private bool overrideFillColor;
    [SerializeField] private Color fillColor = new Color(0.62f, 0.62f, 0.62f, 0.95f);
    [SerializeField] private bool generateRingSpriteIfMissing = true;
    [SerializeField] private int ringTextureSize = 128;
    [SerializeField] [Range(0.1f, 0.95f)] private float innerRadiusRatio = 0.7f;
    [SerializeField] private float popStartScale = 0.82f;
    [SerializeField] private float popDuration = 0.28f;
    [SerializeField] private Ease popEase = Ease.OutBack;

    private Tween countdownTween;
    private Tween popTween;
    private Sprite runtimeRingSprite;
    private Vector3 popTargetScale = Vector3.one;

    public event Action Completed;

    void Reset()
    {
        AutoBindEditorReferences();
        CachePopTargetScale();
    }

    void Awake()
    {
        AutoBindEditorReferences();
        CachePopTargetScale();
        ApplyFillColor();
        EnsureRingSprite();
        gameObject.SetActive(false);
    }

    void OnValidate()
    {
        AutoBindEditorReferences();
        CachePopTargetScale();
        ApplyFillColor();
        EnsureRingSprite();
    }

    public bool Play(float duration)
    {
        if (!HasRequiredReferences())
        {
            Debug.LogError("CountdownUI is missing a fill image or countdown label.", this);
            return false;
        }

        countdownTween?.Kill();
        popTween?.Kill();
        ApplyFillColor();
        EnsureRingSprite();
        gameObject.SetActive(true);
        PlayPopAnimation();
        UpdateVisuals(duration, duration);

        countdownTween = DOVirtual.Float(duration, 0f, duration, remaining => UpdateVisuals(remaining, duration))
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
        ResetPopAnimation();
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

    void AutoBindEditorReferences()
    {
        if (fillRing == null)
            fillRing = FindFilledImage();

        if (countdownLabel == null)
            countdownLabel = GetComponentInChildren<TMP_Text>(true);

        if (legacyCountdownLabel == null)
            legacyCountdownLabel = GetComponentInChildren<Text>(true);

        if (popTarget == null)
            popTarget = transform as RectTransform;
    }

    Image FindFilledImage()
    {
        Image[] images = GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            if (images[i] != null && images[i].type == Image.Type.Filled)
                return images[i];
        }

        return null;
    }

    bool HasRequiredReferences()
    {
        return fillRing != null && (countdownLabel != null || legacyCountdownLabel != null);
    }

    void ApplyFillColor()
    {
        if (overrideFillColor && fillRing != null)
            fillRing.color = fillColor;
    }

    void EnsureRingSprite()
    {
        if (!generateRingSpriteIfMissing || fillRing == null || fillRing.sprite != null)
            return;

        if (runtimeRingSprite == null)
            runtimeRingSprite = CreateRingSprite();

        fillRing.sprite = runtimeRingSprite;
    }

    void CachePopTargetScale()
    {
        if (popTarget != null)
            popTargetScale = popTarget.localScale;
    }

    void PlayPopAnimation()
    {
        if (popTarget == null)
            return;

        popTarget.localScale = popTargetScale * popStartScale;
        popTween = popTarget.DOScale(popTargetScale, popDuration)
            .SetEase(popEase)
            .SetUpdate(true);
    }

    void ResetPopAnimation()
    {
        if (popTarget != null)
            popTarget.localScale = popTargetScale;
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
        return Sprite.Create(texture, new Rect(0f, 0f, ringTextureSize, ringTextureSize), new Vector2(0.5f, 0.5f));
    }

    void OnDestroy()
    {
        countdownTween?.Kill();
        popTween?.Kill();

        if (runtimeRingSprite != null)
            Destroy(runtimeRingSprite);
    }
}
