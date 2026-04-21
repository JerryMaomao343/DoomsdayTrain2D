using UnityEngine;

[CreateAssetMenu(menuName = "DoomsdayTrain/Job Definition", fileName = "JobDefinition")]
public class JobDefinition : ScriptableObject
{
    [SerializeField] private string displayName = "新工作";
    [SerializeField] private Sprite icon;
    [SerializeField] private Sprite outputIcon;
    [SerializeField] private string outputLabel;
    [SerializeField, TextArea] private string description;

    public string DisplayName => displayName;
    public Sprite Icon => icon;
    public Sprite OutputIcon => outputIcon;
    public string OutputLabel => outputLabel;
    public string Description => description;
}
