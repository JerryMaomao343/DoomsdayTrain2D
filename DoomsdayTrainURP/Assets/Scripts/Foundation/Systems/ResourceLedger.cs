using System;
using System.Collections.Generic;
using UnityEngine;

public class ResourceLedger : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        public ResourceDefinition resource;
        public float initial = 0f;
        public float max = 100f;
    }

    [SerializeField] private List<Entry> entries = new();

    private readonly Dictionary<ResourceDefinition, float> current = new();
    private readonly Dictionary<ResourceDefinition, float> maximum = new();

    public static ResourceLedger Instance { get; private set; }

    public event Action<ResourceDefinition> OnChanged;

    void Awake()
    {
        Instance = this;
        current.Clear();
        maximum.Clear();

        foreach (Entry entry in entries)
        {
            if (entry == null || entry.resource == null)
                continue;

            float maxValue = Mathf.Max(0f, entry.max);
            maximum[entry.resource] = maxValue;
            current[entry.resource] = Mathf.Clamp(entry.initial, 0f, maxValue);
        }
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public float GetCurrent(ResourceDefinition resource)
    {
        if (resource == null)
            return 0f;

        return current.TryGetValue(resource, out float value) ? value : 0f;
    }

    public float GetMax(ResourceDefinition resource)
    {
        if (resource == null)
            return 0f;

        return maximum.TryGetValue(resource, out float value) ? value : 0f;
    }

    public bool Has(ResourceDefinition resource)
    {
        return resource != null && maximum.ContainsKey(resource);
    }

    public void Add(ResourceDefinition resource, float amount)
    {
        if (resource == null || amount <= 0f)
            return;

        if (!maximum.TryGetValue(resource, out float maxValue))
            return;

        float curValue = current.TryGetValue(resource, out float existing) ? existing : 0f;
        current[resource] = Mathf.Min(curValue + amount, maxValue);
        OnChanged?.Invoke(resource);
    }

    public bool TryConsume(ResourceDefinition resource, float amount)
    {
        if (resource == null || amount <= 0f)
            return false;

        if (!maximum.ContainsKey(resource))
            return false;

        float curValue = current.TryGetValue(resource, out float existing) ? existing : 0f;
        if (curValue < amount)
            return false;

        current[resource] = curValue - amount;
        OnChanged?.Invoke(resource);
        return true;
    }

    public void SetMax(ResourceDefinition resource, float maxValue)
    {
        if (resource == null)
            return;

        float clampedMax = Mathf.Max(0f, maxValue);
        maximum[resource] = clampedMax;
        if (current.TryGetValue(resource, out float existing) && existing > clampedMax)
            current[resource] = clampedMax;

        OnChanged?.Invoke(resource);
    }

    public IReadOnlyList<Entry> Entries => entries;

    public static void ResetStaticState()
    {
        Instance = null;
    }
}
