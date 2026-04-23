using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class BiomeTransitionDirector : MonoBehaviour
{
    [Serializable]
    public sealed class BiomeProfile
    {
        public GroundBiome biome = GroundBiome.Grass;

        [Header("Frost Lens")]
        [Range(0f, 1f)] public float frostLensIntensity = 0f;

        [Header("Danger Post FX")]
        [Tooltip("Drive DangerAtmosphereController post FX (chromatic aberration + shadow tint) while this biome is effective.")]
        public bool enableDangerPostFx = false;

        [Header("Audio")]
        [Tooltip("One-shot prompt clips played the moment this biome becomes effective.")]
        public AudioClip[] enterPromptClips = Array.Empty<AudioClip>();
        [Tooltip("Looping ambient clip while this biome is effective. Empty = no ambient.")]
        public AudioClip ambientClip;
    }

    [Header("References")]
    [SerializeField] private GroundBiomeTravelController biomeTravelController;
    [SerializeField] private DangerAtmosphereController dangerAtmosphereController;
    [SerializeField] private TrainController trainController;

    [Header("Frost Lens Fade")]
    [Tooltip("Seconds to reach the target frost lens intensity.")]
    [SerializeField] private float frostLensFadeInDuration = 1f;
    [SerializeField] private float frostLensFadeOutDuration = 1f;

    [Header("Profiles")]
    [SerializeField] private BiomeProfile[] profiles = Array.Empty<BiomeProfile>();

    private GroundBiome activeBiome;
    private bool hasActiveBiome;
    private float frostCurrent;

    private void Reset()
    {
        AutoResolveReferences();
        EnsureDefaultProfiles();
    }

    private void OnValidate()
    {
        AutoResolveReferences();
        EnsureDefaultProfiles();
        frostLensFadeInDuration = Mathf.Max(0.0001f, frostLensFadeInDuration);
        frostLensFadeOutDuration = Mathf.Max(0.0001f, frostLensFadeOutDuration);
    }

    private void OnEnable()
    {
        AutoResolveReferences();

        if (biomeTravelController != null)
            biomeTravelController.OnEffectiveBiomeChanged += HandleEffectiveBiomeChanged;

        SyncToBiome(true);
    }

    private void OnDisable()
    {
        if (biomeTravelController != null)
            biomeTravelController.OnEffectiveBiomeChanged -= HandleEffectiveBiomeChanged;

        DeactivateActiveProfile();
        FrostLensFeature.SetRuntimeIntensity(0f);
        frostCurrent = 0f;
        hasActiveBiome = false;
    }

    private void Update()
    {
        BiomeProfile profile = GetActiveProfile();
        bool suppressFrostForInterior = trainController != null && trainController.IsObserving;
        float target = !suppressFrostForInterior && profile != null ? Mathf.Clamp01(profile.frostLensIntensity) : 0f;
        float duration = target > frostCurrent ? frostLensFadeInDuration : frostLensFadeOutDuration;
        frostCurrent = Mathf.MoveTowards(frostCurrent, target, Time.unscaledDeltaTime / Mathf.Max(0.0001f, duration));
        FrostLensFeature.SetRuntimeIntensity(frostCurrent);
    }

    private void HandleEffectiveBiomeChanged()
    {
        SyncToBiome(false);
    }

    private void SyncToBiome(bool force)
    {
        if (biomeTravelController == null)
            return;

        GroundBiome target = biomeTravelController.EffectiveBiome;
        if (!force && hasActiveBiome && target == activeBiome)
            return;

        DeactivateActiveProfile();

        activeBiome = target;
        hasActiveBiome = true;

        BiomeProfile profile = GetProfile(target);
        if (profile == null || dangerAtmosphereController == null)
            return;

        string sourceId = GetSourceId(target);

        if (profile.enterPromptClips != null)
        {
            for (int i = 0; i < profile.enterPromptClips.Length; i++)
            {
                AudioClip clip = profile.enterPromptClips[i];
                if (clip != null)
                    dangerAtmosphereController.PlayPrompt(clip);
            }
        }

        dangerAtmosphereController.SetAmbientClip(sourceId, profile.ambientClip);

        if (profile.enableDangerPostFx)
            dangerAtmosphereController.SetPostFxActive(sourceId, true);
        else
            dangerAtmosphereController.SetPostFxActive(sourceId, false);
    }

    private void DeactivateActiveProfile()
    {
        if (!hasActiveBiome || dangerAtmosphereController == null)
            return;

        string sourceId = GetSourceId(activeBiome);
        dangerAtmosphereController.SetAmbientClip(sourceId, null);
        dangerAtmosphereController.SetPostFxActive(sourceId, false);
    }

    private static string GetSourceId(GroundBiome biome)
    {
        return "biome." + biome.ToString().ToLowerInvariant();
    }

    private BiomeProfile GetActiveProfile()
    {
        if (!hasActiveBiome)
            return null;
        return GetProfile(activeBiome);
    }

    private BiomeProfile GetProfile(GroundBiome biome)
    {
        if (profiles == null)
            return null;

        for (int i = 0; i < profiles.Length; i++)
        {
            if (profiles[i] != null && profiles[i].biome == biome)
                return profiles[i];
        }
        return null;
    }

    private void AutoResolveReferences()
    {
        DoomsdayTrainSceneReferences references = DoomsdayTrainSceneReferences.Active;
        if (references != null)
        {
            if (biomeTravelController == null)
                biomeTravelController = references.BiomeTravelController;
            if (dangerAtmosphereController == null)
                dangerAtmosphereController = references.DangerAtmosphereController;
            if (trainController == null)
                trainController = references.TrainController;
        }

        if (biomeTravelController == null)
            biomeTravelController = DoomsdayTrainSceneReferences.Resolve(biomeTravelController, r => r.BiomeTravelController);
        if (dangerAtmosphereController == null)
            dangerAtmosphereController = DoomsdayTrainSceneReferences.Resolve(dangerAtmosphereController, r => r.DangerAtmosphereController);
        if (trainController == null)
            trainController = DoomsdayTrainSceneReferences.Resolve(trainController, r => r.TrainController);
    }

    private void EnsureDefaultProfiles()
    {
        if (profiles != null && profiles.Length > 0)
            return;

        profiles = new[]
        {
            new BiomeProfile { biome = GroundBiome.Grass },
            new BiomeProfile { biome = GroundBiome.Snow, frostLensIntensity = 1f },
            new BiomeProfile { biome = GroundBiome.Break, enableDangerPostFx = true }
        };
    }
}
