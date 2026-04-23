using UnityEngine;

public class PowerGrid : MonoBehaviour
{
    [SerializeField] private ResourceDefinition powerResource;

    public static PowerGrid Instance { get; private set; }

    public float CurrentConsumption { get; private set; }
    public float CurrentGeneration { get; private set; }
    public ResourceDefinition PowerResource => powerResource;

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void Update()
    {
        float consumption = 0f;
        float generation = 0f;

        var all = EquipmentRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            Equipment equipment = all[i];
            if (equipment == null || !equipment.IsJobConfigured || equipment.CurrentState != Equipment.State.Working)
                continue;

            consumption += equipment.PowerCostPerCycle * equipment.ProgressPerSecond;
            generation += equipment.PowerGenerationPerCycle * equipment.ProgressPerSecond;
        }

        CurrentConsumption = consumption;
        CurrentGeneration = generation;
    }

    public bool CanReservePower(float amount)
    {
        if (amount <= 0f || ResourceLedger.Instance == null || powerResource == null)
            return true;

        return ResourceLedger.Instance.GetCurrent(powerResource) + 0.001f >= amount;
    }

    public bool TryConsumeForWork(float amount)
    {
        if (amount <= 0f || ResourceLedger.Instance == null || powerResource == null)
            return true;

        return ResourceLedger.Instance.TryConsume(powerResource, amount);
    }

    public void AddGeneratedPower(float amount)
    {
        if (amount <= 0f || ResourceLedger.Instance == null || powerResource == null)
            return;

        ResourceLedger.Instance.Add(powerResource, amount);
    }

    public static void ResetStaticState()
    {
        Instance = null;
    }
}
