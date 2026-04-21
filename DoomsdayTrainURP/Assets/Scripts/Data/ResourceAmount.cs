using System;
using UnityEngine;

[Serializable]
public struct ResourceAmount
{
    [SerializeField] private ResourceDefinition resource;
    [SerializeField] private float amount;

    public ResourceDefinition Resource => resource;
    public float Amount => amount;

    public ResourceAmount(ResourceDefinition resource, float amount)
    {
        this.resource = resource;
        this.amount = amount;
    }
}
