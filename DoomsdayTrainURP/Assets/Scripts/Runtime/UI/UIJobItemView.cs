using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UIJobItemView : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private Button button;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private Image iconImage;
    [SerializeField] private Image outputIconImage;
    [SerializeField] private TMP_Text outputLabelText;
    [SerializeField] private GameObject disabledOverlay;
    [SerializeField] private RectTransform visualRoot;

    [Header("Style")]
    [SerializeField] private Color occupiedTextColor = new Color(0.55f, 0.55f, 0.55f, 1f);
    [SerializeField] private Color defaultTextColor = new Color(0.08f, 0.08f, 0.08f, 1f);
    [SerializeField] private float occupiedAlpha = 0.45f;
    [SerializeField] private float clickScale = 0.94f;
    [SerializeField] private float clickDuration = 0.08f;

    private Action onClickAction;
    private bool isOccupied;
    private bool isInteractive;
    private bool clickInProgress;
    private CanvasGroup canvasGroup;
    private Tween clickTween;

    public bool IsOccupied => isOccupied;
    public bool IsInteractive => isInteractive;

    void Reset() { AutoBind(); }
    void OnValidate() { AutoBind(); }
    void Awake() { AutoBind(); }

    public void BindRuntimeJob(CharacterJobOption option, Action onExecute)
    {
        ApplyCommon(option != null ? option.DisplayName : "Equipment",
            option != null ? option.Icon : null,
            option != null ? option.OutputIcon : null,
            option != null ? option.OutputLabel : null);

        isOccupied = false;
        isInteractive = true;
        clickInProgress = false;
        onClickAction = onExecute;

        if (button != null)
        {
            button.interactable = true;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(HandleClick);
        }

        SetAlpha(1f);
        SetOverlayActive(false);
        SetTextColor(defaultTextColor);
    }

    public void BindSkill(SkillDefinition def)
    {
        ApplyCommon(def != null ? def.DisplayName : "Skill",
            def != null ? def.Icon : null,
            def != null ? def.OutputIcon : null,
            def != null ? def.OutputLabel : null);

        isOccupied = false;
        isInteractive = false;
        clickInProgress = false;
        onClickAction = null;

        if (button != null)
        {
            button.interactable = false;
            button.onClick.RemoveAllListeners();
        }

        SetAlpha(1f);
        SetOverlayActive(false);
        SetTextColor(defaultTextColor);
    }

    public void SetExecuted()
    {
        SetOccupied();
    }

    public void SetOccupied()
    {
        isOccupied = true;
        isInteractive = false;
        clickInProgress = false;
        onClickAction = null;

        if (button != null)
        {
            button.interactable = false;
            button.onClick.RemoveAllListeners();
        }

        SetOverlayActive(true);
        SetTextColor(occupiedTextColor);
        SetAlpha(occupiedAlpha);
    }

    void AutoBind()
    {
        if (button == null) button = GetComponent<Button>();
        if (visualRoot == null) visualRoot = transform as RectTransform;
        if (nameText == null) nameText = FindComponent<TMP_Text>("JobNameText");
        if (iconImage == null) iconImage = FindComponent<Image>("IconImage");
        if (iconImage == null) iconImage = FindComponent<Image>("Icon");
        if (outputIconImage == null) outputIconImage = FindComponent<Image>("OutputIconImage");
        if (outputLabelText == null) outputLabelText = FindComponent<TMP_Text>("OutputLabelText");
        if (outputLabelText == null) outputLabelText = FindComponent<TMP_Text>("NumberText");

        if (disabledOverlay == null)
        {
            Transform overlayTransform = transform.Find("DisabledOverlay");
            if (overlayTransform != null)
                disabledOverlay = overlayTransform.gameObject;
        }

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();
    }

    T FindComponent<T>(string childName) where T : Component
    {
        Transform target = transform.Find(childName);
        return target != null ? target.GetComponent<T>() : null;
    }

    void ApplyCommon(string label, Sprite icon, Sprite outputIcon, string outputLabel)
    {
        if (nameText != null)
            nameText.text = label;

        if (iconImage != null)
        {
            iconImage.sprite = icon;
            iconImage.enabled = icon != null;
        }

        if (outputIconImage != null)
        {
            outputIconImage.sprite = outputIcon;
            outputIconImage.enabled = outputIcon != null;
        }

        if (outputLabelText != null)
        {
            outputLabelText.text = outputLabel ?? string.Empty;
            outputLabelText.gameObject.SetActive(!string.IsNullOrEmpty(outputLabel));
        }
    }

    void HandleClick()
    {
        if (isOccupied || !isInteractive || clickInProgress)
            return;

        UIAudioRouter.Active?.PlayDefault();

        clickInProgress = true;
        clickTween?.Kill();

        Transform target = visualRoot != null ? visualRoot : transform;
        target.localScale = Vector3.one;

        clickTween = DOTween.Sequence()
            .Append(target.DOScale(Vector3.one * clickScale, clickDuration).SetEase(Ease.OutQuad))
            .Append(target.DOScale(Vector3.one, clickDuration).SetEase(Ease.OutBack))
            .OnComplete(() =>
            {
                clickInProgress = false;
                onClickAction?.Invoke();
            });
    }

    void SetOverlayActive(bool active)
    {
        if (disabledOverlay != null)
            disabledOverlay.SetActive(active);
    }

    void SetTextColor(Color color)
    {
        if (nameText != null)
            nameText.color = color;

        if (outputLabelText != null)
            outputLabelText.color = color;
    }

    void SetAlpha(float alpha)
    {
        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        canvasGroup.alpha = alpha;
    }

    void OnDestroy()
    {
        clickTween?.Kill();
    }
}
