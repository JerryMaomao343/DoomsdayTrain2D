using UnityEngine;

public sealed class CharacterJobOption
{
    public CharacterJobOption(Equipment equipment)
    {
        Equipment = equipment;
        DisplayName = equipment != null ? equipment.DisplayName : "Equipment";
        Icon = equipment != null ? equipment.Icon : null;
        IsAvailable = equipment != null && equipment.IsAvailable;

        ResourceAmount output = GetPrimaryOutput(equipment);
        OutputIcon = output.Resource != null ? output.Resource.Icon : null;
        OutputLabel = output.Resource != null
            ? $"{output.Amount:0.#}"
            : string.Empty;
    }

    public string DisplayName { get; }
    public Sprite Icon { get; }
    public Sprite OutputIcon { get; }
    public string OutputLabel { get; }
    public Equipment Equipment { get; }
    public bool IsAvailable { get; }

    private static ResourceAmount GetPrimaryOutput(Equipment equipment)
    {
        ResourceAmount[] outputs = equipment != null ? equipment.Outputs : null;
        if (outputs == null)
            return default;

        for (int i = 0; i < outputs.Length; i++)
        {
            if (outputs[i].Resource != null && outputs[i].Amount > 0f)
                return outputs[i];
        }

        return default;
    }
}
