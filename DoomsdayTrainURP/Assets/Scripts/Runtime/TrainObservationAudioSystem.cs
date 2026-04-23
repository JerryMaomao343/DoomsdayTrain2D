using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(500)]
[DisallowMultipleComponent]
public sealed class TrainObservationAudioSystem : MonoBehaviour
{
    [Serializable]
    public sealed class AudioSourceSetting
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private string category;
        [SerializeField] private string path;
        [SerializeField] private AudioSource source;
        [SerializeField, Range(0.1f, 10f)] private float volumeMultiplier = 1f;

        public string Id => id;
        public string DisplayName => displayName;
        public string Category => category;
        public string Path => path;
        public AudioSource Source => source;
        public float VolumeMultiplier
        {
            get => volumeMultiplier;
            set => volumeMultiplier = Mathf.Clamp(value, 0.1f, 10f);
        }

        public void UpdateMetadata(AudioSource audioSource, string audioId, string label, string audioCategory, string audioPath)
        {
            source = audioSource;
            id = audioId;
            displayName = label;
            category = audioCategory;
            path = audioPath;
        }
    }

    [Header("References")]
    [SerializeField] private TrainController trainController;

    [Header("Refresh")]
    [SerializeField] private float sourceRefreshInterval = 0.75f;

    [Header("Transition")]
    [SerializeField] private float volumeLerpSpeed = 4.5f;
    [SerializeField] private float lowPassLerpSpeed = 12000f;
    [SerializeField] private bool disableLowPassOnWebGL = true;
    [SerializeField, Range(1000, 24000)] private int webMuffledSampleRate = 9000;
    [SerializeField, Range(0.01f, 0.99f)] private float webMuffledLowPassStrength = 0.24f;

    [Header("Exterior While Observing")]
    [SerializeField] private float observedExteriorVolumeMultiplier = 0.1f;
    [SerializeField] private float observedExteriorLowPassCutoff = 1100f;
    [SerializeField] private float defaultExteriorLowPassCutoff = 22000f;

    [Header("Inspector Audio Map")]
    [SerializeField] private List<AudioSourceSetting> audioSourceSettings = new List<AudioSourceSetting>();

    private readonly List<TrackedSource> trackedSources = new List<TrackedSource>();
    private float nextRefreshTime;

    private sealed class TrackedSource
    {
        public AudioSource Source;
        public AudioSource CompanionSource;
        public AudioLowPassFilter LowPassFilter;
        public TrainObservationVolumeProxy VolumeProxy;
        public TrainInteriorAudioEmitter InteriorEmitter;
        public TrainObservationExteriorAudioEmitter ExteriorEmitter;
        public AudioSourceSetting Setting;
        public float LastAppliedObservationMultiplier = 1f;
        public float LastOutputVolume;
        public float LastKnownBaseVolume = 1f;
        public float LastDryVolume = 1f;
        public bool CompanionReady;
    }

    private readonly Dictionary<AudioClip, AudioClip> webMuffledClipCache = new Dictionary<AudioClip, AudioClip>();

    public IReadOnlyList<AudioSourceSetting> AudioSettings => audioSourceSettings;

    private void Reset()
    {
        CacheReferences();
    }

    private void OnValidate()
    {
        sourceRefreshInterval = Mathf.Max(0.1f, sourceRefreshInterval);
        volumeLerpSpeed = Mathf.Max(0.01f, volumeLerpSpeed);
        lowPassLerpSpeed = Mathf.Max(1f, lowPassLerpSpeed);
        observedExteriorVolumeMultiplier = Mathf.Clamp01(observedExteriorVolumeMultiplier);
        observedExteriorLowPassCutoff = Mathf.Max(10f, observedExteriorLowPassCutoff);
        defaultExteriorLowPassCutoff = Mathf.Max(observedExteriorLowPassCutoff, defaultExteriorLowPassCutoff);

        ClampSettingValues();

        if (Application.isPlaying)
            CacheReferences();
    }

    private void Awake()
    {
        CacheReferences();
        RefreshTrackedSources(true);
    }

    private void OnEnable()
    {
        RefreshTrackedSources(true);
    }

    private void LateUpdate()
    {
        if (trainController == null)
            return;

        if (Time.unscaledTime >= nextRefreshTime)
            RefreshTrackedSources(false);

        bool isObserving = trainController.IsObserving;
        Transform focusedCar = trainController.CurrentCarRoot;
        float deltaTime = Time.unscaledDeltaTime;

        for (int i = trackedSources.Count - 1; i >= 0; i--)
        {
            TrackedSource tracked = trackedSources[i];
            if (tracked.Source == null)
            {
                CleanupCompanionSource(tracked);
                trackedSources.RemoveAt(i);
                continue;
            }

            if (tracked.CompanionSource != null && tracked.Source.clip != null)
            {
                AudioClip targetCompanionClip = GetOrCreateWebMuffledClip(tracked.Source.clip);
                if (tracked.CompanionSource.clip != targetCompanionClip)
                {
                    bool wasPlaying = tracked.CompanionSource.isPlaying;
                    tracked.CompanionSource.Stop();
                    tracked.CompanionSource.clip = targetCompanionClip;
                    tracked.CompanionReady = targetCompanionClip != null;
                    if (wasPlaying && tracked.CompanionReady)
                        tracked.CompanionSource.Play();
                }
            }

            bool isFocusedInterior = isObserving &&
                                     tracked.InteriorEmitter != null &&
                                     tracked.InteriorEmitter.OwnerCarRoot == focusedCar;

            float targetObservationMultiplier;
            float targetCutoff;

            if (tracked.InteriorEmitter != null)
            {
                targetObservationMultiplier = isFocusedInterior
                    ? tracked.InteriorEmitter.FocusedVolumeMultiplier
                    : tracked.InteriorEmitter.MuffledVolumeMultiplier;

                targetCutoff = isFocusedInterior
                    ? tracked.InteriorEmitter.FocusedLowPassCutoff
                    : tracked.InteriorEmitter.MuffledLowPassCutoff;
            }
            else if (tracked.ExteriorEmitter != null)
            {
                targetObservationMultiplier = isObserving
                    ? tracked.ExteriorEmitter.ObservedVolumeMultiplier
                    : 1f;
                targetCutoff = isObserving
                    ? tracked.ExteriorEmitter.ObservedLowPassCutoff
                    : defaultExteriorLowPassCutoff;
            }
            else
            {
                targetObservationMultiplier = isObserving ? observedExteriorVolumeMultiplier : 1f;
                targetCutoff = isObserving ? observedExteriorLowPassCutoff : defaultExteriorLowPassCutoff;
            }

            tracked.LastAppliedObservationMultiplier = Mathf.MoveTowards(
                tracked.LastAppliedObservationMultiplier,
                targetObservationMultiplier,
                volumeLerpSpeed * deltaTime);

            float dryVolume = ResolveDryVolume(tracked);
            tracked.LastDryVolume = dryVolume;
            ApplyRuntimeVolume(tracked, dryVolume);

            if (CanUseLowPassFilter())
            {
                AudioLowPassFilter lowPass = GetOrCreateLowPassFilter(tracked);
                if (lowPass != null)
                {
                    lowPass.enabled = true;
                    lowPass.cutoffFrequency = Mathf.MoveTowards(
                        lowPass.cutoffFrequency,
                        targetCutoff,
                        lowPassLerpSpeed * deltaTime);
                    lowPass.lowpassResonanceQ = 1f;
                }
            }
            else if (tracked.LowPassFilter != null)
            {
                tracked.LowPassFilter.enabled = false;
            }
        }
    }

    public void RefreshAudioSourceSettings()
    {
        RefreshTrackedSources(true);
    }

    public void ResetAllAudioSourceMultipliers()
    {
        for (int i = 0; i < audioSourceSettings.Count; i++)
            audioSourceSettings[i].VolumeMultiplier = 1f;
    }

    public void RegisterRuntimeExteriorSource(
        AudioSource source,
        float baseVolume,
        float observedVolumeMultiplier = 0f,
        float observedLowPassCutoff = 900f)
    {
        if (source == null)
            return;

        TrainObservationExteriorAudioEmitter exteriorEmitter =
            source.GetComponent<TrainObservationExteriorAudioEmitter>();
        if (exteriorEmitter == null)
            exteriorEmitter = source.gameObject.AddComponent<TrainObservationExteriorAudioEmitter>();

        exteriorEmitter.Configure(baseVolume, observedVolumeMultiplier, observedLowPassCutoff);

        TryTrackSource(source);

        for (int i = 0; i < trackedSources.Count; i++)
        {
            TrackedSource tracked = trackedSources[i];
            if (tracked.Source != source)
                continue;

            tracked.ExteriorEmitter = exteriorEmitter;
            tracked.Setting = GetOrCreateSetting(source);
            tracked.LastKnownBaseVolume = exteriorEmitter.BaseVolume;
            tracked.VolumeProxy = GetOrCreateVolumeProxy(source);
            ApplyImmediateObservationState(tracked);
            break;
        }
    }

    private void CacheReferences()
    {
        if (trainController == null)
            trainController = GetComponent<TrainController>();

        if (trainController == null)
            trainController = TrainController.Instance;
    }

    private void RefreshTrackedSources(bool force)
    {
        if (!force && Time.unscaledTime < nextRefreshTime)
            return;

        nextRefreshTime = Time.unscaledTime + sourceRefreshInterval;

        trackedSources.RemoveAll(tracked => tracked.Source == null);
        audioSourceSettings.RemoveAll(setting => setting == null || setting.Source == null);

        AudioSource[] sources = FindObjectsOfType<AudioSource>(true);
        for (int i = 0; i < sources.Length; i++)
            TryTrackSource(sources[i]);

        TurretAudioPlayer[] turretAudioPlayers = FindObjectsOfType<TurretAudioPlayer>(true);
        for (int i = 0; i < turretAudioPlayers.Length; i++)
        {
            AudioSource[] turretSources = turretAudioPlayers[i].GetComponents<AudioSource>();
            for (int j = 0; j < turretSources.Length; j++)
                TryTrackSource(turretSources[j]);
        }

        TrainInteriorAudioEmitter[] interiorEmitters = FindObjectsOfType<TrainInteriorAudioEmitter>(true);
        for (int i = 0; i < interiorEmitters.Length; i++)
        {
            if (interiorEmitters[i] != null && interiorEmitters[i].Source != null)
                TryTrackSource(interiorEmitters[i].Source);
        }

        ClampSettingValues();
        SortSettings();
    }

    private bool IsTrainRelatedSource(AudioSource source)
    {
        if (trainController == null || source == null)
            return false;

        if (source.GetComponentInParent<TrainObservationExteriorAudioEmitter>() != null)
            return true;

        if (source.transform.IsChildOf(trainController.transform))
            return true;

        if (source.GetComponentInParent<TurretAudioPlayer>() != null)
            return true;

        if (source.GetComponentInParent<TurretBase>() != null)
            return true;

        return source.GetComponentInParent<TrainInteriorAudioEmitter>() != null;
    }

    private void TryTrackSource(AudioSource source)
    {
        if (source == null)
            return;

        if (source.GetComponentInParent<AudioListener>() != null)
            return;

        if (source.GetComponent<TrainObservationCompanionAudioSource>() != null)
            return;

        if (!IsTrainRelatedSource(source))
            return;

        if (trackedSources.Exists(tracked => tracked.Source == source))
            return;

        AudioSourceSetting setting = GetOrCreateSetting(source);
        trackedSources.Add(new TrackedSource
        {
            Source = source,
            InteriorEmitter = source.GetComponentInParent<TrainInteriorAudioEmitter>(),
            ExteriorEmitter = source.GetComponentInParent<TrainObservationExteriorAudioEmitter>(),
            LowPassFilter = source.GetComponent<AudioLowPassFilter>(),
            VolumeProxy = GetOrCreateVolumeProxy(source),
            Setting = setting,
            LastOutputVolume = source.volume,
            LastKnownBaseVolume = source.volume,
            LastDryVolume = source.volume,
            CompanionSource = null,
            CompanionReady = false,
        });
    }

    private AudioSourceSetting GetOrCreateSetting(AudioSource source)
    {
        string id = BuildSourceId(source);
        string displayName = BuildDisplayName(source);
        string category = ResolveCategory(source);
        string path = GetHierarchyPath(source.transform);

        for (int i = 0; i < audioSourceSettings.Count; i++)
        {
            AudioSourceSetting setting = audioSourceSettings[i];
            if (setting == null)
                continue;

            if (setting.Id == id || setting.Source == source)
            {
                setting.UpdateMetadata(source, id, displayName, category, path);
                return setting;
            }
        }

        AudioSourceSetting created = new AudioSourceSetting();
        created.UpdateMetadata(source, id, displayName, category, path);
        audioSourceSettings.Add(created);
        return created;
    }

    private float ResolveDryVolume(TrackedSource tracked)
    {
        float currentVolume = tracked.Source.volume;
        float observationMultiplier = tracked.VolumeProxy != null
            ? Mathf.Max(0.0001f, tracked.VolumeProxy.ObservationMultiplier)
            : Mathf.Max(0.0001f, tracked.LastAppliedObservationMultiplier);
        float denominator = observationMultiplier * GetInspectorMultiplier(tracked.Setting);
        if (denominator <= 0.0001f)
            return tracked.LastDryVolume;

        tracked.LastDryVolume = currentVolume / denominator;
        return tracked.LastDryVolume;
    }

    private static TrainObservationVolumeProxy GetOrCreateVolumeProxy(AudioSource source)
    {
        if (source == null)
            return null;

        TrainObservationVolumeProxy proxy = source.GetComponent<TrainObservationVolumeProxy>();
        if (proxy == null)
            proxy = source.gameObject.AddComponent<TrainObservationVolumeProxy>();

        return proxy;
    }

    private AudioLowPassFilter GetOrCreateLowPassFilter(TrackedSource tracked)
    {
        if (!CanUseLowPassFilter())
            return null;

        if (tracked.LowPassFilter != null)
            return tracked.LowPassFilter;

        tracked.LowPassFilter = tracked.Source.GetComponent<AudioLowPassFilter>();
        if (tracked.LowPassFilter == null)
            tracked.LowPassFilter = tracked.Source.gameObject.AddComponent<AudioLowPassFilter>();

        tracked.LowPassFilter.cutoffFrequency = defaultExteriorLowPassCutoff;
        return tracked.LowPassFilter;
    }

    private bool CanUseLowPassFilter()
    {
        bool isWebGLRuntime =
#if UNITY_WEBGL && !UNITY_EDITOR
            true;
#else
            Application.platform == RuntimePlatform.WebGLPlayer;
#endif

        return !(disableLowPassOnWebGL && isWebGLRuntime);
    }

    private void ApplyImmediateObservationState(TrackedSource tracked)
    {
        if (tracked == null || tracked.Source == null)
            return;

        bool isObserving = trainController != null && trainController.IsObserving;
        float targetObservationMultiplier;
        float targetCutoff;

        if (tracked.ExteriorEmitter != null)
        {
            targetObservationMultiplier = isObserving
                ? tracked.ExteriorEmitter.ObservedVolumeMultiplier
                : 1f;
            targetCutoff = isObserving
                ? tracked.ExteriorEmitter.ObservedLowPassCutoff
                : defaultExteriorLowPassCutoff;
        }
        else
        {
            targetObservationMultiplier = isObserving ? observedExteriorVolumeMultiplier : 1f;
            targetCutoff = isObserving ? observedExteriorLowPassCutoff : defaultExteriorLowPassCutoff;
        }

        tracked.LastAppliedObservationMultiplier = targetObservationMultiplier;
        float dryVolume = ResolveDryVolume(tracked);
        tracked.LastDryVolume = dryVolume;
        ApplyRuntimeVolume(tracked, dryVolume);

        if (CanUseLowPassFilter())
        {
            AudioLowPassFilter lowPass = GetOrCreateLowPassFilter(tracked);
            if (lowPass != null)
            {
                lowPass.enabled = true;
                lowPass.cutoffFrequency = targetCutoff;
                lowPass.lowpassResonanceQ = 1f;
            }
        }
        else if (tracked.LowPassFilter != null)
        {
            tracked.LowPassFilter.enabled = false;
        }
    }

    private float GetInspectorMultiplier(AudioSourceSetting setting)
    {
        return setting != null ? Mathf.Clamp(setting.VolumeMultiplier, 0.1f, 10f) : 1f;
    }

    private void ApplyRuntimeVolume(TrackedSource tracked, float dryVolume)
    {
        if (tracked == null || tracked.Source == null)
            return;

        float inspectorMultiplier = GetInspectorMultiplier(tracked.Setting);
        float observationMultiplier = tracked.LastAppliedObservationMultiplier;

        if (tracked.VolumeProxy != null)
            tracked.VolumeProxy.SetObservationMultiplier(observationMultiplier);

        if (ShouldUseWebCompanionAudio(tracked))
        {
            EnsureCompanionSource(tracked);
            float wetBlend = 1f - tracked.LastAppliedObservationMultiplier;
            tracked.Source.volume = dryVolume * inspectorMultiplier * observationMultiplier;

            if (tracked.CompanionSource != null)
            {
                tracked.CompanionSource.volume = dryVolume * inspectorMultiplier * wetBlend;
                SyncCompanionPlaybackState(tracked);
            }

            tracked.LastOutputVolume = tracked.Source.volume;
            return;
        }

        if (tracked.CompanionSource != null)
        {
            tracked.CompanionSource.volume = 0f;
            if (tracked.CompanionSource.isPlaying && !tracked.Source.isPlaying)
                tracked.CompanionSource.Stop();
        }

        tracked.Source.volume = dryVolume * inspectorMultiplier * observationMultiplier;
        tracked.LastOutputVolume = tracked.Source.volume;
    }

    private bool ShouldUseWebCompanionAudio(TrackedSource tracked)
    {
        return IsWebRuntime() &&
               tracked != null &&
               tracked.Source != null &&
               tracked.LastAppliedObservationMultiplier < 0.999f;
    }

    private void EnsureCompanionSource(TrackedSource tracked)
    {
        if (tracked == null || tracked.Source == null)
            return;

        if (tracked.CompanionSource == null)
        {
            GameObject companionObject = new GameObject(tracked.Source.gameObject.name + "_Muffled");
            companionObject.transform.SetParent(tracked.Source.transform, false);

            TrainObservationCompanionAudioSource marker =
                companionObject.AddComponent<TrainObservationCompanionAudioSource>();
            marker.Bind(tracked.Source);

            tracked.CompanionSource = companionObject.AddComponent<AudioSource>();
            CopySourceSettings(tracked.Source, tracked.CompanionSource);
            tracked.CompanionSource.playOnAwake = false;
            tracked.CompanionSource.loop = tracked.Source.loop;
            tracked.CompanionSource.volume = 0f;
        }

        if (tracked.CompanionReady)
            return;

        tracked.CompanionSource.clip = GetOrCreateWebMuffledClip(tracked.Source.clip);
        tracked.CompanionReady = tracked.CompanionSource.clip != null;
    }

    private AudioClip GetOrCreateWebMuffledClip(AudioClip sourceClip)
    {
        if (sourceClip == null)
            return null;

        if (webMuffledClipCache.TryGetValue(sourceClip, out AudioClip cachedClip))
            return cachedClip;

        int sampleCount = sourceClip.samples * sourceClip.channels;
        if (sampleCount <= 0)
            return null;

        float[] sourceData = new float[sampleCount];
        if (!sourceClip.GetData(sourceData, 0))
            return null;

        int targetChannels = 1;
        int targetFrequency = Mathf.Clamp(webMuffledSampleRate, 1000, sourceClip.frequency);
        float[] monoData = DownmixToMono(sourceData, sourceClip.channels);
        float[] filteredData = ApplySimpleLowPass(monoData, webMuffledLowPassStrength);
        float[] resampledData = ResampleClip(filteredData, sourceClip.frequency, targetFrequency);

        AudioClip muffledClip = AudioClip.Create(
            sourceClip.name + "_WebMuffled",
            resampledData.Length,
            targetChannels,
            targetFrequency,
            false);

        muffledClip.SetData(resampledData, 0);
        webMuffledClipCache[sourceClip] = muffledClip;
        return muffledClip;
    }

    private static float[] DownmixToMono(float[] sourceData, int sourceChannels)
    {
        if (sourceChannels <= 1)
            return sourceData;

        int frameCount = sourceData.Length / sourceChannels;
        float[] monoData = new float[frameCount];
        for (int frame = 0; frame < frameCount; frame++)
        {
            float sum = 0f;
            int offset = frame * sourceChannels;
            for (int channel = 0; channel < sourceChannels; channel++)
                sum += sourceData[offset + channel];

            monoData[frame] = sum / sourceChannels;
        }

        return monoData;
    }

    private static float[] ApplySimpleLowPass(float[] samples, float strength)
    {
        if (samples == null || samples.Length == 0)
            return samples;

        float[] filtered = new float[samples.Length];
        float alpha = Mathf.Clamp01(strength);
        filtered[0] = samples[0];
        for (int i = 1; i < samples.Length; i++)
            filtered[i] = filtered[i - 1] + alpha * (samples[i] - filtered[i - 1]);

        return filtered;
    }

    private static float[] ResampleClip(float[] sourceData, int sourceFrequency, int targetFrequency)
    {
        if (sourceData == null || sourceData.Length == 0 || sourceFrequency <= 0 || targetFrequency <= 0)
            return sourceData;

        if (sourceFrequency == targetFrequency)
            return sourceData;

        int targetLength = Mathf.Max(1, Mathf.RoundToInt(sourceData.Length * (targetFrequency / (float)sourceFrequency)));
        float[] resampled = new float[targetLength];
        float step = (sourceData.Length - 1f) / Mathf.Max(1, targetLength - 1);

        for (int i = 0; i < targetLength; i++)
        {
            float sourceIndex = i * step;
            int indexA = Mathf.FloorToInt(sourceIndex);
            int indexB = Mathf.Min(indexA + 1, sourceData.Length - 1);
            float t = sourceIndex - indexA;
            resampled[i] = Mathf.Lerp(sourceData[indexA], sourceData[indexB], t);
        }

        return resampled;
    }

    private static void CopySourceSettings(AudioSource source, AudioSource target)
    {
        if (source == null || target == null)
            return;

        target.outputAudioMixerGroup = source.outputAudioMixerGroup;
        target.priority = source.priority;
        target.panStereo = source.panStereo;
        target.spatialBlend = source.spatialBlend;
        target.reverbZoneMix = source.reverbZoneMix;
        target.bypassEffects = source.bypassEffects;
        target.bypassListenerEffects = source.bypassListenerEffects;
        target.bypassReverbZones = source.bypassReverbZones;
        target.ignoreListenerPause = source.ignoreListenerPause;
        target.ignoreListenerVolume = source.ignoreListenerVolume;
        target.rolloffMode = source.rolloffMode;
        target.minDistance = source.minDistance;
        target.maxDistance = source.maxDistance;
        target.dopplerLevel = source.dopplerLevel;
        target.spread = source.spread;
        target.velocityUpdateMode = source.velocityUpdateMode;
        target.mute = source.mute;
        target.loop = source.loop;
    }

    private static void SyncCompanionPlaybackState(TrackedSource tracked)
    {
        if (tracked == null || tracked.Source == null || tracked.CompanionSource == null || tracked.CompanionSource.clip == null)
            return;

        if (tracked.Source.isPlaying)
        {
            if (!tracked.CompanionSource.isPlaying)
                tracked.CompanionSource.Play();
        }
        else if (tracked.CompanionSource.isPlaying)
        {
            tracked.CompanionSource.Stop();
        }
    }

    private static void CleanupCompanionSource(TrackedSource tracked)
    {
        if (tracked == null || tracked.CompanionSource == null)
            return;

        if (Application.isPlaying)
            UnityEngine.Object.Destroy(tracked.CompanionSource.gameObject);
        else
            UnityEngine.Object.DestroyImmediate(tracked.CompanionSource.gameObject);

        tracked.CompanionSource = null;
        tracked.CompanionReady = false;
    }

    private static bool IsWebRuntime()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return true;
