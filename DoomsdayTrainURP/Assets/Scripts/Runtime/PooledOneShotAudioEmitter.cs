using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
[RequireComponent(typeof(TrainObservationExteriorAudioEmitter))]
[RequireComponent(typeof(TrainObservationVolumeProxy))]
public sealed class PooledOneShotAudioEmitter : MonoBehaviour, ICombatPoolCallbacks
{
    private const float DefaultObservedVolumeMultiplier = 0.1f;
    private const float DefaultObservedLowPassCutoff = 900f;

    private static GameObject runtimeTemplate;

    [SerializeField] private AudioSource audioSource;
    [SerializeField] private TrainObservationExteriorAudioEmitter exteriorEmitter;
    [SerializeField] private TrainObservationVolumeProxy volumeProxy;

    private Coroutine releaseCoroutine;
    private TrainObservationAudioSystem observationAudioSystem;

    private void Reset()
    {
        CacheReferences();
    }

    private void Awake()
    {
        CacheReferences();
    }

    public static void Prewarm(int count)
    {
        CombatObjectPool.Prewarm(GetRuntimeTemplate(), count);
    }

    public static void PlayClipAtPosition(
        Vector3 position,
        AudioClip clip,
        float volume,
        float pitch,
        float minDistance,
        float maxDistance,
        bool registerAsExterior,
        float observedVolumeMultiplier = DefaultObservedVolumeMultiplier,
        float observedLowPassCutoff = DefaultObservedLowPassCutoff,
        AudioSource templateSource = null)
    {
        if (clip == null)
            return;

        GameObject emitterObject = CombatObjectPool.Spawn(GetRuntimeTemplate(), position, Quaternion.identity);
        if (emitterObject == null)
            return;

        PooledOneShotAudioEmitter emitter = emitterObject.GetComponent<PooledOneShotAudioEmitter>();
        if (emitter == null)
            return;

        emitter.Play(
            clip,
            volume,
            pitch,
            minDistance,
            maxDistance,
            registerAsExterior,
            observedVolumeMultiplier,
            observedLowPassCutoff,
            templateSource);
    }

    public void OnSpawnedFromPool()
    {
        CacheReferences();
        CancelRelease();
        if (audioSource != null)
            audioSource.Stop();
    }

    public void OnReturnedToPool()
    {
        CancelRelease();

        if (audioSource != null)
        {
            audioSource.Stop();
            audioSource.clip = null;
            audioSource.volume = 0f;
            audioSource.pitch = 1f;
        }

        if (volumeProxy != null)
            volumeProxy.SetObservationMultiplier(1f);
    }

    private static GameObject GetRuntimeTemplate()
    {
        if (runtimeTemplate != null)
            return runtimeTemplate;

        runtimeTemplate = new GameObject("PooledOneShotAudioEmitterTemplate");
        runtimeTemplate.SetActive(false);
        DontDestroyOnLoad(runtimeTemplate);

        runtimeTemplate.AddComponent<AudioSource>();
        runtimeTemplate.AddComponent<TrainObservationExteriorAudioEmitter>();
        runtimeTemplate.AddComponent<TrainObservationVolumeProxy>();
        runtimeTemplate.AddComponent<PooledOneShotAudioEmitter>();
        return runtimeTemplate;
    }

    private void Play(
        AudioClip clip,
        float volume,
        float pitch,
        float minDistance,
        float maxDistance,
        bool registerAsExterior,
        float observedVolumeMultiplier,
        float observedLowPassCutoff,
        AudioSource templateSource)
    {
        CacheReferences();
        CancelRelease();

        ApplyTemplateSource(templateSource);
        ConfigureAudioSource(clip, volume, pitch, minDistance, maxDistance);

        if (registerAsExterior)
        {
            if (observationAudioSystem == null)
                observationAudioSystem = DoomsdayTrainSceneReferences.Resolve<TrainObservationAudioSystem>(null, null);

            if (exteriorEmitter != null)
                exteriorEmitter.Configure(volume, observedVolumeMultiplier, observedLowPassCutoff);

            observationAudioSystem?.RegisterRuntimeExteriorSource(
                audioSource,
                Mathf.Max(0f, volume),
                observedVolumeMultiplier,
                observedLowPassCutoff);
        }

        audioSource.Play();
        float duration = Mathf.Max(clip.length / Mathf.Max(0.01f, Mathf.Abs(audioSource.pitch)), 0.05f);
        releaseCoroutine = StartCoroutine(ReturnAfterDelay(duration));
    }

    private IEnumerator ReturnAfterDelay(float duration)
    {
        yield return new WaitForSeconds(duration);
        releaseCoroutine = null;
        CombatObjectPool.Release(gameObject);
    }

    private void CacheReferences()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (exteriorEmitter == null)
            exteriorEmitter = GetComponent<TrainObservationExteriorAudioEmitter>();

        if (volumeProxy == null)
            volumeProxy = GetComponent<TrainObservationVolumeProxy>();
    }

    private void ConfigureAudioSource(AudioClip clip, float volume, float pitch, float minDistance, float maxDistance)
    {
        if (audioSource == null)
            return;

        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.clip = clip;
        audioSource.volume = Mathf.Max(0f, volume);
        audioSource.pitch = pitch;
        audioSource.spatialBlend = 1f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;
        audioSource.minDistance = Mathf.Max(0.01f, minDistance);
        audioSource.maxDistance = Mathf.Max(audioSource.minDistance, maxDistance);
        audioSource.dopplerLevel = 0f;
    }

    private void ApplyTemplateSource(AudioSource templateSource)
    {
        if (audioSource == null || templateSource == null)
            return;

        audioSource.outputAudioMixerGroup = templateSource.outputAudioMixerGroup;
        audioSource.priority = templateSource.priority;
        audioSource.panStereo = templateSource.panStereo;
        audioSource.spatialBlend = templateSource.spatialBlend;
        audioSource.reverbZoneMix = templateSource.reverbZoneMix;
        audioSource.bypassEffects = templateSource.bypassEffects;
        audioSource.bypassListenerEffects = templateSource.bypassListenerEffects;
        audioSource.bypassReverbZones = templateSource.bypassReverbZones;
        audioSource.ignoreListenerPause = templateSource.ignoreListenerPause;
        audioSource.ignoreListenerVolume = templateSource.ignoreListenerVolume;
        audioSource.rolloffMode = templateSource.rolloffMode;
        audioSource.minDistance = templateSource.minDistance;
        audioSource.maxDistance = templateSource.maxDistance;
        audioSource.dopplerLevel = templateSource.dopplerLevel;
        audioSource.spread = templateSource.spread;
        audioSource.velocityUpdateMode = templateSource.velocityUpdateMode;
        audioSource.mute = templateSource.mute;
    }

    private void CancelRelease()
    {
        if (releaseCoroutine == null)
            return;

        StopCoroutine(releaseCoroutine);
        releaseCoroutine = null;
    }

    public static void ResetStaticState()
    {
        if (runtimeTemplate != null)
        {
            if (Application.isPlaying)
                Destroy(runtimeTemplate);
            else
                DestroyImmediate(runtimeTemplate);
        }

        runtimeTemplate = null;
    }
}
