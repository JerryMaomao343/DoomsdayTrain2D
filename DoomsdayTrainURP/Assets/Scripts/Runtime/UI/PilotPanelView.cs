using UnityEngine;
using UnityEngine.UI;

public class PilotPanelView : MonoBehaviour
{
    [SerializeField] private Button brakeButton;
    [SerializeField] private Button mapButton;
    [SerializeField] private Button continueButton;

    public Button BrakeButton => brakeButton;
    public Button MapButton => mapButton;
    public Button ContinueButton => continueButton;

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

    void AutoBind()
    {
        brakeButton = FindButton(brakeButton, "BreakBtn");
        mapButton = FindButton(mapButton, "MapBtn");
        continueButton = FindButton(continueButton, "ContinueBtn");
    }

    Button FindButton(Button existingButton, string childName)
    {
        if (existingButton != null)
            return existingButton;

        Transform child = transform.Find(childName);
        if (child == null)
            return null;

        Button button = child.GetComponent<Button>();
        if (button == null)
            button = child.gameObject.AddComponent<Button>();

        return button;
    }
}
