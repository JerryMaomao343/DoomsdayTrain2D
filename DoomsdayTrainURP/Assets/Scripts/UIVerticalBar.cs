using TMPro;
using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public class UIVerticalBar : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Image inner;
    [SerializeField] private TMP_Text valueText;
    [SerializeField] private Image iconImage;

    [Header("Range")]
    [SerializeField] private float minValue = 0f;
    [SerializeField] private float maxValue = 100f;
    [SerializeField] private float currentValue = 100f;

    [Header("Display")]
    [SerializeField] private string valueFormat = "0";
    [SerializeField] private bool showValueText = true;

    [Header("Color")]
    [SerializeField] private bool useGradient = false;
    [SerializeField] private Gradient colorGradient;

    public Image Inner => inner;

    void Reset()
    {
        AutoBind();
    }

    void Awake()
    {
        AutoBind();
    }

    void OnValidate()
    {
        AutoBind();
        ApplyValue();
    }

    void AutoBind()
    {
        if (inner == null)
        {
            Transform t = transform.Find("Base/Inner");
            if (t != null) inner = t.GetComponent<Image>();
        }
        if (valueText == null)
        {
            Transform t = transform.Find("ValueText");
            if (t == null) t = transform.Find("Base/ValueText");
            if (t != null) valueText = t.GetComponent<TMP_Text>();
        }
        if (iconImage == null)
        {
            Transform t = transform.Find("Icon");
            if (t != null) iconImage = t.GetComponent<Image>();
        }
    }

    public void SetRange(float min, float max)
    {
        minValue = min;
        maxValue = max;
        ApplyValue();
    }

    public void SetValue(float value)
    {
        currentValue = value;
        ApplyValue();
    }

    public void SetGradient(Gradient gradient)
    {
        colorGradient = gradient;
        useGradient = gradient != null;
        ApplyValue();
    }

    public void SetIcon(Sprite sprite)
    {
        if (iconImage == null) return;
        iconImage.sprite = sprite;
        iconImage.enabled = sprite != null;
    }

    public void SetValueFormat(string format)
    {
        valueFormat = format;
        ApplyValue();
    }

    public void SetShowValueText(bool show)
    {
        showValueText = show;
        if (valueText != null)
            valueText.gameObject.SetActive(show);
    }

    void ApplyValue()
    {
        float t = 0f;
        if (Mathf.Abs(maxValue - minValue) > 0.0001f)
            t = Mathf.Clamp01((currentValue - minValue) / (maxValue - minValue));

        if (inner != null)
        {
            inner.fillAmount = t;
            if (useGradient && colorGradient != null)
                inner.color = colorGradient.Evaluate(t);
        }

        if (valueText != null)
        {
            if (showValueText)
            {
                valueText.text = currentValue.ToString(valueFormat);
                if (!valueText.gameObject.activeSelf)
                    valueText.gameObject.SetActive(true);
            }
            else if (valueText.gameObject.activeSelf)
            {
                valueText.gameObject.SetActive(false);
            }
        }
    }
}
