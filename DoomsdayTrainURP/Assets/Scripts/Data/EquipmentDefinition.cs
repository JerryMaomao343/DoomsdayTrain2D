using UnityEngine;

[CreateAssetMenu(menuName = "DoomsdayTrain/Equipment Definition", fileName = "EquipmentDefinition")]
public class EquipmentDefinition : ScriptableObject
{
    [SerializeField] private string displayName = "设备";
    [SerializeField] private Sprite icon;
    [SerializeField] private float powerCostPerCycle = 0f;
    [SerializeField] private float powerGenerationPerCycle = 0f;
    [SerializeField] private float workDurationSeconds = 10f;
    [SerializeField] private ResourceAmount[] outputs;
    [SerializeField] private int workerCapacity = 1;

    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? "设备" : displayName;
    public Sprite Icon => icon;
    public float PowerCostPerCycle => Mathf.Max(0f, powerCostPerCycle);
    public float PowerGenerationPerCycle => Mathf.Max(0f, powerGenerationPerCycle);
    public float WorkDurationSeconds => Mathf.Max(0.01f, workDurationSeconds);
    public ResourceAmount[] Outputs => outputs;
    public int WorkerCapacity => Mathf.Max(1, workerCapacity);
}
