using System;
using UnityEngine;

public enum TrainStatKind
{
    Temperature,
    Stability,
    Health,
    Thermometer,
}

public class TrainCarStats : MonoBehaviour
{
    [Header("Temperature (°C)")]
    [Range(-30f, 50f)]
    [SerializeField] private float temperature = 22f;

    [Header("Stability")]
    [Range(0f, 100f)]
    [SerializeField] private float stability = 100f;

    [Header("Health")]
    [Range(0f, 100f)]
    [SerializeField] private float health = 100f;

    [Header("Thermometer Readout (°C)")]
    [Range(-30f, 50f)]
    [SerializeField] private float thermometer = 22f;

    public event Action OnStatsChanged;

    public float Temperature
    {
        get => temperature;
        set => SetField(ref temperature, Mathf.Clamp(value, -30f, 50f));
    }

    public float Stability
    {
        get => stability;
        set => SetField(ref stability, Mathf.Clamp(value, 0f, 100f));
    }

    public float Health
    {
        get => health;
        set => SetField(ref health, Mathf.Clamp(value, 0f, 100f));
    }

    public float Thermometer
    {
        get => thermometer;
        set => SetField(ref thermometer, Mathf.Clamp(value, -30f, 50f));
    }

    public float GetValue(TrainStatKind kind)
    {
        switch (kind)
        {
            case TrainStatKind.Temperature: return temperature;
            case TrainStatKind.Stability: return stability;
            case TrainStatKind.Health: return health;
            case TrainStatKind.Thermometer: return thermometer;
        }
        return 0f;
    }

    public void GetRange(TrainStatKind kind, out float min, out float max)
    {
        switch (kind)
        {
            case TrainStatKind.Temperature:
            case TrainStatKind.Thermometer:
                min = -30f; max = 50f; return;
            case TrainStatKind.Stability:
            case TrainStatKind.Health:
                min = 0f; max = 100f; return;
        }
        min = 0f; max = 1f;
    }

    public void SetValue(TrainStatKind kind, float value)
    {
        switch (kind)
        {
            case TrainStatKind.Temperature: Temperature = value; break;
            case TrainStatKind.Stability: Stability = value; break;
            case TrainStatKind.Health: Health = value; break;
            case TrainStatKind.Thermometer: Thermometer = value; break;
        }
    }

    void OnValidate()
    {
        OnStatsChanged?.Invoke();
    }

    void SetField(ref float field, float newValue)
    {
        if (Mathf.Approximately(field, newValue))
            return;
        field = newValue;
        OnStatsChanged?.Invoke();
    }

    public void NotifyChanged() => OnStatsChanged?.Invoke();
}
