using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DisallowMultipleComponent]
public sealed class DebugEncounterEventController : MonoBehaviour
{
    [Header("Debug UI")]
    [SerializeField] private bool debugUiEnabled = true;
    [SerializeField] private KeyCode toggleUiKey = KeyCode.BackQuote;
    [SerializeField] private Rect windowRect = new Rect(24f, 24f, 220f, 120f);

    [Header("Scene References")]
    [SerializeField] private Volume globalVolume;
    [SerializeField] private RedVolumeLightFlicker[] redVolumeLights;

    [Header("Post FX")]
    [SerializeField] private float effectBlendSpeed = 2.2f;

    private ChromaticAberration chromaticAberration;
    private ShadowsMidtonesHighlights shadowsMidtonesHighlights;
    private bool isEncounterActive;
    private bool isWindowOpen;
    private float encounterBlend;
    private Color baseShadows;
    private Color baseMidtones;
    private Color baseHighlights;
    private float baseChromaticIntensity;

    public bool IsEncounterActive => isEncounterActive;

    private void Reset()
    {
        AutoResolveReferences();
    }

    private void OnValidate()
    {
        effectBlendSpeed = Mathf.Max(0.01f, effectBlendSpeed);
        AutoResolveReferences();
    }

    private void Awake()
    {
        AutoResolveReferences();
        CacheVolumeOverrides();
        encounterBlend = 0f;
        ApplyPostFx(0f);
        BroadcastEncounterState(false);
    }

    private void Update()
    {
        if (debugUiEnabled && Input.GetKeyDown(toggleUiKey))
            isWindowOpen = !isWindowOpen;

        AutoResolveReferences();

        float targetBlend = isEncounterActive ? 1f : 0f;
        encounterBlend = Mathf.MoveTowards(encounterBlend, targetBlend, effectBlendSpeed * Time.unscaledDeltaTime);
        ApplyPostFx(encounterBlend);
    }

    private void OnGUI()
    {
        if (!debugUiEnabled || !isWindowOpen)
            return;

        windowRect = GUI.Window(GetInstanceID(), windowRect, DrawWindow, "Encounter Debug");
    }

    private void DrawWindow(int windowId)
    {
        GUILayout.BeginVertical();
        GUILayout.Label(isEncounterActive ? "State: Active" : "State: Idle");

        string buttonLabel = isEncounterActive ? "关闭遇敌" : "遇敌";
        if (GUILayout.Button(buttonLabel, GUILayout.Height(32f)))
            SetEncounterActive(!isEncounterActive);

        if (GUILayout.Button("雷击闪一下"))
            TriggerLightningPulse();

        GUILayout.EndVertical();
        GUI.DragWindow(new Rect(0f, 0f, 10000f, 20f));
    }

    [ContextMenu("Trigger Encounter")]
    public void TriggerEncounter()
    {
        SetEncounterActive(true);
    }

    [ContextMenu("Clear Encounter")]
    public void ClearEncounter()
    {
        SetEncounterActive(false);
    }

    public void SetEncounterActive(bool active)
    {
        isEncounterActive = active;
        BroadcastEncounterState(active);
    }

    public void TriggerLightningPulse()
    {
        if (redVolumeLights == null)
            return;

        for (int i = 0; i < redVolumeLights.Length; i++)
        {
            if (redVolumeLights[i] != null)
                redVolumeLights[i].EnableEncounterFlicker();
        }
    }

    private void AutoResolveReferences()
    {
        if (globalVolume == null)
            globalVolume = FindVolumeByName("GlobalVolum");

        redVolumeLights = FindObjectsOfType<RedVolumeLightFlicker>(true);
    }

    private Volume FindVolumeByName(string objectName)
    {
        Volume[] volumes = FindObjectsOfType<Volume>(true);
        for (int i = 0; i < volumes.Length; i++)
        {
            if (volumes[i] != null && volumes[i].name == objectName)
                return volumes[i];
        }

        return null;
    }

    private void CacheVolumeOverrides()
    {
        chromaticAberration = null;
        shadowsMidtonesHighlights = null;

        if (globalVolume == null || globalVolume.profile == null)
            return;

        globalVolume.profile.TryGet(out chromaticAberration);
        globalVolume.profile.TryGet(out shadowsMidtonesHighlights);

        if (chromaticAberration != null)
        {
            baseChromaticIntensity = chromaticAberration.intensity.value;
            chromaticAberration.active = false;
        }

        if (shadowsMidtonesHighlights != null)
        {
            baseShadows = shadowsMidtonesHighlights.shadows.value;
            baseMidtones = shadowsMidtonesHighlights.midtones.value;
            baseHighlights = shadowsMidtonesHighlights.highlights.value;
            shadowsMidtonesHighlights.active = false;
        }
    }

    private void BroadcastEncounterState(bool active)
    {
        if (redVolumeLights == null)
            return;

        for (int i = 0; i < redVolumeLights.Length; i++)
        {
            if (redVolumeLights[i] != null)
                redVolumeLights[i].SetEncounterActive(active);
        }
    }

    private void ApplyPostFx(float normalizedWeight)
    {
        if (chromaticAberration != null)
        {
            chromaticAberration.active = normalizedWeight > 0.001f;
            chromaticAberration.intensity.Override(Mathf.Lerp(0f, baseChromaticIntensity, normalizedWeight));
        }

        if (shadowsMidtonesHighlights != null)
        {
            bool isActive = normalizedWeight > 0.001f;
            shadowsMidtonesHighlights.active = isActive;
            shadowsMidtonesHighlights.shadows.Override(BlendSmhColor(baseShadows, normalizedWeight));
            shadowsMidtonesHighlights.midtones.Override(BlendSmhColor(baseMidtones, normalizedWeight));
            shadowsMidtonesHighlights.highlights.Override(BlendSmhColor(baseHighlights, normalizedWeight));
        }
    }

    private static Color BlendSmhColor(Color target, float normalizedWeight)
    {
        Color blended = Color.Lerp(Vector4.one, target, normalizedWeight);
        blended.a = Mathf.Lerp(0f, target.a, normalizedWeight);
        return blended;
    }
}
