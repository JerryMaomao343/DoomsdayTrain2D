using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

#if UNITY_EDITOR
using UnityEditor;
#endif

[DisallowMultipleComponent]
public sealed class DangerAtmosphereController : MonoBehaviour
{
    [Header("Scene References")]
    [SerializeField] private Volume globalVolume;
    [SerializeField] private RedVolumeLightFlicker[] redVolumeLights;

    [Header("Post FX")]
    [SerializeField] private float effectBlendSpeed = 2.2f;
    [SerializeField] private float activeReferenceRefreshInterval = 0.2f;

    [Header("Audio")]
    [SerializeField] private AudioClip enterDarkSpaceClip;
    [SerializeField] private AudioClip horrorEnvironmentClip;
    [SerializeField] private AudioSource enterDarkSpaceSource;
    [SerializeField] private AudioSource horrorEnvironmentSource;
    [SerializeField] private TrainObservationVolumeProxy horrorEnvironmentVolumeProxy;
    [SerializeField] private float enterDarkSpaceVolume = 1f;
    [SerializeField] private float horrorEnvironmentVolume = 1f;
    [SerializeField] private float horrorEnvironmentFadeDuration = 0.9f;

    private readonly HashSet<string> activeSources = new HashSet<string>();

    private ChromaticAberration chromaticAberration;
    private ShadowsMidtonesHighlights shadowsMidtonesHighlights;
    private Tween horrorEnvironmentFadeTween;
    private Color baseShadows;
    private Color baseMidtones;
    private Color baseHighlights;
    private float baseChromaticIntensity;
    private float atmosphereBlend;
    private float nextReferenceRefreshTime;
    private bool isInitialized;

    public bool IsActive => activeSources.Count > 0;

    private void Reset()
    {
        AutoResolveReferences();
    }

    private void OnValidate()
    {
        effectBlendSpeed = Mathf.Max(0.01f, effectBlendSpeed);
        activeReferenceRefreshInterval = Mathf.Max(0.01f, activeReferenceRefreshInterval);
        enterDarkSpaceVolume = Mathf.Max(0f, enterDarkSpaceVolume);
        horrorEnvironmentVolume = Mathf.Max(0f, horrorEnvironmentVolume);
        horrorEnvironmentFadeDuration = Mathf.Max(0.01f, horrorEnvironmentFadeDuration);
        AutoResolveReferences();
#if UNITY_EDITOR
        AssignDefaultAudioClipsIfMissing();
#endif
    }

    private void Awake()
    {
        EnsureInitialized();
    }

    private void Update()
    {
        EnsureInitialized();

        if (IsActive && Time.unscaledTime >= nextReferenceRefreshTime)
        {
            nextReferenceRefreshTime = Time.unscaledTime + activeReferenceRefreshInterval;
            AutoResolveReferences();
            BroadcastAtmosphereState(true);
        }

        float targetBlend = IsActive ? 1f : 0f;
        atmosphereBlend = Mathf.MoveTowards(atmosphereBlend, targetBlend, effectBlendSpeed * Time.unscaledDeltaTime);
        ApplyPostFx(atmosphereBlend);
    }

    private void OnDisable()
    {
        activeSources.Clear();
        horrorEnvironmentFadeTween?.Kill();
        BroadcastAtmosphereState(false);
        SetHorrorEnvironmentImmediate(0f, false);
        atmosphereBlend = 0f;
        ApplyPostFx(0f);
    }

    public void PlayPrompt()
    {
        EnsureInitialized();

        if (enterDarkSpaceSource != null && enterDarkSpaceClip != null)
            enterDarkSpaceSource.PlayOneShot(enterDarkSpaceClip, enterDarkSpaceVolume);
    }

    public void SetSourceActive(string sourceId, bool active)
    {
        if (string.IsNullOrWhiteSpace(sourceId))
            return;

        EnsureInitialized();

        bool wasActive = IsActive;
        bool changed = active ? activeSources.Add(sourceId) : activeSources.Remove(sourceId);
        if (!changed)
            return;

        bool isActiveNow = IsActive;
        if (wasActive == isActiveNow)
            return;

        RefreshAtmosphereState(isActiveNow);
    }

    private void EnsureInitialized()
    {
        if (isInitialized)
            return;

        AutoResolveReferences();
        CacheVolumeOverrides();
        EnsureAudioSources();
        atmosphereBlend = 0f;
        ApplyPostFx(0f);
        BroadcastAtmosphereState(false);
        SetHorrorEnvironmentImmediate(0f, false);
        isInitialized = true;
    }

    private void RefreshAtmosphereState(bool active)
    {
        AutoResolveReferences();
        BroadcastAtmosphereState(active);

        if (active)
        {
            nextReferenceRefreshTime = 0f;
            PlayHorrorEnvironmentLoop();
        }
        else
            FadeOutHorrorEnvironment();
    }

    private void EnsureAudioSources()
    {
        EnsureEnterDarkSpaceSource();
        EnsureHorrorEnvironmentSource();
    }

    private void EnsureEnterDarkSpaceSource()
    {
        if (enterDarkSpaceSource == null)
        {
            Transform existing = transform.Find("EnterDarkSpaceAudio");
            if (existing != null)
                enterDarkSpaceSource = existing.GetComponent<AudioSource>();
        }

        if (enterDarkSpaceSource == null)
        {
            GameObject audioObject = new GameObject("EnterDarkSpaceAudio");
            audioObject.transform.SetParent(transform, false);
            enterDarkSpaceSource = audioObject.AddComponent<AudioSource>();
        }

        ConfigurePromptSource(enterDarkSpaceSource, enterDarkSpaceClip, enterDarkSpaceVolume);
    }

