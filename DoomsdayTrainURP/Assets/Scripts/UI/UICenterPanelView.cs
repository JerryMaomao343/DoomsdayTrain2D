using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UICenterPanelView : MonoBehaviour
{
    [Serializable]
    public class ResourceBarBinding
    {
        public ResourceDefinition resource;
        public Image innerBar;
        public TMP_Text valueText;
    }

    [SerializeField] private List<ResourceBarBinding> bindings = new List<ResourceBarBinding>();

    private ResourceLedger boundLedger;

    void OnEnable()
    {
        TryBind();
        RefreshAll();
    }

    void OnDisable()
    {
        if (boundLedger != null)
            boundLedger.OnChanged -= HandleChanged;
        boundLedger = null;
    }

    void Update()
    {
        if (boundLedger == null)
            TryBind();
    }

    void TryBind()
    {
        ResourceLedger ledger = ResourceLedger.Instance;
        if (ledger == null || ledger == boundLedger)
            return;

        if (boundLedger != null)
            boundLedger.OnChanged -= HandleChanged;

        boundLedger = ledger;
        boundLedger.OnChanged += HandleChanged;
        RefreshAll();
    }

    void HandleChanged(ResourceDefinition resource)
    {
        for (int i = 0; i < bindings.Count; i++)
        {
            if (bindings[i] != null && bindings[i].resource == resource)
                Apply(bindings[i]);
        }
    }

    void RefreshAll()
    {
        for (int i = 0; i < bindings.Count; i++)
            Apply(bindings[i]);
    }

    void Apply(ResourceBarBinding binding)
    {
        if (binding == null || binding.resource == null || boundLedger == null)
            return;

        float cur = boundLedger.GetCurrent(binding.resource);
        float max = boundLedger.GetMax(binding.resource);

        if (binding.innerBar != null)
            binding.innerBar.fillAmount = max > 0f ? Mathf.Clamp01(cur / max) : 0f;

        if (binding.valueText != null)
            binding.valueText.text = $"{cur:0}/{max:0}";
    }
}
