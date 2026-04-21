using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UICharacterInfoView : MonoBehaviour
{
    public enum Tab { Info, Job, Skill }

    [Serializable]
    class NeedSlotBinding
    {
        [SerializeField] private RectTransform root;
        [SerializeField] private TMP_Text labelText;
        [SerializeField] private Graphic checkMark;

        public void AutoBind(Transform owner, string slotPath)
        {
            if (owner == null)
                return;

            Transform slotTransform = owner.Find(slotPath);
            if (slotTransform == null)
                return;

            root = slotTransform as RectTransform;

            if (labelText == null)
                labelText = slotTransform.Find("NeedNameText")?.GetComponent<TMP_Text>();

            if (checkMark == null)
            {
                Transform checkTransform = slotTransform.Find("CheckMark");
                if (checkTransform == null)
                    checkTransform = slotTransform.Find("CheckMark (1)");

                if (checkTransform != null)
                    checkMark = checkTransform.GetComponent<Graphic>();
            }
        }

        public void Show(string label, bool completed)
        {
            if (root != null)
                root.gameObject.SetActive(true);

            if (labelText != null)
                labelText.text = string.IsNullOrWhiteSpace(label) ? "未设置" : label;

            if (checkMark != null)
                checkMark.gameObject.SetActive(completed);
        }

        public void Hide()
        {
            if (root != null)
                root.gameObject.SetActive(false);
        }
    }

    [Header("Header")]
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text careerText;
    [SerializeField] private RectTransform playerPoint;

    [Header("Level")]
    [SerializeField] private TMP_Text levelNumberText;
    [SerializeField] private Image levelFillImage;

    [Header("Needs")]
    [SerializeField] private NeedSlotBinding[] needSlots = new NeedSlotBinding[2];

    [Header("Attributes")]
    [SerializeField] private TMP_Text attackText;
    [SerializeField] private TMP_Text engineeringText;
    [SerializeField] private TMP_Text wisdomText;
    [SerializeField] private Image energyFillImage;
    [SerializeField] private Image hungerFillImage;
    [SerializeField] private Image moodIconImage;

    [Header("Tabs")]
    [SerializeField] private RectTransform infoPanel;
    [SerializeField] private RectTransform jobPanel;
    [SerializeField] private RectTransform skillPanel;
    [SerializeField] private Button infoTabButton;
    [SerializeField] private Button jobTabButton;
    [SerializeField] private Button skillTabButton;
    [SerializeField] private Image infoTabMask;
    [SerializeField] private Image jobTabMask;
    [SerializeField] private Image skillTabMask;
    [SerializeField] private Color tabActiveColor = new(0.55f, 0.55f, 0.55f, 1f);
    [SerializeField] private Color tabInactiveColor = Color.white;
    [SerializeField] private UIJobListView jobListView;
    [SerializeField] private UIJobListView skillListView;

    public event Action<CharacterJobOption, UIJobItemView> OnJobExecuted;
    public event Action<Tab> OnTabChanged;

    private Tab currentTab = Tab.Info;
    private Sprite defaultMoodIcon;

    void Awake()
    {
        AutoBind();
        WireTabButtons();
        ShowTab(Tab.Info);
    }

    void Reset()
    {
        AutoBind();
    }

    void OnValidate()
    {
        AutoBind();
    }

    public void Bind(CharacterProfileData profile)
    {
        if (profile == null)
        {
            ApplyFallback();
            return;
        }

        SetText(nameText, profile.DisplayName);
        SetText(careerText, profile.Career);
        SetText(levelNumberText, $"Lv.{profile.Level}");
        SetFill(levelFillImage, profile.ExperienceRatio);

        SetText(attackText, profile.Attack.ToString());
        SetText(engineeringText, profile.Engineering.ToString());
        SetText(wisdomText, profile.Wisdom.ToString());
        SetFill(energyFillImage, profile.EnergyRatio);
        SetFill(hungerFillImage, profile.HungerRatio);

        if (moodIconImage != null)
        {
            moodIconImage.sprite = profile.MoodIcon != null ? profile.MoodIcon : defaultMoodIcon;
            moodIconImage.enabled = moodIconImage.sprite != null;
        }

        for (int i = 0; i < needSlots.Length; i++)
        {
            if (needSlots[i] == null)
                continue;

            if (profile.Needs != null && i < profile.Needs.Count && profile.Needs[i] != null)
            {
                CharacterProfileData.CharacterNeedData need = profile.Needs[i];
                needSlots[i].Show(need.label, need.completed);
            }
            else
            {
                needSlots[i].Hide();
            }
        }
    }

    void ApplyFallback()
    {
        SetText(nameText, "未命名");
        SetText(careerText, "未配置");
        SetText(levelNumberText, "Lv.0");
        SetText(attackText, "0");
        SetText(engineeringText, "0");
        SetText(wisdomText, "0");
        SetFill(levelFillImage, 0f);
        SetFill(energyFillImage, 0f);
        SetFill(hungerFillImage, 0f);

        if (moodIconImage != null)
        {
            moodIconImage.sprite = defaultMoodIcon;
            moodIconImage.enabled = moodIconImage.sprite != null;
        }

        for (int i = 0; i < needSlots.Length; i++)
        {
            if (needSlots[i] == null)
                continue;

            if (i == 0)
                needSlots[i].Show("暂无需求", false);
            else
                needSlots[i].Hide();
        }
    }

    void AutoBind()
    {
        nameText = nameText != null ? nameText : FindTMP("NameText");
        careerText = careerText != null ? careerText : FindTMP("CareerText");
        playerPoint = playerPoint != null ? playerPoint : FindRect("PlayerPoint");
        levelNumberText = levelNumberText != null ? levelNumberText : FindTMP("UILevelPanel/LevelNumberText");
        levelFillImage = levelFillImage != null ? levelFillImage : FindImage("UILevelPanel/LevelBar/LevelInner");
        attackText = attackText != null ? attackText : FindTMP("UIAttributePanel/UIAttributeSlot_Attack/Text (TMP)");
        engineeringText = engineeringText != null ? engineeringText : FindTMP("UIAttributePanel/UIAttributeSlot_Deffense/Text (TMP)");
        wisdomText = wisdomText != null ? wisdomText : FindTMP("UIAttributePanel/UIAttributeSlot_Wisdom/Text (TMP)");
        energyFillImage = energyFillImage != null ? energyFillImage : FindImage("UIAttributePanel/EnergyBar/LevelInner");
        hungerFillImage = hungerFillImage != null ? hungerFillImage : FindImage("UIAttributePanel/FoodBar/LevelInner");
        moodIconImage = moodIconImage != null ? moodIconImage : FindImage("UIAttributePanel/MoodIcon");

        if (infoPanel == null) infoPanel = FindRect("InfoPanel");
        if (jobPanel == null) jobPanel = FindRect("JobPanel");
        if (skillPanel == null) skillPanel = FindRect("SkillPanel");

        if (infoTabMask == null) infoTabMask = FindImage("UIButtonSlot/InfoBtnMask");
        if (jobTabMask == null) jobTabMask = FindImage("UIButtonSlot/WorkBtnMask");
        if (skillTabMask == null) skillTabMask = FindImage("UIButtonSlot/SkillBtnMask");

        if (infoTabButton == null) infoTabButton = FindButton("UIButtonSlot/InfoBtnMask/Btn") ?? FindButton("UIButtonSlot/InfoBtnMask");
        if (jobTabButton == null) jobTabButton = FindButton("UIButtonSlot/WorkBtnMask/Btn") ?? FindButton("UIButtonSlot/WorkBtnMask");
        if (skillTabButton == null) skillTabButton = FindButton("UIButtonSlot/SkillBtnMask/Btn") ?? FindButton("UIButtonSlot/SkillBtnMask");

        if (jobPanel != null)
        {
            UIJobListView resolvedJobList = jobPanel.GetComponentInChildren<UIJobListView>(true);
            if (resolvedJobList != null)
                jobListView = resolvedJobList;
        }

        if (skillPanel != null)
        {
            UIJobListView resolvedSkillList = skillPanel.GetComponentInChildren<UIJobListView>(true);
            if (resolvedSkillList != null)
                skillListView = resolvedSkillList;
        }

        if (needSlots == null || needSlots.Length != 2)
            needSlots = new NeedSlotBinding[2];

        needSlots[0] ??= new NeedSlotBinding();
        needSlots[1] ??= new NeedSlotBinding();
        needSlots[0].AutoBind(transform, "UINeedPanel/UINeedItem");
        needSlots[1].AutoBind(transform, "UINeedPanel/UINeedItem (1)");

        if (moodIconImage != null && defaultMoodIcon == null)
            defaultMoodIcon = moodIconImage.sprite;
    }

    public bool TryGetPlayerViewportPosition(Canvas canvas, out Vector2 viewportPosition)
    {
        viewportPosition = new Vector2(0.2f, 0.5f);
        if (playerPoint == null)
            return false;

        Camera uiCamera = null;
        if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            uiCamera = canvas.worldCamera;

        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(uiCamera, playerPoint.position);
        if (Screen.width <= 0 || Screen.height <= 0)
            return false;

        viewportPosition = new Vector2(
            Mathf.Clamp01(screenPoint.x / Screen.width),
            Mathf.Clamp01(screenPoint.y / Screen.height));
        return true;
    }

    TMP_Text FindTMP(string path)
    {
        Transform target = transform.Find(path);
        return target != null ? target.GetComponent<TMP_Text>() : null;
    }

    Image FindImage(string path)
    {
        Transform target = transform.Find(path);
        return target != null ? target.GetComponent<Image>() : null;
    }

    RectTransform FindRect(string path)
    {
        Transform target = transform.Find(path);
        return target as RectTransform;
    }

    Button FindButton(string path)
    {
        Transform target = transform.Find(path);
        return target != null ? target.GetComponent<Button>() : null;
    }

    void WireTabButtons()
    {
        if (infoTabButton != null)
        {
            infoTabButton.onClick.RemoveListener(HandleInfoTabClicked);
            infoTabButton.onClick.AddListener(HandleInfoTabClicked);
        }

        if (jobTabButton != null)
        {
            jobTabButton.onClick.RemoveListener(HandleJobTabClicked);
            jobTabButton.onClick.AddListener(HandleJobTabClicked);
        }

        if (skillTabButton != null)
        {
            skillTabButton.onClick.RemoveListener(HandleSkillTabClicked);
            skillTabButton.onClick.AddListener(HandleSkillTabClicked);
        }
    }

    void HandleInfoTabClicked() => ShowTab(Tab.Info);
    void HandleJobTabClicked() => ShowTab(Tab.Job);
    void HandleSkillTabClicked() => ShowTab(Tab.Skill);

    public void ShowTab(Tab tab)
    {
        currentTab = tab;
        if (infoPanel != null) infoPanel.gameObject.SetActive(tab == Tab.Info);
        if (jobPanel != null) jobPanel.gameObject.SetActive(tab == Tab.Job);
        if (skillPanel != null) skillPanel.gameObject.SetActive(tab == Tab.Skill);

        ApplyMaskColor(infoTabMask, tab == Tab.Info);
        ApplyMaskColor(jobTabMask, tab == Tab.Job);
        ApplyMaskColor(skillTabMask, tab == Tab.Skill);
        OnTabChanged?.Invoke(tab);
    }

    public Tab CurrentTab => currentTab;

    void ApplyMaskColor(Image mask, bool active)
    {
        if (mask == null)
            return;

        mask.color = active ? tabActiveColor : tabInactiveColor;
    }

    public void SetJobs(IReadOnlyList<CharacterJobOption> jobs, Func<CharacterJobOption, bool> isAvailable = null)
    {
        if (jobListView == null)
            return;

        jobListView.PopulateRuntimeJobs(jobs, HandleJobExecuted, isAvailable);
    }

    public void SetSkills(IReadOnlyList<SkillDefinition> skills)
    {
        if (skillListView == null)
            return;

        skillListView.PopulateSkills(skills);
    }

    void HandleJobExecuted(CharacterJobOption job, UIJobItemView item)
    {
        OnJobExecuted?.Invoke(job, item);
    }

    static void SetText(TMP_Text textComponent, string value)
    {
        if (textComponent != null)
            textComponent.text = value;
    }

    static void SetFill(Image image, float amount)
    {
        if (image != null)
            image.fillAmount = Mathf.Clamp01(amount);
    }
}
