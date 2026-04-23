using System;
using System.Collections.Generic;
using DG.Tweening;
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
        public RectTransform collectTarget;
        public RectTransform pulseTarget;

        public RectTransform ResolveCollectTarget(RectTransform fallback)
        {
            if (collectTarget != null)
                return collectTarget;

            if (innerBar != null)
                return innerBar.transform as RectTransform;

            if (valueText != null)
                return valueText.transform as RectTransform;

            return fallback;
        }

        public RectTransform ResolvePulseTarget(RectTransform fallback)
        {
            if (pulseTarget != null)
                return pulseTarget;

            if (innerBar != null)
            {
                RectTransform itemRoot = innerBar.GetComponentInParent<RectTransform>();
                while (itemRoot != null && itemRoot.parent != null && itemRoot.parent != fallback)
                    itemRoot = itemRoot.parent as RectTransform;

                if (itemRoot != null && itemRoot != fallback)
                    return itemRoot;
            }

            return fallback;
        }
    }

    [SerializeField] private List<ResourceBarBinding> bindings = new List<ResourceBarBinding>();
    [SerializeField] private float popScale = 1.12f;
    [SerializeField] private float popDuration = 0.08f;
    [SerializeField] private UITravelPanelView travelPanelView;

    private ResourceLedger boundLedger;
    private GroundBiomeTravelController pendingTravelController;
    private UIMapPanelView pendingMapPanelView;
    private readonly Dictionary<ResourceBarBinding, Vector3> baseScales = new Dictionary<ResourceBarBinding, Vector3>();
    private readonly Dictionary<ResourceBarBinding, Tween> popTweens = new Dictionary<ResourceBarBinding, Tween>();

    void OnEnable()
    {
        EnsureTravelPanel();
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
        EnsureTravelPanel();

        if (boundLedger == null)
            TryBind();
    }

    public void InitializeTravelPanel(GroundBiomeTravelController travelController, UIMapPanelView mapPanelView)
    {
        pendingTravelController = travelController;
        pendingMapPanelView = mapPanelView;
        EnsureTravelPanel();
        if (travelPanelView != null)
            travelPanelView.Initialize(travelController, mapPanelView);
    }

    public bool HasActiveTravelPanel()
    {
        return pendingTravelController != null && pendingTravelController.IsTraveling;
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
            {
                Apply(bindings[i]);
                PlayPop(bindings[i]);
            }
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

    public bool TryGetResourceTarget(ResourceDefinition resource, out RectTransform target)
    {
        target = null;
        if (resource == null)
            return false;

        RectTransform fallback = transform as RectTransform;
        for (int i = 0; i < bindings.Count; i++)
        {
            ResourceBarBinding binding = bindings[i];
            if (binding == null || binding.resource != resource)
                continue;

            target = binding.ResolveCollectTarget(fallback);
            return target != null;
        }

        target = fallback;
        return target != null;
    }

    void EnsureTravelPanel()
    {
        if (travelPanelView != null)
            return;

        Transform panel = FindChildRecursive(transform, "UITravelPanel");
        if (panel == null)
            return;

        travelPanelView = panel.GetComponent<UITravelPanelView>();
        if (travelPanelView == null)
            travelPanelView = panel.gameObject.AddComponent<UITravelPanelView>();

        if (pendingTravelController != null)
            travelPanelView.Initialize(pendingTravelController, pendingMapPanelView);
    }

    static Transform FindChildRecursive(Transform root, string childName)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name.Equals(childName, System.StringComparison.OrdinalIgnoreCase))
                return child;

            Transform nested = FindChildRecursive(child, childName);
            if (nested != null)
                return nested;
        }

        return null;
    }

    void PlayPop(ResourceBarBinding binding)
    {
        RectTransform target = binding != null ? binding.ResolvePulseTarget(transform as RectTransform) : null;
        if (target == null)
            return;

        if (!baseScales.TryGetValue(binding, out Vector3 baseScale))
        {
            baseScale = target.localScale;
            baseScales[binding] = baseScale;
        }

        if (popTweens.TryGetValue(binding, out Tween existing))
            existing?.Kill();

        target.localScale = baseScale;
        popTweens[binding] = DOTween.Sequence()
            .SetUpdate(true)
            .Append(target.DOScale(baseScale * popScale, popDuration).SetEase(Ease.OutQuad))
            .Append(target.DOScale(baseScale, popDuration).SetEase(Ease.OutBack));
    }

    void OnDestroy()
    {
        foreach (Tween tween in popTweens.Values)
            tween?.Kill();

        popTweens.Clear();
    }
}
