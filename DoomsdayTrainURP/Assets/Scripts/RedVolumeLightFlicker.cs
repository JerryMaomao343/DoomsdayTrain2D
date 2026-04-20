using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

[DisallowMultipleComponent]
public sealed class RedVolumeLightFlicker : MonoBehaviour
{
    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");

    [SerializeField] private Renderer[] beamRenderers;
    [SerializeField] private float inactiveIntensity = 0f;
    [SerializeField] private float encounterMinIntensity = 0.045f;
    [SerializeField] private float encounterMaxIntensity = 0.06f;
    [SerializeField] private float activationBlendSpeed = 1.35f;
    [SerializeField] private Vector2 breathSpeedRange = new Vector2(0.1f, 0.22f);
    [SerializeField] private Vector2 breathAmplitudeRange = new Vector2(0.65f, 1f);

    private readonly List<Material> runtimeMaterials = new List<Material>();

    private float activationBlend;
    private float breathSpeed;
    private float breathAmplitude;
    private float breathPhase;

    private void Reset()
    {
        AutoResolveBeamRenderers();
    }

    private void OnValidate()
    {
        inactiveIntensity = Mathf.Max(0f, inactiveIntensity);
        encounterMinIntensity = Mathf.Max(inactiveIntensity, encounterMinIntensity);
        encounterMaxIntensity = Mathf.Max(encounterMinIntensity, encounterMaxIntensity);
        activationBlendSpeed = Mathf.Max(0.01f, activationBlendSpeed);
        breathSpeedRange.x = Mathf.Max(0.01f, breathSpeedRange.x);
        breathSpeedRange.y = Mathf.Max(breathSpeedRange.x, breathSpeedRange.y);
        breathAmplitudeRange.x = Mathf.Clamp01(breathAmplitudeRange.x);
        breathAmplitudeRange.y = Mathf.Clamp(breathAmplitudeRange.y, breathAmplitudeRange.x, 1f);

        ClearStaticFlagsRecursively(transform);
        AutoResolveBeamRenderers();
    }

    private void Awake()
    {
        ClearStaticFlagsRecursively(transform);
        AutoResolveBeamRenderers();
        CacheRuntimeMaterials();
        InitializeRandomProfile();
        activationBlend = 1f;
        ApplyIntensity(EvaluateBreath(Time.unscaledTime), activationBlend);
    }

    private void Update()
    {
        activationBlend = Mathf.MoveTowards(activationBlend, 1f, activationBlendSpeed * Time.unscaledDeltaTime);
        float breath = EvaluateBreath(Time.unscaledTime);
        ApplyIntensity(breath, activationBlend);
    }

    public void SetEncounterActive(bool active)
    {
        // Kept for backwards compatibility. Map lights are now model-owned and always visible.
    }

    private void AutoResolveBeamRenderers()
    {
        if (HasUsableBeamRendererReferences())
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

    private bool HasUsableBeamRendererReferences()
    {
        if (beamRenderers == null || beamRenderers.Length == 0)
            return false;

        for (int i = 0; i < beamRenderers.Length; i++)
        {
            Renderer renderer = beamRenderers[i];
            if (renderer != null && renderer.sharedMaterial != null)
                return true;
        }

        return false;
    }

    private void CacheRuntimeMaterials()
    {
        runtimeMaterials.Clear();

        if (!HasUsableBeamRendererReferences())
            AutoResolveBeamRenderers();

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
        breathSpeed = Random.Range(breathSpeedRange.x, breathSpeedRange.y);
        breathAmplitude = Random.Range(breathAmplitudeRange.x, breathAmplitudeRange.y);
        breathPhase = Random.Range(0f, Mathf.PI * 2f);
        Random.state = previousState;
    }

    private float EvaluateBreath(float time)
    {
        float wave = Mathf.Sin((time * breathSpeed * Mathf.PI * 2f) + breathPhase);
        float normalized = 0.5f + 0.5f * wave;
        return Mathf.Lerp(1f - breathAmplitude, 1f, normalized);
    }

    private void ApplyIntensity(float normalizedPulse, float blend)
    {
        if (runtimeMaterials.Count == 0)
            return;

        float normalized = Mathf.Clamp01(normalizedPulse);
        float encounterIntensity = Mathf.Lerp(encounterMinIntensity, encounterMaxIntensity, normalized);
        float targetIntensity = Mathf.Lerp(inactiveIntensity, encounterIntensity, blend);

        for (int i = 0; i < runtimeMaterials.Count; i++)
        {
            Material material = runtimeMaterials[i];
            if (material == null || !material.HasProperty(IntensityId))
                continue;

            material.SetFloat(IntensityId, targetIntensity);
        }
    }

    private static void ClearStaticFlagsRecursively(Transform root)
    {
        if (root == null)
            return;

        for (int i = 0; i < root.childCount; i++)
            ClearStaticFlagsRecursively(root.GetChild(i));

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            GameObjectUtility.SetStaticEditorFlags(root.gameObject, 0);
            EditorUtility.SetDirty(root.gameObject);
            return;
        }
#endif

        root.gameObject.isStatic = false;
    }
}