    private void EnsureHorrorEnvironmentSource()
    {
        if (horrorEnvironmentSource == null)
        {
            Transform existing = FindHorrorEnvironmentTransform();
            if (existing != null)
                horrorEnvironmentSource = existing.GetComponent<AudioSource>();
        }

        if (horrorEnvironmentSource == null)
        {
            GameObject audioObject = new GameObject("HorrorEnvironmentAudio");
            Transform parent = ResolveHorrorEnvironmentParent();
            audioObject.transform.SetParent(parent, false);
            horrorEnvironmentSource = audioObject.AddComponent<AudioSource>();
        }

        ConfigureLoopingSource(horrorEnvironmentSource, horrorEnvironmentClip, horrorEnvironmentVolume);
        if (horrorEnvironmentVolumeProxy == null)
            horrorEnvironmentVolumeProxy = horrorEnvironmentSource.GetComponent<TrainObservationVolumeProxy>();

        TrainObservationExteriorAudioEmitter exteriorEmitter =
            horrorEnvironmentSource.GetComponent<TrainObservationExteriorAudioEmitter>();
        if (exteriorEmitter == null)
            exteriorEmitter = horrorEnvironmentSource.gameObject.AddComponent<TrainObservationExteriorAudioEmitter>();

        exteriorEmitter.Configure(horrorEnvironmentVolume, 0.1f, 900f);
    }

    private Transform FindHorrorEnvironmentTransform()
    {
        Transform parent = ResolveHorrorEnvironmentParent();
        return parent != null ? parent.Find("HorrorEnvironmentAudio") : null;
    }

    private Transform ResolveHorrorEnvironmentParent()
    {
        TrainController trainController = TrainController.Instance;
        if (trainController != null)
            return trainController.transform;

        return transform;
    }

    private void ConfigurePromptSource(AudioSource source, AudioClip clip, float volume)
    {
        if (source == null)
            return;

        source.playOnAwake = false;
        source.loop = false;
        source.clip = clip;
        float observationMultiplier = 1f;
        if (source == horrorEnvironmentSource && horrorEnvironmentVolumeProxy != null)
            observationMultiplier = horrorEnvironmentVolumeProxy.ObservationMultiplier;

        source.volume = Mathf.Max(0f, volume) * observationMultiplier;
        source.spatialBlend = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1f;
        source.maxDistance = 1f;
        source.dopplerLevel = 0f;
    }

    private void ConfigureLoopingSource(AudioSource source, AudioClip clip, float volume)
    {
        if (source == null)
            return;

        source.playOnAwake = false;
        source.loop = true;
        source.clip = clip;
        source.volume = Mathf.Max(0f, volume);
        source.spatialBlend = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1f;
        source.maxDistance = 1f;
        source.dopplerLevel = 0f;
    }

    private void PlayHorrorEnvironmentLoop()
    {
        EnsureAudioSources();

        if (horrorEnvironmentSource == null || horrorEnvironmentClip == null)
            return;

        horrorEnvironmentSource.clip = horrorEnvironmentClip;
        if (!horrorEnvironmentSource.isPlaying)
            horrorEnvironmentSource.Play();

        horrorEnvironmentFadeTween?.Kill();
        horrorEnvironmentSource.volume = 0f;
        horrorEnvironmentFadeTween = horrorEnvironmentSource
            .DOFade(horrorEnvironmentVolume * GetHorrorObservationMultiplier(), horrorEnvironmentFadeDuration)
            .SetUpdate(true);
    }

    private void FadeOutHorrorEnvironment()
    {
        if (horrorEnvironmentSource == null)
            return;

        horrorEnvironmentFadeTween?.Kill();
        horrorEnvironmentFadeTween = horrorEnvironmentSource
            .DOFade(0f, horrorEnvironmentFadeDuration)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                if (horrorEnvironmentSource != null)
                    horrorEnvironmentSource.Stop();
            });
    }

    private void SetHorrorEnvironmentImmediate(float volume, bool play)
    {
        if (horrorEnvironmentSource == null)
            return;

        horrorEnvironmentSource.volume = Mathf.Max(0f, volume) * GetHorrorObservationMultiplier();
        if (play)
        {
            if (!horrorEnvironmentSource.isPlaying && horrorEnvironmentClip != null)
                horrorEnvironmentSource.Play();
        }
        else if (horrorEnvironmentSource.isPlaying)
        {
            horrorEnvironmentSource.Stop();
        }
    }

    private float GetHorrorObservationMultiplier()
    {
        return horrorEnvironmentVolumeProxy != null ? horrorEnvironmentVolumeProxy.ObservationMultiplier : 1f;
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

    private void BroadcastAtmosphereState(bool active)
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

#if UNITY_EDITOR
    private void AssignDefaultAudioClipsIfMissing()
    {
        if (enterDarkSpaceClip == null)
            enterDarkSpaceClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/EnterDarkSpace.mp3");

        if (horrorEnvironmentClip == null)
            horrorEnvironmentClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/HorrorEnvironmentSound.mp3");
    }
#endif
}
