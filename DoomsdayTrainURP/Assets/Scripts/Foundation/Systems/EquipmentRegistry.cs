using System.Collections.Generic;

public static class EquipmentRegistry
{
    private static readonly List<Equipment> registered = new List<Equipment>();
    private static readonly List<Equipment> equipmentBuffer = new List<Equipment>();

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

    public static IReadOnlyList<Equipment> GetRegisteredEquipment()
    {
        equipmentBuffer.Clear();

        for (int i = 0; i < registered.Count; i++)
        {
            Equipment equipment = registered[i];
            if (equipment == null || !equipment.IsJobConfigured)
                continue;

            equipmentBuffer.Add(equipment);
        }

        return equipmentBuffer;
    }

    public static IReadOnlyList<Equipment> GetEquipmentInScene()
    {
        equipmentBuffer.Clear();
        Equipment[] sceneEquipment = UnityEngine.Object.FindObjectsOfType<Equipment>(true);
        for (int i = 0; i < sceneEquipment.Length; i++)
        {
            Equipment equipment = sceneEquipment[i];
            if (equipment == null || !equipment.IsJobConfigured)
                continue;

            equipmentBuffer.Add(equipment);
        }

        return equipmentBuffer;
    }

    public static void ResetStaticState()
    {
        registered.Clear();
        equipmentBuffer.Clear();
    }
}
