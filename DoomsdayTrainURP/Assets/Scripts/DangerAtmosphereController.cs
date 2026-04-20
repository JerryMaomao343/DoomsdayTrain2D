using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DisallowMultipleComponent]
public sealed class DangerAtmosphereController : MonoBehaviour
{
    [Header("Scene References")]
    [SerializeField] private Volume globalVolume;

    [Header("Post FX")]
    [SerializeField] private float effectBlendSpeed = 2.2f;

    [Header("Audio")]
    [SerializeField] private AudioSource enterPromptSource;
    [SerializeField] private AudioSource ambientSource;
    [SerializeField] private TrainObservationVolumeProxy ambientVolumeProxy;
    [SerializeField] private float promptVolume = 1f;
    [SerializeField] private float ambientVolume = 1f;
    [SerializeField] private float ambientFadeDuration = 0.9f;

    private readonly HashSet<string> activePostFxSources = new HashSet<string>();
    private readonly Dictionary<string, AudioClip> ambientSourceClips = new Dictionary<string, AudioClip>();
    private string currentAmbientSourceId;

    private ChromaticAberration chromaticAberration;
    private ShadowsMidtonesHighlights shadowsMidtonesHighlights;
    private Tween ambientFadeTween;
    private Color baseShadows;
    private Color baseMidtones;
    private Color baseHighlights;
    private float baseChromaticIntensity;
    private float atmosphereBlend;
    private bool isInitialized;

    public bool IsPostFxActive => activePostFxSources.Count > 0;

    private void Reset()
    {
        AutoResolveReferences();
    }

    private void OnValidate()
    {
        effectBlendSpeed = Mathf.Max(0.01f, effectBlendSpeed);
        promptVolume = Mathf.Max(0f, promptVolume);
        ambientVolume = Mathf.Max(0f, ambientVolume);
        ambientFadeDuration = Mathf.Max(0.01f, ambientFadeDuration);
        AutoResolveReferences();
    }

    private void Awake()
    {
        EnsureInitialized();
    }

    private void Update()
    {
        EnsureInitialized();

        float targetBlend = IsPostFxActive ? 1f : 0f;
        atmosphereBlend = Mathf.MoveTowards(atmosphereBlend, targetBlend, effectBlendSpeed * Time.unscaledDeltaTime);
        ApplyPostFx(atmosphereBlend);
    }

    private void OnDisable()
    {
        activePostFxSources.Clear();
        ambientSourceClips.Clear();
        currentAmbientSourceId = null;
        ambientFadeTween?.Kill();
        StopAmbientImmediate();
        atmosphereBlend = 0f;
        ApplyPostFx(0f);
    }

    public void PlayPrompt(AudioClip clip)
    {
        if (clip == null)
            return;

        EnsureInitialized();

        if (enterPromptSource != null)
            enterPromptSource.PlayOneShot(clip, promptVolume);
    }

    public void SetAmbientClip(string sourceId, AudioClip clip)
    {
        if (string.IsNullOrWhiteSpace(sourceId))
            return;

        EnsureInitialized();

        if (clip == null)
            ambientSourceClips.Remove(sourceId);
        else
            ambientSourceClips[sourceId] = clip;

        ResolveCurrentAmbient(sourceId, clip);
    }

    public void SetPostFxActive(string sourceId, bool active)
    {
        if (string.IsNullOrWhiteSpace(sourceId))
            return;

        EnsureInitialized();

        if (active)
            activePostFxSources.Add(sourceId);
        else
            activePostFxSources.Remove(sourceId);
    }

    private void ResolveCurrentAmbient(string changedSourceId, AudioClip changedClip)
    {
        // Prefer the most recently set clip: the one being turned on wins;
        // when cleared, fall back to any other active ambient, or stop.
        if (changedClip != null)
        {
            currentAmbientSourceId = changedSourceId;
            PlayAmbient(changedClip);
            return;
        }

        if (changedSourceId == currentAmbientSourceId)
        {
            AudioClip fallback = null;
            string fallbackId = null;
            foreach (KeyValuePair<string, AudioClip> entry in ambientSourceClips)
            {
                fallback = entry.Value;
                fallbackId = entry.Key;
                break;
            }
            currentAmbientSourceId = fallbackId;
            if (fallback != null)
                PlayAmbient(fallback);
            else
                FadeOutAmbient();
        }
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
        StopAmbientImmediate();
        isInitialized = true;
    }

