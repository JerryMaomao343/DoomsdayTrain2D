using UnityEngine;

[CreateAssetMenu(menuName = "DoomsdayTrain/Skill Definition", fileName = "SkillDefinition")]
public class SkillDefinition : ScriptableObject
{
    [SerializeField] private string displayName = "新技能";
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