#else
        return Application.platform == RuntimePlatform.WebGLPlayer;
#endif
    }

    private void ClampSettingValues()
    {
        for (int i = 0; i < audioSourceSettings.Count; i++)
        {
            if (audioSourceSettings[i] != null)
                audioSourceSettings[i].VolumeMultiplier = audioSourceSettings[i].VolumeMultiplier;
        }
    }

    private void SortSettings()
    {
        audioSourceSettings.Sort((left, right) =>
        {
            if (left == null && right == null)
                return 0;
            if (left == null)
                return 1;
            if (right == null)
                return -1;

            int categoryCompare = string.Compare(left.Category, right.Category, StringComparison.Ordinal);
            if (categoryCompare != 0)
                return categoryCompare;

            return string.Compare(left.DisplayName, right.DisplayName, StringComparison.Ordinal);
        });
    }

    private string BuildSourceId(AudioSource source)
    {
        string clipName = source.clip != null ? source.clip.name : "NoClip";
        return GetHierarchyPath(source.transform) + "|AudioSource" + GetSourceIndex(source) + "|" + clipName;
    }

    private string BuildDisplayName(AudioSource source)
    {
        if (source.clip != null)
            return source.clip.name + " @ " + source.gameObject.name + " [" + GetSourceIndex(source) + "]";

        return source.gameObject.name + " AudioSource [" + GetSourceIndex(source) + "]";
    }

    private string ResolveCategory(AudioSource source)
    {
        if (source.GetComponentInParent<TrainInteriorAudioEmitter>() != null)
            return "Interior";

        if (source.GetComponentInParent<TrainObservationExteriorAudioEmitter>() != null)
            return "Exterior";

        if (source.GetComponentInParent<TurretAudioPlayer>() != null || source.GetComponentInParent<TurretBase>() != null)
            return "Weapons";

        return "Train";
    }

    private string GetHierarchyPath(Transform transformRoot)
    {
        List<string> names = new List<string>();
        Transform current = transformRoot;
        while (current != null)
        {
            names.Add(current.name);
            current = current.parent;
        }

        names.Reverse();
        return string.Join("/", names.ToArray());
    }

    private int GetSourceIndex(AudioSource source)
    {
        AudioSource[] sources = source.GetComponents<AudioSource>();
        for (int i = 0; i < sources.Length; i++)
        {
            if (sources[i] == source)
                return i;
        }

        return 0;
    }
}
