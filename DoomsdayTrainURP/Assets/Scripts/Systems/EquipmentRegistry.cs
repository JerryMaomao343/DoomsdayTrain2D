using System.Collections.Generic;

public static class EquipmentRegistry
{
    private static readonly List<Equipment> registered = new List<Equipment>();
    private static readonly List<EquipmentDefinition> definitionBuffer = new List<EquipmentDefinition>();

    public static IReadOnlyList<Equipment> All => registered;

    public static void Register(Equipment equipment)
    {
        if (equipment == null || registered.Contains(equipment))
            return;
        registered.Add(equipment);
    }

    public static void Unregister(Equipment equipment)
    {
        if (equipment == null)
            return;
        registered.Remove(equipment);
    }

    public static Equipment FindFirstAvailable(EquipmentDefinition definition)
    {
        if (definition == null)
            return null;

        for (int i = 0; i < registered.Count; i++)
        {
            Equipment e = registered[i];
            if (e != null && e.Definition == definition && e.IsAvailable)
                return e;
        }
        return null;
    }

    public static IReadOnlyList<EquipmentDefinition> GetAvailableDefinitions()
    {
        definitionBuffer.Clear();

        for (int i = 0; i < registered.Count; i++)
        {
            Equipment equipment = registered[i];
            if (equipment == null || equipment.Definition == null)
                continue;

            if (!definitionBuffer.Contains(equipment.Definition))
                definitionBuffer.Add(equipment.Definition);
        }

        return definitionBuffer;
    }

    public static IReadOnlyList<EquipmentDefinition> GetAvailableDefinitionsInScene()
    {
        definitionBuffer.Clear();
        Equipment[] sceneEquipment = UnityEngine.Object.FindObjectsOfType<Equipment>(true);
        for (int i = 0; i < sceneEquipment.Length; i++)
        {
            Equipment equipment = sceneEquipment[i];
            if (equipment == null || equipment.Definition == null)
                continue;

            if (!definitionBuffer.Contains(equipment.Definition))
                definitionBuffer.Add(equipment.Definition);
        }

        return definitionBuffer;
    }
}