    private void EnsureAudioSources()
    {
        EnsureEnterPromptSource();
        EnsureAmbientSource();
    }

    private void EnsureEnterPromptSource()
    {
        if (enterPromptSource == null)
        {
            Transform existing = transform.Find("BiomePromptAudio") ?? transform.Find("EnterDarkSpaceAudio");
            if (existing != null)
                enterPromptSource = existing.GetComponent<AudioSource>();
        }

        if (enterPromptSource == null)
        {
            GameObject audioObject = new GameObject("BiomePromptAudio");
            audioObject.transform.SetParent(transform, false);
            enterPromptSource = audioObject.AddComponent<AudioSource>();
        }

        ConfigurePromptSource(enterPromptSource, promptVolume);
    }

    private void EnsureAmbientSource()
    {
        if (ambientSource == null)
        {
            Transform existing = FindAmbientTransform();
            if (existing != null)
                ambientSource = existing.GetComponent<AudioSource>();
        }

        if (ambientSource == null)
        {
            GameObject audioObject = new GameObject("BiomeAmbientAudio");
            Transform parent = ResolveAmbientParent();
            audioObject.transform.SetParent(parent, false);
            ambientSource = audioObject.AddComponent<AudioSource>();
        }

        ConfigureLoopingSource(ambientSource, ambientVolume);
        if (ambientVolumeProxy == null)
            ambientVolumeProxy = ambientSource.GetComponent<TrainObservationVolumeProxy>();

        TrainObservationExteriorAudioEmitter exteriorEmitter =
            ambientSource.GetComponent<TrainObservationExteriorAudioEmitter>();
        if (exteriorEmitter == null)
            exteriorEmitter = ambientSource.gameObject.AddComponent<TrainObservationExteriorAudioEmitter>();

        exteriorEmitter.Configure(ambientVolume, 0.1f, 900f);
    }

    private Transform FindAmbientTransform()
    {
        Transform parent = ResolveAmbientParent();
        if (parent == null)
            return null;

        Transform found = parent.Find("BiomeAmbientAudio");
        if (found == null)
            found = parent.Find("HorrorEnvironmentAudio");
        return found;
    }

    private Transform ResolveAmbientParent()
    {
        TrainController trainController = TrainController.Instance;
        if (trainController != null)
            return trainController.transform;

        return transform;
    }

    private void ConfigurePromptSource(AudioSource source, float volume)
    {
        if (source == null)
            return;

        source.playOnAwake = false;
        source.loop = false;
        source.volume = Mathf.Max(0f, volume);
        source.spatialBlend = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1f;
        source.maxDistance = 1f;
        source.dopplerLevel = 0f;
    }

    private void ConfigureLoopingSource(AudioSource source, float volume)
    {
        if (source == null)
            return;

        source.playOnAwake = false;
        source.loop = true;
        source.volume = Mathf.Max(0f, volume);
        source.spatialBlend = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1f;
        source.maxDistance = 1f;
        source.dopplerLevel = 0f;
    }

    private void PlayAmbient(AudioClip clip)
    {
        EnsureAudioSources();

        if (ambientSource == null || clip == null)
            return;

        ambientFadeTween?.Kill();

        if (ambientSource.clip != clip)
        {
            ambientSource.Stop();
            ambientSource.clip = clip;
        }

        if (!ambientSource.isPlaying)
            ambientSource.Play();

        ambientSource.volume = 0f;
        ambientFadeTween = ambientSource
            .DOFade(ambientVolume * GetAmbientObservationMultiplier(), ambientFadeDuration)
            .SetUpdate(true);
    }

    private void FadeOutAmbient()
    {
        if (ambientSource == null)
            return;

        ambientFadeTween?.Kill();
        ambientFadeTween = ambientSource
            .DOFade(0f, ambientFadeDuration)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                if (ambientSource != null)
                    ambientSource.Stop();
            });
    }

    private void StopAmbientImmediate()
    {
        if (ambientSource == null)
            return;

        ambientSource.volume = 0f;
        if (ambientSource.isPlaying)
            ambientSource.Stop();
    }

    private float GetAmbientObservationMultiplier()
    {
        return ambientVolumeProxy != null ? ambientVolumeProxy.ObservationMultiplier : 1f;
    }

    private void AutoResolveReferences()
    {
        if (globalVolume == null)
            globalVolume = FindVolumeByName("GlobalVolum");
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
