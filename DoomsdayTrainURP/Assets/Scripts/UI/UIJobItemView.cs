using System;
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

    [Header("Style")]
    [SerializeField] private Color executedTextColor = new Color(0.55f, 0.55f, 0.55f, 1f);
    [SerializeField] private Color defaultTextColor = Color.white;

    private Action onClickAction;
    private bool isExecuted;
    private bool isInteractive;

    void Reset() { AutoBind(); }
    void OnValidate() { AutoBind(); }
    void Awake() { AutoBind(); }

    void AutoBind()
    {
        if (button == null) button = GetComponent<Button>();
        if (nameText == null) nameText = FindComponent<TMP_Text>("JobNameText") ?? GetComponentInChildren<TMP_Text>(true);
        if (iconImage == null) iconImage = FindComponent<Image>("IconImage");
        if (outputIconImage == null) outputIconImage = FindComponent<Image>("OutputIconImage");
        if (outputLabelText == null) outputLabelText = FindComponent<TMP_Text>("OutputLabelText");
        if (disabledOverlay == null)
        {
            Transform overlayT = transform.Find("DisabledOverlay");
            if (overlayT != null) disabledOverlay = overlayT.gameObject;
        }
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
        onClickAction = onExecute;

        if (button != null)
        {
            button.interactable = true;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(HandleClick);
        }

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
        onClickAction = null;

        if (button != null)
        {
            button.interactable = false;
            button.onClick.RemoveAllListeners();
        }

        SetOverlayActive(false);
        SetTextColor(defaultTextColor);
    }

    public void SetExecuted()
    {
        isExecuted = true;
        if (button != null)
        {
            button.interactable = false;
            button.onClick.RemoveAllListeners();
        }
        SetOverlayActive(true);
        SetTextColor(executedTextColor);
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
        if (isExecuted || !isInteractive) return;
        onClickAction?.Invoke();
    }

    void SetOverlayActive(bool active)
    {
        if (disabledOverlay != null) disabledOverlay.SetActive(active);
    }

    void SetTextColor(Color color)
    {
        if (nameText != null) nameText.color = color;
    }
}
