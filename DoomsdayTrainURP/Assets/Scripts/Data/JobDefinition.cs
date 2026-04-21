using UnityEngine;

[CreateAssetMenu(menuName = "DoomsdayTrain/Job Definition", fileName = "JobDefinition")]
public class JobDefinition : ScriptableObject
{
    [SerializeField] private string displayName = "新工作";
    [SerializeField] private Sprite icon;
    [SerializeField] private Sprite outputIcon;
    [SerializeField] private string outputLabel;
    [SerializeField, TextArea] private string description;
    [SerializeField] private EquipmentDefinition requiredEquipment;

    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? "新工作" : displayName;
    public Sprite Icon => icon;
    public Sprite OutputIcon => outputIcon;
    public string OutputLabel => outputLabel;
    public string Description => description;
    public EquipmentDefinition RequiredEquipment => requiredEquipment;
}
