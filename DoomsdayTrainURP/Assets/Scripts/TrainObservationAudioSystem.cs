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

    [Header("Exterior While Observing")]
    [SerializeField] private float observedExteriorVolumeMultiplier = 0.22f;
    [SerializeField] private float observedExteriorLowPassCutoff = 1100f;
    [SerializeField] private float defaultExteriorLowPassCutoff = 22000f;

    [Header("Inspector Audio Map")]
    [SerializeField] private List<AudioSourceSetting> audioSourceSettings = new List<AudioSourceSetting>();

    private readonly List<TrackedSource> trackedSources = new List<TrackedSource>();
    private float nextRefreshTime;

    private sealed class TrackedSource
    {
        public AudioSource Source;
        public AudioLowPassFilter LowPassFilter;
        public TrainInteriorAudioEmitter InteriorEmitter;
        public TrainObservationExteriorAudioEmitter ExteriorEmitter;
        public AudioSourceSetting Setting;
        public float LastAppliedObservationMultiplier = 1f;
        public float LastOutputVolume;
        public float LastKnownBaseVolume = 1f;
    }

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

        CacheReferences();
        ClampSettingValues();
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
                trackedSources.RemoveAt(i);
                continue;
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

            float rawBaseVolume = ResolveBaseVolume(tracked);
            tracked.LastAppliedObservationMultiplier = Mathf.MoveTowards(
                tracked.LastAppliedObservationMultiplier,
                targetObservationMultiplier,
                volumeLerpSpeed * deltaTime);

            float effectiveVolume = rawBaseVolume *
                                    tracked.LastAppliedObservationMultiplier *
                                    GetInspectorMultiplier(tracked.Setting);

            tracked.Source.volume = effectiveVolume;
            tracked.LastOutputVolume = effectiveVolume;

            AudioLowPassFilter lowPass = GetOrCreateLowPassFilter(tracked);
            lowPass.enabled = true;
            lowPass.cutoffFrequency = Mathf.MoveTowards(
                lowPass.cutoffFrequency,
                targetCutoff,
                lowPassLerpSpeed * deltaTime);
            lowPass.lowpassResonanceQ = 1f;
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
            ApplyImmediateObservationState(tracked);
            break;
        }
    }

    private void CacheReferences()
    {
        if (trainController == null)
            trainController = GetComponent<TrainController>();

        if (trainController == null)
            trainController = FindObjectOfType<TrainController>();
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
            Setting = setting,
            LastOutputVolume = source.volume,
            LastKnownBaseVolume = source.volume,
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

    private float ResolveBaseVolume(TrackedSource tracked)
    {
        if (tracked.InteriorEmitter != null)
        {
            tracked.LastKnownBaseVolume = tracked.InteriorEmitter.BaseVolume;
            return tracked.LastKnownBaseVolume;
        }

        if (tracked.ExteriorEmitter != null)
        {
            tracked.LastKnownBaseVolume = tracked.ExteriorEmitter.BaseVolume;
            return tracked.LastKnownBaseVolume;
        }

        float currentVolume = tracked.Source.volume;
        float denominator = tracked.LastAppliedObservationMultiplier * GetInspectorMultiplier(tracked.Setting);
        if (denominator <= 0.0001f)
            return tracked.LastKnownBaseVolume;

        if (Mathf.Abs(currentVolume - tracked.LastOutputVolume) < 0.0001f)
        {
            tracked.LastKnownBaseVolume = currentVolume / denominator;
        }
        else
        {
            tracked.LastKnownBaseVolume = currentVolume;
        }

        return tracked.LastKnownBaseVolume;
    }

    private AudioLowPassFilter GetOrCreateLowPassFilter(TrackedSource tracked)
    {
        if (tracked.LowPassFilter != null)
            return tracked.LowPassFilter;

        tracked.LowPassFilter = tracked.Source.GetComponent<AudioLowPassFilter>();
        if (tracked.LowPassFilter == null)
            tracked.LowPassFilter = tracked.Source.gameObject.AddComponent<AudioLowPassFilter>();

        tracked.LowPassFilter.cutoffFrequency = defaultExteriorLowPassCutoff;
        return tracked.LowPassFilter;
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
        float effectiveVolume = tracked.LastKnownBaseVolume *
                                targetObservationMultiplier *
                                GetInspectorMultiplier(tracked.Setting);
        tracked.Source.volume = effectiveVolume;
        tracked.LastOutputVolume = effectiveVolume;

        AudioLowPassFilter lowPass = GetOrCreateLowPassFilter(tracked);
        lowPass.enabled = true;
        lowPass.cutoffFrequency = targetCutoff;
        lowPass.lowpassResonanceQ = 1f;
    }

    private float GetInspectorMultiplier(AudioSourceSetting setting)
    {
        return setting != null ? Mathf.Clamp(setting.VolumeMultiplier, 0.1f, 10f) : 1f;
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
