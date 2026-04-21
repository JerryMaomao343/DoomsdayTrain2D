using System;
using DG.Tweening;
using UnityEngine;

[RequireComponent(typeof(RectTransform))]
public class UITrainInfoView : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private RectTransform pivotPoint;
    [SerializeField] private UIVerticalBar temperatureBar;
    [SerializeField] private UIVerticalBar stabilityBar;
    [SerializeField] private UIVerticalBar healthBar;
    [SerializeField] private UIVerticalBar thermometerBar;

    [Header("World Anchor Offset")]
    [SerializeField] private Vector3 worldAnchorOffset = new Vector3(0f, 3f, 0f);

    [Header("Animation")]
    [SerializeField] private float openDuration = 0.28f;
    [SerializeField] private float closeDuration = 0.18f;
    [SerializeField] private float inactiveAlpha = 0.5f;
    [SerializeField] private float alphaFadeDuration = 0.2f;

    [Header("Gradients")]
    [SerializeField] private Gradient temperatureGradient;
    [SerializeField] private Gradient stabilityGradient;
    [SerializeField] private Gradient healthGradient;

    private RectTransform rectTransform;
    private RectTransform parentCanvasRect;
    private Canvas parentCanvas;
    private Transform worldAnchor;
    private TrainCarShake worldAnchorShake;
    private TrainCarStats stats;
    private Tween fadeTween;
    private Tween activeAlphaTween;
    private CanvasGroup canvasGroup;
    private Camera worldCamera;
    private bool initialized;
    private int carIndex = -1;
    private bool isActiveCar = true;
    private float currentTargetAlpha = 1f;

    public Vector3 WorldAnchorOffset
    {
        get => worldAnchorOffset;
        set => worldAnchorOffset = value;
    }

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        EnsureCanvasGroup();
        AutoBind();
        EnsureGradients();
    }

    void Reset()
    {
        AutoBind();
    }

    void OnValidate()
    {
        AutoBind();
    }

    void AutoBind()
    {
        if (pivotPoint == null)
        {
            Transform t = transform.Find("PivotPoint");
            if (t != null) pivotPoint = t as RectTransform;
        }
        if (temperatureBar == null)
        {
            Transform t = transform.Find("TemperatureBar");
            if (t != null) temperatureBar = t.GetComponent<UIVerticalBar>();
        }
        if (stabilityBar == null)
        {
            Transform t = transform.Find("StabilityBar");
            if (t != null) stabilityBar = t.GetComponent<UIVerticalBar>();
        }
        if (healthBar == null)
        {
            Transform t = transform.Find("HealthBar");
            if (t != null) healthBar = t.GetComponent<UIVerticalBar>();
        }
        if (thermometerBar == null)
        {
            Transform t = transform.Find("ThermometerBar");
            if (t != null) thermometerBar = t.GetComponent<UIVerticalBar>();
        }
    }

    void OnDestroy()
    {
        fadeTween?.Kill();
        activeAlphaTween?.Kill();
        if (stats != null)
            stats.OnStatsChanged -= RefreshAll;
    }

    public void Bind(TrainCarStats carStats, Transform anchor, Canvas canvas, Camera camera, int index = -1)
    {
        if (rectTransform == null)
            rectTransform = GetComponent<RectTransform>();

        EnsureGradients();

        if (stats != null)
            stats.OnStatsChanged -= RefreshAll;

        stats = carStats;
        worldAnchor = anchor;
        worldAnchorShake = anchor != null ? anchor.GetComponent<TrainCarShake>() : null;
        carIndex = index;
        parentCanvas = canvas;
        parentCanvasRect = canvas != null ? canvas.transform as RectTransform : null;
        worldCamera = camera;

        ApplyGradients();

        if (stats != null)
            stats.OnStatsChanged += RefreshAll;

        initialized = true;
        RefreshAll();
        UpdateScreenPosition();
    }

    public void SetWorldAnchor(Transform t)
    {
        worldAnchor = t;
        worldAnchorShake = t != null ? t.GetComponent<TrainCarShake>() : null;
    }

    public void PlayOpen()
    {
        fadeTween?.Kill();
        activeAlphaTween?.Kill();
        if (rectTransform == null)
            rectTransform = GetComponent<RectTransform>();
        EnsureCanvasGroup();
        rectTransform.localScale = Vector3.one;
        canvasGroup.alpha = 0f;
        gameObject.SetActive(true);
        float target = ComputeTargetAlpha();
        currentTargetAlpha = target;
        fadeTween = canvasGroup.DOFade(target, openDuration).SetEase(Ease.OutSine).SetUpdate(true);
    }

    public void SetActiveCar(bool active)
    {
        if (isActiveCar == active) return;
        isActiveCar = active;
        ApplyActiveAlpha();
    }

    float ComputeTargetAlpha() => isActiveCar ? 1f : inactiveAlpha;

    void ApplyActiveAlpha()
    {
        if (canvasGroup == null) return;
        if (fadeTween != null && fadeTween.IsActive()) return;
        float target = ComputeTargetAlpha();
        if (Mathf.Approximately(currentTargetAlpha, target)) return;
        currentTargetAlpha = target;
        activeAlphaTween?.Kill();
        activeAlphaTween = canvasGroup.DOFade(target, alphaFadeDuration).SetEase(Ease.OutSine).SetUpdate(true);
    }

    public void PlayClose(Action onComplete)
    {
        fadeTween?.Kill();
        if (rectTransform == null)
            rectTransform = GetComponent<RectTransform>();
        EnsureCanvasGroup();
        fadeTween = canvasGroup.DOFade(0f, closeDuration).SetEase(Ease.InSine).SetUpdate(true)
            .OnComplete(() =>
            {
                gameObject.SetActive(false);
                onComplete?.Invoke();
            });
    }

    void EnsureCanvasGroup()
    {
        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }
    }

    void LateUpdate()
    {
        if (!initialized) return;
        UpdateScreenPosition();
    }

    void UpdateScreenPosition()
    {
        if (worldAnchor == null || parentCanvasRect == null || worldCamera == null || rectTransform == null)
            return;

        Vector3 basePos = worldAnchorShake != null ? worldAnchorShake.Center : worldAnchor.position;
        Vector3 worldPos = basePos + worldAnchorOffset;
        Vector3 viewport = worldCamera.WorldToViewportPoint(worldPos);
        bool visible = viewport.z > 0f;
        if (rectTransform.gameObject.activeSelf != visible && !fadeTween.IsActive())
        {
            rectTransform.gameObject.SetActive(visible);
        }
        if (!visible) return;

        Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(worldCamera, worldPos);
        Camera canvasCam = (parentCanvas != null && parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : parentCanvas?.worldCamera;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentCanvasRect, screenPos, canvasCam, out Vector2 local))
        {
            Vector2 pivotOffset = pivotPoint != null ? pivotPoint.anchoredPosition : Vector2.zero;
            rectTransform.anchoredPosition = local - pivotOffset;
        }
    }

    void RefreshAll()
    {
        if (stats == null) return;

        ApplyBar(temperatureBar, TrainStatKind.Temperature);
        ApplyBar(stabilityBar, TrainStatKind.Stability);
        ApplyBar(healthBar, TrainStatKind.Health);
        ApplyBar(thermometerBar, TrainStatKind.Thermometer);
    }

    void ApplyBar(UIVerticalBar bar, TrainStatKind kind)
    {
        if (bar == null || stats == null) return;
        stats.GetRange(kind, out float min, out float max);
        bar.SetRange(min, max);
        bar.SetValue(stats.GetValue(kind));
    }

    void ApplyGradients()
    {
        if (temperatureBar != null && temperatureGradient != null) temperatureBar.SetGradient(temperatureGradient);
        if (stabilityBar != null && stabilityGradient != null) stabilityBar.SetGradient(stabilityGradient);
        if (healthBar != null && healthGradient != null) healthBar.SetGradient(healthGradient);
        if (thermometerBar != null && temperatureGradient != null) thermometerBar.SetGradient(temperatureGradient);
    }

    void EnsureGradients()
    {
        if (temperatureGradient == null || temperatureGradient.colorKeys == null || temperatureGradient.colorKeys.Length == 0)
            temperatureGradient = BuildTemperatureGradient();
        if (stabilityGradient == null || stabilityGradient.colorKeys == null || stabilityGradient.colorKeys.Length == 0)
            stabilityGradient = BuildHealthLikeGradient();
        if (healthGradient == null || healthGradient.colorKeys == null || healthGradient.colorKeys.Length == 0)
            healthGradient = BuildHealthLikeGradient();
    }

    static Gradient BuildTemperatureGradient()
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.20f, 0.55f, 1.00f), 0.0f),
                new GradientColorKey(new Color(0.35f, 0.85f, 0.45f), 0.5f),
                new GradientColorKey(new Color(1.00f, 0.30f, 0.25f), 1.0f),
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(1f, 1f),
            });
        return g;
    }

    static Gradient BuildHealthLikeGradient()
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1.00f, 0.30f, 0.25f), 0.0f),
                new GradientColorKey(new Color(0.95f, 0.78f, 0.20f), 0.5f),
                new GradientColorKey(new Color(0.35f, 0.85f, 0.45f), 1.0f),
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(1f, 1f),
            });
        return g;
    }
}
