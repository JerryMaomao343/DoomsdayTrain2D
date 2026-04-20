using UnityEngine;
using UnityEngine.UI;

public class TrainPanelView : MonoBehaviour
{
    [SerializeField] private Button viewButton;
    [SerializeField] private Button editButton;
    [SerializeField] private Button overviewButton;
    [SerializeField] private Button crewButton;
    [SerializeField] private Button dataButton;

    public Button ViewButton => viewButton;
    public Button EditButton => editButton;
    public Button OverviewButton => overviewButton;
    public Button CrewButton => crewButton;
    public Button DataButton => dataButton;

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
        viewButton = FindButton(viewButton, "ViewBtn");
        editButton = FindButton(editButton, "EditBtn");
        overviewButton = FindButton(overviewButton, "OverviewBtn");
        crewButton = FindButton(crewButton, "CrewBtn");
        dataButton = FindButton(dataButton, "DataBtn");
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
