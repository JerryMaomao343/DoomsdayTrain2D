using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UITravelPanelView : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private Image inner;
    [SerializeField] private Image departureIcon;
    [SerializeField] private Image destinationIcon;
    [SerializeField] private TMP_Text timeLeftText;

    private GroundBiomeTravelController travelController;
    private UIMapPanelView mapPanelView;

    void Reset()
    {
        AutoBind();
    }

    void OnValidate()
    {
        AutoBind();
    }

    void Awake()
    {
        AutoBind();
        gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (travelController != null)
            travelController.OnTravelStateChanged -= HandleTravelStateChanged;
    }

    void Update()
    {
        Refresh();
    }

    public void Initialize(GroundBiomeTravelController controller, UIMapPanelView mapView)
    {
        if (travelController != null)
            travelController.OnTravelStateChanged -= HandleTravelStateChanged;

        travelController = controller;
        mapPanelView = mapView;

        if (travelController != null)
            travelController.OnTravelStateChanged += HandleTravelStateChanged;

        HandleTravelStateChanged();
    }

    private void HandleTravelStateChanged()
    {
        bool isTraveling = travelController != null && travelController.IsTraveling;
        gameObject.SetActive(isTraveling);

        if (!isTraveling)
            return;

        ApplyIcon(departureIcon, travelController.TravelDeparture);
        ApplyIcon(destinationIcon, travelController.TravelDestination);
        Refresh();
    }

    private void Refresh()
    {
        if (travelController == null || !travelController.IsTraveling)
        {
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
            return;
        }

        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (inner != null)
            inner.fillAmount = travelController.TravelProgress01;

        if (timeLeftText != null)
            timeLeftText.text = FormatDistanceLeft(travelController.TravelDistanceRemaining);
    }

    private void ApplyIcon(Image target, GroundBiome biome)
    {
        if (target == null || mapPanelView == null)
            return;

        if (!mapPanelView.TryGetBiomeIcon(biome, out Sprite sprite) || sprite == null)
            return;

        target.sprite = sprite;
        target.enabled = true;
    }

    private static string FormatDistanceLeft(float distance)
    {
        if (float.IsInfinity(distance) || float.IsNaN(distance))
            return "--km";

        int kilometers = Mathf.CeilToInt(Mathf.Max(0f, distance) / 10f);
        return $"{kilometers}km";
    }

    private static string FormatTimeLeft(float seconds)
    {
        if (float.IsInfinity(seconds) || float.IsNaN(seconds))
            return "暂停";

        return $"{Mathf.CeilToInt(Mathf.Max(0f, seconds))}s";
    }

    private void AutoBind()
    {
        if (inner == null)
            inner = FindImage("Inner");

        if (departureIcon == null)
            departureIcon = FindImage("DepartureIcon");

        if (destinationIcon == null)
            destinationIcon = FindImage("DestinationIcon");

        if (timeLeftText == null)
        {
            Transform textTransform = FindChildRecursive(transform, "TimeLeftText");
            if (textTransform != null)
                timeLeftText = textTransform.GetComponent<TMP_Text>();
        }
    }

    private Image FindImage(string childName)
    {
        Transform child = FindChildRecursive(transform, childName);
        return child != null ? child.GetComponent<Image>() : null;
    }

    private static Transform FindChildRecursive(Transform root, string childName)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name.Equals(childName, System.StringComparison.OrdinalIgnoreCase))
                return child;

            Transform nested = FindChildRecursive(child, childName);
            if (nested != null)
                return nested;
        }

        return null;
    }
}
