using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UICharacterInfoView : MonoBehaviour
{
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

    private Sprite defaultMoodIcon;

    void Awake()
    {
        AutoBind();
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
