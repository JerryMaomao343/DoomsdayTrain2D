using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UIMapPanelView : MonoBehaviour
{
    [Header("Buttons")]
    [SerializeField] private Button grassButton;
    [SerializeField] private Button snowButton;
    [SerializeField] private Button breakButton;
    [SerializeField] private Button closeButton;

    [Header("Animation Roots")]
    [SerializeField] private RectTransform revealCircle;
    [SerializeField] private RectTransform contentRoot;
    [SerializeField] private CanvasGroup contentGroup;
    [SerializeField] private RectTransform locationButtonsRoot;
    [SerializeField] private RectTransform currentLocationMarker;

    [Header("Animation")]
    [SerializeField] private float revealDuration = 0.48f;
    [SerializeField] private float closeDuration = 0.28f;
    [SerializeField] private float contentFadeDuration = 0.22f;
    [SerializeField] private float buttonStagger = 0.045f;
    [SerializeField] private Color revealColor = new Color(1f, 0.91f, 0.68f, 1f);
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color currentColor = new Color(0.62f, 0.62f, 0.62f, 1f);
    [SerializeField] private Color disabledColor = new Color(0.68f, 0.68f, 0.68f, 1f);

    private GroundBiomeTravelController travelController;
    private Action closeRequested;
    private Tween activeTween;
    private Image rootImage;
    private Color rootImageColor;
    private UIAudioRouter uiAudioRouter;
    private readonly Dictionary<int, Vector3> buttonBaseScales = new Dictionary<int, Vector3>();
    private readonly Dictionary<int, Tween> buttonPressTweens = new Dictionary<int, Tween>();

    public Button GrassButton => grassButton;
    public Button SnowButton => snowButton;
    public Button BreakButton => breakButton;
    public Button CloseButton => closeButton;
    public RectTransform RevealCircle => revealCircle;
    public CanvasGroup ContentRoot => contentGroup;

    public bool TryGetBiomeIcon(GroundBiome biome, out Sprite sprite)
    {
        sprite = null;
        Button button = GetButtonForBiome(biome);
        if (button == null)
            return false;

        Image namedIcon = FindNamedIcon(button.transform, "Icon")
            ?? FindNamedIcon(button.transform, "LocationIcon")
            ?? FindNamedIcon(button.transform, "BiomeIcon");

        if (namedIcon != null && namedIcon.sprite != null)
        {
            sprite = namedIcon.sprite;
            return true;
        }

        Image targetImage = button.targetGraphic as Image;
        if (targetImage != null && targetImage.sprite != null)
        {
            sprite = targetImage.sprite;
            return true;
        }

        Image[] images = button.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            Image image = images[i];
            if (image == null || image.sprite == null)
                continue;

            if (image.name.IndexOf("Background", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;

            sprite = image.sprite;
            return true;
        }

        return false;
    }

    void Awake()
    {
        EnsureStructure();
        AutoBind();
        CaptureInitialState();
    }

    void OnDestroy()
    {
        activeTween?.Kill();

        foreach (Tween tween in buttonPressTweens.Values)
            tween?.Kill();

        if (travelController != null)
            travelController.OnTravelStateChanged -= RefreshState;
    }

    void Update()
    {
        RefreshCurrentLocationMarker();
    }

    public void Initialize(GroundBiomeTravelController controller, Action onCloseRequested, UIAudioRouter audioRouter)
    {
        EnsureStructure();
        AutoBind();

        if (travelController != null)
            travelController.OnTravelStateChanged -= RefreshState;

        travelController = controller;
        closeRequested = onCloseRequested;
        uiAudioRouter = audioRouter;

        if (travelController != null)
            travelController.OnTravelStateChanged += RefreshState;

        WireButtons();
        RefreshState();
    }

    public void PlayOpen()
    {
        EnsureStructure();
        AutoBind();

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        activeTween?.Kill();

        SetContentVisible(false);
        SetRevealScale(0f);

        Sequence sequence = DOTween.Sequence().SetUpdate(true);
        sequence.Append(CreateRevealScaleTween(Vector3.one, revealDuration, Ease.OutCubic));
        sequence.Join(FadeRootImage(rootImageColor.a, revealDuration));
        sequence.AppendCallback(() => SetContentInteractable(true));
        sequence.Append(contentGroup.DOFade(1f, contentFadeDuration).SetEase(Ease.OutQuad));
        AppendButtonPops(sequence);
        activeTween = sequence;
    }

    public void PlayClose(Action onComplete)
    {
        activeTween?.Kill();
        SetContentInteractable(false);

        Sequence sequence = DOTween.Sequence().SetUpdate(true);
        sequence.Append(contentGroup.DOFade(0f, contentFadeDuration).SetEase(Ease.InQuad));
        sequence.Append(CreateRevealScaleTween(Vector3.zero, closeDuration, Ease.InCubic));
        sequence.Join(FadeRootImage(0f, closeDuration));
        sequence.OnComplete(() =>
        {
            gameObject.SetActive(false);
            onComplete?.Invoke();
        });

        activeTween = sequence;
    }

    private void WireButtons()
    {
        grassButton?.onClick.RemoveListener(HandleGrassClicked);
        snowButton?.onClick.RemoveListener(HandleSnowClicked);
        breakButton?.onClick.RemoveListener(HandleBreakClicked);
        closeButton?.onClick.RemoveListener(HandleCloseClicked);

        grassButton?.onClick.AddListener(HandleGrassClicked);
        snowButton?.onClick.AddListener(HandleSnowClicked);
        breakButton?.onClick.AddListener(HandleBreakClicked);
        closeButton?.onClick.AddListener(HandleCloseClicked);

        RegisterButtonFeedback(grassButton, UISfxCue.DefaultAction);
        RegisterButtonFeedback(snowButton, UISfxCue.DefaultAction);
        RegisterButtonFeedback(breakButton, UISfxCue.DefaultAction);
        RegisterButtonFeedback(closeButton, UISfxCue.PanelToggle);
    }

    private void HandleGrassClicked()
    {
        if (!CanRequestTravel(GroundBiome.Grass))
            return;

        PlayButtonPress(grassButton, () => RequestTravel(GroundBiome.Grass));
    }

    private void HandleSnowClicked()
    {
        if (!CanRequestTravel(GroundBiome.Snow))
            return;

        PlayButtonPress(snowButton, () => RequestTravel(GroundBiome.Snow));
    }

    private void HandleBreakClicked()
    {
        if (!CanRequestTravel(GroundBiome.Break))
            return;

        PlayButtonPress(breakButton, () => RequestTravel(GroundBiome.Break));
    }

    private void RequestTravel(GroundBiome biome)
    {
        travelController?.RequestTravel(biome);
        RefreshState();
    }

    private void HandleCloseClicked()
    {
        PlayButtonPress(closeButton, () => closeRequested?.Invoke());
    }

    private void RefreshState()
    {
        GroundBiome current = travelController != null ? travelController.CurrentBiome : GroundBiome.Grass;
        GroundBiome pending = travelController != null ? travelController.PendingDestination : current;
        bool isMoving = TrainController.Instance != null && TrainController.Instance.CurrentState == TrainCycleState.Moving;
        bool canChoose = isMoving && travelController != null && !travelController.IsTravelTransitionActive;

        RefreshButton(grassButton, GroundBiome.Grass, current, pending, canChoose);
        RefreshButton(snowButton, GroundBiome.Snow, current, pending, canChoose);
        RefreshButton(breakButton, GroundBiome.Break, current, pending, canChoose);
        RefreshCurrentLocationMarker();
    }

    private bool CanRequestTravel(GroundBiome biome)
    {
        if (travelController == null)
            return false;

        if (TrainController.Instance == null || TrainController.Instance.CurrentState != TrainCycleState.Moving)
            return false;

        if (travelController.IsTravelTransitionActive)
            return false;

        if (biome == travelController.CurrentBiome || biome == travelController.PendingDestination)
            return false;

        return true;
    }

    private Button GetButtonForBiome(GroundBiome biome)
    {
        switch (biome)
        {
            case GroundBiome.Grass: return grassButton;
            case GroundBiome.Snow: return snowButton;
            case GroundBiome.Break: return breakButton;
            default: return null;
        }
    }

    private static Image FindNamedIcon(Transform root, string childName)
    {
        Transform child = FindChildRecursive(root, childName);
        return child != null ? child.GetComponent<Image>() : null;
    }

    private void RefreshButton(Button button, GroundBiome biome, GroundBiome current, GroundBiome pending, bool canChoose)
    {
        if (button == null)
            return;

        bool isCurrent = biome == current;
        bool isPending = biome == pending && pending != current;
        button.interactable = true;

        Graphic targetGraphic = button.targetGraphic;
        if (targetGraphic != null)
            targetGraphic.color = ResolveButtonColor(isCurrent, isPending, canChoose);
    }

    private Color ResolveButtonColor(bool isCurrent, bool isPending, bool canChoose)
    {
        Color color = isCurrent || isPending ? currentColor : (canChoose ? normalColor : disabledColor);
        color.a = 1f;
        return color;
    }

    private void EnsureStructure()
    {
        RectTransform rootRect = transform as RectTransform;
        if (rootRect != null)
        {
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            rootRect.localScale = Vector3.one;
        }

        rootImage = GetComponent<Image>();
        if (rootImage != null && rootImageColor == default)
            rootImageColor = rootImage.color;

        if (revealCircle == null)
            revealCircle = FindRevealCircle();

        if (revealCircle != null)
            revealCircle.SetAsFirstSibling();
        else
            Debug.LogWarning($"{nameof(UIMapPanelView)} requires a BackgroundCircle child on {name}.", this);

        EnsureContentRoot();

        if (locationButtonsRoot == null)
            locationButtonsRoot = contentRoot != null ? contentRoot : transform as RectTransform;
    }

    private RectTransform FindRevealCircle()
    {
        Transform circle = FindChildRecursive(transform, "BackgroundCircle")
            ?? FindChildRecursive(transform, "BackGroundCircle")
            ?? FindChildRecursive(transform, "RevealCircle");

        return circle as RectTransform;
    }

    private static Transform FindChildRecursive(Transform root, string childName)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name.Equals(childName, StringComparison.OrdinalIgnoreCase))
                return child;

            Transform nested = FindChildRecursive(child, childName);
            if (nested != null)
                return nested;
        }

        return null;
    }

    private void EnsureContentRoot()
    {
        if (contentRoot == null)
        {
            Transform existingContentRoot = transform.Find("ContentRoot");
            if (existingContentRoot != null)
                contentRoot = existingContentRoot as RectTransform;
        }

        if (contentRoot == null)
        {
            GameObject contentRootObject = new GameObject("ContentRoot", typeof(RectTransform), typeof(CanvasGroup));
            contentRootObject.transform.SetParent(transform, false);
            contentRoot = contentRootObject.GetComponent<RectTransform>();
            contentRoot.SetAsLastSibling();
            contentRoot.anchorMin = Vector2.zero;
            contentRoot.anchorMax = Vector2.one;
            contentRoot.offsetMin = Vector2.zero;
            contentRoot.offsetMax = Vector2.zero;
            contentRoot.pivot = new Vector2(0.5f, 0.5f);

            MoveExistingContentUnder(contentRoot);
        }

        if (contentGroup == null)
            contentGroup = contentRoot.GetComponent<CanvasGroup>();

        if (contentGroup == null)
            contentGroup = contentRoot.gameObject.AddComponent<CanvasGroup>();
    }

    private void MoveExistingContentUnder(RectTransform targetRoot)
    {
        int childCount = transform.childCount;
        Transform[] children = new Transform[childCount];
        for (int i = 0; i < childCount; i++)
            children[i] = transform.GetChild(i);

        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child == null || child.parent != transform)
                continue;

            if (child == targetRoot || child == revealCircle)
                continue;

            if (child.name.IndexOf("Close", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;

            child.SetParent(targetRoot, true);
        }
    }

    private void AutoBind()
    {
        if (currentLocationMarker == null)
            currentLocationMarker = FindChildRecursive(transform, "CurrentLocation") as RectTransform;
        if (currentLocationMarker != null)
            currentLocationMarker.SetAsLastSibling();

        Button[] buttons = GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            string label = GetButtonLabel(button);
            string buttonName = button.name;

            if (IsGrassButton(label, buttonName))
                grassButton = button;
            else if (IsSnowButton(label, buttonName))
                snowButton = button;
            else if (IsBreakButton(label, buttonName))
                breakButton = button;
            else if (IsCloseButton(buttonName))
                closeButton = button;
        }
    }

    private static bool IsGrassButton(string label, string buttonName)
    {
        return Contains(label, "\u8349")
               || Contains(buttonName, "Grass")
               || Contains(buttonName, "Location1")
               || Contains(buttonName, "Location01");
    }

    private static bool IsSnowButton(string label, string buttonName)
    {
        return Contains(label, "\u96ea")
               || Contains(buttonName, "Snow")
               || Contains(buttonName, "Location2")
               || Contains(buttonName, "Location02");
    }

    private static bool IsBreakButton(string label, string buttonName)
    {
        return Contains(label, "\u88c2")
               || Contains(label, "Break")
               || Contains(label, "Rift")
               || Contains(buttonName, "Break")
               || Contains(buttonName, "Rift")
               || Contains(buttonName, "Location3")
               || Contains(buttonName, "Location03");
    }

    private static bool IsCloseButton(string buttonName)
    {
        return Contains(buttonName, "Close")
               || Contains(buttonName, "Exit")
               || Contains(buttonName, "Back");
    }

    private static bool Contains(string value, string fragment)
    {
        return !string.IsNullOrEmpty(value)
               && value.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private string GetButtonLabel(Button button)
    {
        if (button == null)
            return string.Empty;

        TMP_Text tmpText = button.GetComponentInChildren<TMP_Text>(true);
        if (tmpText != null)
            return tmpText.text;

        Text text = button.GetComponentInChildren<Text>(true);
        return text != null ? text.text : button.name;
    }

    private void RefreshCurrentLocationMarker()
    {
        if (currentLocationMarker == null || travelController == null)
            return;

        if (travelController.IsTraveling)
        {
            if (!TryGetBiomeLocalPosition(travelController.TravelDeparture, out Vector2 departurePosition)
                || !TryGetBiomeLocalPosition(travelController.TravelDestination, out Vector2 destinationPosition))
                return;

            float progress = Mathf.SmoothStep(0f, 1f, travelController.TravelProgress01);
            currentLocationMarker.anchoredPosition = Vector2.Lerp(departurePosition, destinationPosition, progress);
            return;
        }

        if (TryGetBiomeLocalPosition(travelController.CurrentBiome, out Vector2 currentPosition))
            currentLocationMarker.anchoredPosition = currentPosition;
    }

    private bool TryGetBiomeLocalPosition(GroundBiome biome, out Vector2 localPosition)
    {
        localPosition = Vector2.zero;

        Button button = GetButtonForBiome(biome);
        RectTransform buttonRect = button != null ? button.transform as RectTransform : null;
        RectTransform markerParent = currentLocationMarker != null ? currentLocationMarker.parent as RectTransform : null;
        if (buttonRect == null || markerParent == null)
            return false;

        Vector3 worldCenter = buttonRect.TransformPoint(buttonRect.rect.center);
        localPosition = markerParent.InverseTransformPoint(worldCenter);
        return true;
    }

    private void CaptureInitialState()
    {
        if (rootImage != null)
            rootImageColor = rootImage.color;

        SetContentVisible(false);
        SetRevealScale(0f);
    }

    private void SetContentVisible(bool visible)
    {
        if (contentGroup == null)
            return;

        contentGroup.alpha = visible ? 1f : 0f;
        SetContentInteractable(visible);
    }

    private void SetContentInteractable(bool interactable)
    {
        if (contentGroup == null)
            return;

        contentGroup.interactable = interactable;
        contentGroup.blocksRaycasts = interactable;
    }

    private void SetRevealScale(float scale)
    {
        if (revealCircle != null)
            revealCircle.localScale = Vector3.one * scale;

        if (rootImage != null)
        {
            Color color = rootImage.color;
            color.a = scale > 0f ? rootImageColor.a : 0f;
            rootImage.color = color;
        }
    }

    private Tween FadeRootImage(float alpha, float duration)
    {
        if (rootImage == null)
            return DOVirtual.DelayedCall(duration, () => { }).SetUpdate(true);

        return rootImage.DOFade(alpha, duration).SetEase(Ease.OutQuad);
    }

    private Tween CreateRevealScaleTween(Vector3 targetScale, float duration, Ease ease)
    {
        if (revealCircle == null)
            return DOVirtual.DelayedCall(duration, () => { }).SetUpdate(true);

        return revealCircle.DOScale(targetScale, duration).SetEase(ease);
    }

    private void AppendButtonPops(Sequence sequence)
    {
        Button[] buttons = { grassButton, snowButton, breakButton, closeButton };
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null)
                continue;

            Transform buttonTransform = buttons[i].transform;
            int buttonId = buttons[i].GetInstanceID();
            Vector3 targetScale = buttonBaseScales.TryGetValue(buttonId, out Vector3 storedScale) ? storedScale : buttonTransform.localScale;
            Vector3 startScale = targetScale * 0.82f;
            buttonBaseScales[buttonId] = targetScale;
            buttonTransform.localScale = startScale;
            sequence.Insert(revealDuration + buttonStagger * i, buttonTransform.DOScale(targetScale, 0.24f).SetEase(Ease.OutBack));
        }
    }

    private void RegisterButtonFeedback(Button button, UISfxCue cue)
    {
        if (button == null)
            return;

        uiAudioRouter?.RegisterButton(button, cue);

        int buttonId = button.GetInstanceID();
        RectTransform buttonRect = button.transform as RectTransform;
        if (buttonRect != null && !buttonBaseScales.ContainsKey(buttonId))
            buttonBaseScales[buttonId] = buttonRect.localScale;
    }

    private void PlayButtonPress(Button button, Action onComplete = null)
    {
        if (button == null)
        {
            onComplete?.Invoke();
            return;
        }

        RectTransform buttonRect = button.transform as RectTransform;
        if (buttonRect == null)
        {
            onComplete?.Invoke();
            return;
        }

        int buttonId = button.GetInstanceID();
        if (!buttonBaseScales.TryGetValue(buttonId, out Vector3 baseScale))
            baseScale = buttonRect.localScale;

        buttonBaseScales[buttonId] = baseScale;

        if (buttonPressTweens.TryGetValue(buttonId, out Tween existingTween))
            existingTween?.Kill();

        buttonRect.localScale = baseScale;

        Sequence sequence = DOTween.Sequence().SetUpdate(true);
        sequence.Append(buttonRect.DOScale(baseScale * 0.92f, 0.07f).SetEase(Ease.OutQuad));
        sequence.Append(buttonRect.DOScale(baseScale, 0.16f).SetEase(Ease.OutBack));
        sequence.OnComplete(() => onComplete?.Invoke());
        buttonPressTweens[buttonId] = sequence;
    }
}
