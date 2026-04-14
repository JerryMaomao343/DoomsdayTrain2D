using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(500)]
[DisallowMultipleComponent]
public sealed class TrainObservationAudioSystem : MonoBehaviour
{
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

    private readonly List<TrackedSource> trackedSources = new List<TrackedSource>();
    private float nextRefreshTime;

    private sealed class TrackedSource
    {
        public AudioSource Source;
        public AudioLowPassFilter LowPassFilter;
        public TrainInteriorAudioEmitter InteriorEmitter;
        public float LastAppliedMultiplier = 1f;
        public float LastOutputVolume;
        public float LastKnownBaseVolume = 1f;
    }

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

            float targetMultiplier;
            float targetCutoff;

            if (tracked.InteriorEmitter != null)
            {
                targetMultiplier = isFocusedInterior
                    ? tracked.InteriorEmitter.FocusedVolumeMultiplier
                    : tracked.InteriorEmitter.MuffledVolumeMultiplier;

                targetCutoff = isFocusedInterior
                    ? tracked.InteriorEmitter.FocusedLowPassCutoff
                    : tracked.InteriorEmitter.MuffledLowPassCutoff;
            }
            else
            {
                targetMultiplier = isObserving ? observedExteriorVolumeMultiplier : 1f;
                targetCutoff = isObserving ? observedExteriorLowPassCutoff : defaultExteriorLowPassCutoff;
            }

            float rawBaseVolume = ResolveBaseVolume(tracked);
            tracked.LastAppliedMultiplier = Mathf.MoveTowards(
                tracked.LastAppliedMultiplier,
                targetMultiplier,
                volumeLerpSpeed * deltaTime);

            tracked.Source.volume = rawBaseVolume * tracked.LastAppliedMultiplier;
            tracked.LastOutputVolume = tracked.Source.volume;

            AudioLowPassFilter lowPass = GetOrCreateLowPassFilter(tracked);
            lowPass.enabled = true;
            lowPass.cutoffFrequency = Mathf.MoveTowards(
                lowPass.cutoffFrequency,
                targetCutoff,
                lowPassLerpSpeed * deltaTime);
            lowPass.lowpassResonanceQ = 1f;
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

        AudioSource[] sources = FindObjectsOfType<AudioSource>(true);
        for (int i = 0; i < sources.Length; i++)
        {
            TryTrackSource(sources[i]);
        }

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
    }

    private bool IsTrainRelatedSource(AudioSource source)
    {
        if (trainController == null || source == null)
            return false;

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

        trackedSources.Add(new TrackedSource
        {
            Source = source,
            InteriorEmitter = source.GetComponentInParent<TrainInteriorAudioEmitter>(),
            LowPassFilter = source.GetComponent<AudioLowPassFilter>(),
            LastOutputVolume = source.volume,
            LastKnownBaseVolume = source.volume,
        });
    }

    private float ResolveBaseVolume(TrackedSource tracked)
    {
        if (tracked.InteriorEmitter != null)
        {
            tracked.LastKnownBaseVolume = tracked.InteriorEmitter.BaseVolume;
            return tracked.LastKnownBaseVolume;
        }

        float currentVolume = tracked.Source.volume;
        if (Mathf.Abs(currentVolume - tracked.LastOutputVolume) < 0.0001f &&
            tracked.LastAppliedMultiplier > 0.0001f)
        {
            tracked.LastKnownBaseVolume = currentVolume / tracked.LastAppliedMultiplier;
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
}
