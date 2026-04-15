using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class RedVolumeLightFlicker : MonoBehaviour
{
    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");

    [SerializeField] private Renderer[] beamRenderers;
    [SerializeField] private float inactiveIntensity = 0f;
    [SerializeField] private float encounterMinIntensity = 0.045f;
    [SerializeField] private float encounterMaxIntensity = 0.06f;
    [SerializeField] private float activationBlendSpeed = 1.35f;
    [SerializeField] private float fadeSpeed = 7.5f;
    [SerializeField] private Vector2 pulseIntervalRange = new Vector2(0.08f, 0.35f);
    [SerializeField] private Vector2 burstIntervalRange = new Vector2(1.1f, 2.8f);
    [SerializeField] private Vector2 burstPulseCountRange = new Vector2(2f, 5f);
    [SerializeField] private Vector2 pulseStrengthRange = new Vector2(0.45f, 1f);

    private readonly List<Material> runtimeMaterials = new List<Material>();

    private bool isEncounterActive;
    private float activationBlend;
    private float pulse;
    private float nextPulseTime;
    private int remainingBurstPulses;
    private float intervalScale;
    private float burstScale;
    private float strengthBias;

    private void Reset()
    {
        AutoResolveBeamRenderers();
    }

    private void OnValidate()
    {
        pulseIntervalRange.x = Mathf.Max(0.02f, pulseIntervalRange.x);
        pulseIntervalRange.y = Mathf.Max(pulseIntervalRange.x, pulseIntervalRange.y);
        burstIntervalRange.x = Mathf.Max(0.1f, burstIntervalRange.x);
        burstIntervalRange.y = Mathf.Max(burstIntervalRange.x, burstIntervalRange.y);
        burstPulseCountRange.x = Mathf.Max(1f, burstPulseCountRange.x);
        burstPulseCountRange.y = Mathf.Max(burstPulseCountRange.x, burstPulseCountRange.y);
        pulseStrengthRange.x = Mathf.Clamp01(pulseStrengthRange.x);
        pulseStrengthRange.y = Mathf.Clamp(pulseStrengthRange.y, pulseStrengthRange.x, 1f);
        inactiveIntensity = Mathf.Max(0f, inactiveIntensity);
        encounterMinIntensity = Mathf.Max(inactiveIntensity, encounterMinIntensity);
        encounterMaxIntensity = Mathf.Max(encounterMinIntensity, encounterMaxIntensity);
        activationBlendSpeed = Mathf.Max(0.01f, activationBlendSpeed);
        fadeSpeed = Mathf.Max(0.01f, fadeSpeed);

        AutoResolveBeamRenderers();
    }

    private void Awake()
    {
        AutoResolveBeamRenderers();
        CacheRuntimeMaterials();
        InitializeRandomProfile();
        activationBlend = 0f;
        ApplyIntensity(0f, 0f);
        ScheduleNextBurst(initial: true);
    }

    private void Update()
    {
        float targetBlend = isEncounterActive ? 1f : 0f;
        activationBlend = Mathf.MoveTowards(activationBlend, targetBlend, activationBlendSpeed * Time.unscaledDeltaTime);

        if (isEncounterActive)
        {
            if (Time.unscaledTime >= nextPulseTime)
                AdvanceBurstState();

            pulse = Mathf.MoveTowards(pulse, 0f, fadeSpeed * Time.unscaledDeltaTime);
        }
        else
        {
            pulse = Mathf.MoveTowards(pulse, 0f, fadeSpeed * 1.5f * Time.unscaledDeltaTime);
        }

        ApplyIntensity(pulse, activationBlend);
    }

    [ContextMenu("Enable Encounter Flicker")]
    public void EnableEncounterFlicker()
    {
        SetEncounterActive(true);
    }

    [ContextMenu("Disable Encounter Flicker")]
    public void DisableEncounterFlicker()
    {
        SetEncounterActive(false);
    }

    public void SetEncounterActive(bool active)
    {
        isEncounterActive = active;
        if (active)
            QueueInitialBurst();
    }

    private void AutoResolveBeamRenderers()
    {
        if (beamRenderers != null && beamRenderers.Length > 0)
            return;

        List<Renderer> matches = new List<Renderer>();
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || renderer.sharedMaterial == null)
                continue;

            if (renderer.name.IndexOf("Beam", System.StringComparison.OrdinalIgnoreCase) >= 0)
                matches.Add(renderer);
        }

        beamRenderers = matches.ToArray();
    }

    private void CacheRuntimeMaterials()
    {
        runtimeMaterials.Clear();

        if (beamRenderers == null)
            return;

        for (int i = 0; i < beamRenderers.Length; i++)
        {
            Renderer renderer = beamRenderers[i];
            if (renderer == null || renderer.sharedMaterial == null)
                continue;

            runtimeMaterials.Add(renderer.material);
        }
    }

    private void InitializeRandomProfile()
    {
        int seed = gameObject.GetInstanceID();
        Vector3 position = transform.position;
        seed ^= Mathf.RoundToInt(position.x * 100f);
        seed ^= Mathf.RoundToInt(position.y * 100f) << 2;
        seed ^= Mathf.RoundToInt(position.z * 100f) << 4;

        Random.State previousState = Random.state;
        Random.InitState(seed);
        intervalScale = Random.Range(0.82f, 1.22f);
        burstScale = Random.Range(0.85f, 1.18f);
        strengthBias = Random.Range(0.9f, 1.08f);
        Random.state = previousState;
    }

    private void AdvanceBurstState()
    {
        if (remainingBurstPulses <= 0)
        {
            ScheduleNextBurst(initial: false);
            return;
        }

        remainingBurstPulses--;
        pulse = Mathf.Clamp01(Random.Range(pulseStrengthRange.x, pulseStrengthRange.y) * strengthBias);

        if (remainingBurstPulses > 0)
            nextPulseTime = Time.unscaledTime + Random.Range(pulseIntervalRange.x, pulseIntervalRange.y) * intervalScale;
        else
            nextPulseTime = Time.unscaledTime + Random.Range(burstIntervalRange.x, burstIntervalRange.y) * burstScale;
    }

    private void ScheduleNextBurst(bool initial)
    {
        remainingBurstPulses = Mathf.RoundToInt(Random.Range(burstPulseCountRange.x, burstPulseCountRange.y));
        float delay = initial
            ? Random.Range(0.18f, 0.45f) * intervalScale
            : Random.Range(burstIntervalRange.x, burstIntervalRange.y) * burstScale;
        nextPulseTime = Time.unscaledTime + delay;
    }

    private void QueueInitialBurst()
    {
        remainingBurstPulses = Mathf.RoundToInt(Random.Range(burstPulseCountRange.x, burstPulseCountRange.y));
        nextPulseTime = Time.unscaledTime + Random.Range(0.18f, 0.4f) * intervalScale;
    }

    private void ApplyIntensity(float normalizedPulse, float blend)
    {
        if (runtimeMaterials.Count == 0)
            return;

        float normalized = Mathf.Clamp01(normalizedPulse);
        float encounterIntensity = isEncounterActive
            ? Mathf.Lerp(encounterMinIntensity, encounterMaxIntensity, normalized)
            : inactiveIntensity;
        float targetIntensity = Mathf.Lerp(inactiveIntensity, encounterIntensity, blend);

        for (int i = 0; i < runtimeMaterials.Count; i++)
        {
            Material material = runtimeMaterials[i];
            if (material == null || !material.HasProperty(IntensityId))
                continue;

            material.SetFloat(IntensityId, targetIntensity);
        }
    }
}
