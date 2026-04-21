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
    [SerializeField] private Color executedTextColor = new Color(0.55f, 0.55f, 0.55f, 1f);
    [SerializeField] private Color defaultTextColor = Color.white;
    [SerializeField] private float occupiedAlpha = 0.45f;
    [SerializeField] private float clickScale = 0.94f;
    [SerializeField] private float clickDuration = 0.08f;

    private Action onClickAction;
    private bool isExecuted;
    private bool isInteractive;
    private bool clickInProgress;
    private CanvasGroup canvasGroup;
    private Tween clickTween;

    void Reset() { AutoBind(); }
    void OnValidate() { AutoBind(); }
    void Awake() { AutoBind(); }

    void AutoBind()
    {
        if (button == null) button = GetComponent<Button>();
        if (visualRoot == null) visualRoot = transform as RectTransform;
        if (nameText == null) nameText = FindComponent<TMP_Text>("JobNameText") ?? GetComponentInChildren<TMP_Text>(true);
        if (iconImage == null) iconImage = FindComponent<Image>("IconImage");
        if (outputIconImage == null) outputIconImage = FindComponent<Image>("OutputIconImage");
        if (outputLabelText == null) outputLabelText = FindComponent<TMP_Text>("OutputLabelText");
        if (disabledOverlay == null)
        {
            Transform overlayT = transform.Find("DisabledOverlay");
            if (overlayT != null) disabledOverlay = overlayT.gameObject;
        }
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
    }

    T FindComponent<T>(string childName) where T : Component
    {
        Transform target = transform.Find(childName);
        return target != null ? target.GetComponent<T>() : null;
    }

    public void BindJob(JobDefinition def, Action onExecute)
    {
        ApplyCommon(def != null ? def.DisplayName : "未命名工作",
                    def != null ? def.Icon : null,
                    def != null ? def.OutputIcon : null,
                    def != null ? def.OutputLabel : null);

        isExecuted = false;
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

    public void BindRuntimeJob(CharacterJobOption option, Action onExecute)
    {
        ApplyCommon(option != null ? option.DisplayName : "未命名工作",
                    option != null ? option.Icon : null,
                    option != null ? option.OutputIcon : null,
                    option != null ? option.OutputLabel : null);

        isExecuted = false;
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
        ApplyCommon(def != null ? def.DisplayName : "未命名技能",
                    def != null ? def.Icon : null,
                    def != null ? def.OutputIcon : null,
                    def != null ? def.OutputLabel : null);

        isExecuted = false;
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
        isExecuted = true;
        clickInProgress = false;
        if (button != null)
        {
            button.interactable = false;
            button.onClick.RemoveAllListeners();
        }
        SetOverlayActive(true);
        SetTextColor(executedTextColor);
        SetAlpha(occupiedAlpha);
    }

    public void SetOccupied()
    {
        isExecuted = true;
        isInteractive = false;
        clickInProgress = false;
        onClickAction = null;

        if (button != null)
        {
            button.interactable = false;
            button.onClick.RemoveAllListeners();
        }

        SetOverlayActive(true);
        SetTextColor(executedTextColor);
        SetAlpha(occupiedAlpha);
    }

    public bool IsExecuted => isExecuted;
    public bool IsInteractive => isInteractive;

    void ApplyCommon(string label, Sprite icon, Sprite outputIcon, string outputLabel)
    {
        if (nameText != null) nameText.text = label;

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
        if (isExecuted || !isInteractive || clickInProgress) return;

        clickInProgress = true;
        clickTween?.Kill();
        Transform target = visualRoot != null ? visualRoot : transform;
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
        if (disabledOverlay != null) disabledOverlay.SetActive(active);
    }

    void SetTextColor(Color color)
    {
        if (nameText != null) nameText.color = color;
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
