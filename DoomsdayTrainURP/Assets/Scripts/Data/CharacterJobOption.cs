using UnityEngine;

public sealed class CharacterJobOption
{
    public CharacterJobOption(EquipmentDefinition equipment)
    {
        RequiredEquipment = equipment;
        DisplayName = equipment != null ? equipment.DisplayName : "未配置工作";
        Icon = equipment != null ? equipment.Icon : null;

        ResourceAmount output = GetPrimaryOutput(equipment);
        OutputIcon = output.Resource != null ? output.Resource.Icon : null;
        OutputLabel = output.Resource != null
            ? $"+{output.Amount:0.#} {output.Resource.DisplayName}"
            : string.Empty;
    }

    public string DisplayName { get; }
    public Sprite Icon { get; }
    public Sprite OutputIcon { get; }
    public string OutputLabel { get; }
    public EquipmentDefinition RequiredEquipment { get; }

    private static ResourceAmount GetPrimaryOutput(EquipmentDefinition equipment)
    {
        if (equipment == null || equipment.Outputs == null)
            return default;

        for (int i = 0; i < equipment.Outputs.Length; i++)
        {
            if (equipment.Outputs[i].Resource != null && equipment.Outputs[i].Amount > 0f)
                return equipment.Outputs[i];
        }

        return default;
    }
}
