using UnityEngine;

[CreateAssetMenu(menuName = "DoomsdayTrain/Resource Definition", fileName = "ResourceDefinition")]
public class ResourceDefinition : ScriptableObject
{
    [SerializeField] private string id = "resource_id";
    [SerializeField] private string displayName = "资源";
    [SerializeField] private Sprite icon;

    public string Id => id;
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? "资源" : displayName;
    public Sprite Icon => icon;
}
