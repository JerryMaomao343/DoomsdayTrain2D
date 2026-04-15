using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class TurretAudioPlayer : MonoBehaviour
{
    [Header("Clips")]
    [SerializeField] private AudioClip fireClip;
    [SerializeField] private AudioClip reloadClip;

    [Header("Sources")]
    [SerializeField] private AudioSource fireSource;
    [SerializeField] private AudioSource reloadSource;
    [SerializeField] private TrainObservationVolumeProxy fireVolumeProxy;
    [SerializeField] private TrainObservationVolumeProxy reloadVolumeProxy;

    [Header("Mix")]
    [SerializeField] private float fireVolume = 0.85f;
    [SerializeField] private float reloadVolume = 0.5f;
    [SerializeField] private float minFirePitch = 0.98f;
    [SerializeField] private float maxFirePitch = 1.02f;
    [SerializeField] private float spatialBlend = 1f;
    [SerializeField] private float fireStartTime = 0f;

#if UNITY_EDITOR
    [System.NonSerialized] private bool editorEnsureQueued;
#endif

    public float FireBurstDuration => fireClip != null ? fireClip.length : 0f;
    public float ReloadDuration => reloadClip != null ? reloadClip.length : 0f;
    public bool IsFireBurstPlaying => fireSource != null && fireSource.isPlaying && fireSource.clip == fireClip;

    void Reset()
    {
        EnsureAudioSources();
        AssignDefaultClipsIfMissing();
        CacheObservationProxies();
    }

    void OnValidate()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            QueueEditorEnsureAudioSources();
            return;
        }
#endif

        EnsureAudioSources();
        AssignDefaultClipsIfMissing();
        ConfigureSource(fireSource);
        ConfigureSource(reloadSource);
        CacheObservationProxies();
    }

    void Awake()
    {
        EnsureAudioSources();
        ConfigureSource(fireSource);
        ConfigureSource(reloadSource);
        CacheObservationProxies();
    }

    public void StopFireBurst()
    {
        if (fireSource == null)
            return;

        if (fireSource.clip == fireClip)
            fireSource.Stop();
    }

    public void PlayReload()
    {
        if (reloadSource == null || reloadClip == null)
            return;

        reloadSource.pitch = 1f;
        reloadSource.clip = reloadClip;
        reloadSource.volume = reloadVolume * GetObservationMultiplier(reloadVolumeProxy);
        reloadSource.Play();
    }

    public void StopAll()
    {
        StopFireBurst();

        if (reloadSource == null)
            return;

        if (reloadSource.clip == reloadClip)
            reloadSource.Stop();
    }

    void EnsureAudioSources()
    {
        AudioSource[] existingSources = GetComponents<AudioSource>();

        if (fireSource == null)
            fireSource = GetOrCreateAudioSource(existingSources, reloadSource);

        if (reloadSource == null || reloadSource == fireSource)
            reloadSource = GetOrCreateAudioSource(existingSources, fireSource);
    }

    void CacheObservationProxies()
    {
        if (fireSource != null)
            fireVolumeProxy = fireSource.GetComponent<TrainObservationVolumeProxy>();

        if (reloadSource != null)
            reloadVolumeProxy = reloadSource.GetComponent<TrainObservationVolumeProxy>();
    }

    AudioSource GetOrCreateAudioSource(AudioSource[] existingSources, AudioSource excludedSource)
    {
        for (int i = 0; i < existingSources.Length; i++)
        {
            if (existingSources[i] != null && existingSources[i] != excludedSource)
                return existingSources[i];
        }

        return gameObject.AddComponent<AudioSource>();
    }

    void ConfigureSource(AudioSource source)
    {
        if (source == null)
            return;

        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = spatialBlend;
        source.dopplerLevel = 0f;
    }

    void AssignDefaultClipsIfMissing()
    {
#if UNITY_EDITOR
        if (fireClip == null)
            fireClip = AssetDatabase.LoadAssetAtPath<AudioClip>(GetDefaultFireClipPath());

        if (reloadClip == null)
        {
            string defaultReloadPath = GetDefaultReloadClipPath();
            if (!string.IsNullOrEmpty(defaultReloadPath))
                reloadClip = AssetDatabase.LoadAssetAtPath<AudioClip>(defaultReloadPath);
        }
#endif
    }

    public void PlayFire()
    {
        if (fireSource == null || fireClip == null)
            return;

        if (IsFireBurstPlaying)
            return;

        fireSource.pitch = Random.Range(minFirePitch, maxFirePitch);
        fireSource.clip = fireClip;
        fireSource.volume = fireVolume * GetObservationMultiplier(fireVolumeProxy);
        fireSource.time = GetClampedFireStartTime();
        fireSource.Play();
    }

    public void PlayFireBurst()
    {
        PlayFire();
    }

    string GetDefaultFireClipPath()
    {
        string lowerName = gameObject.name.ToLowerInvariant();
        if (lowerName.Contains("cannon"))
            return "Assets/Audio/CannonFire.mp3";

        return "Assets/Audio/MachineGunFire.mp3";
    }

    string GetDefaultReloadClipPath()
    {
        string lowerName = gameObject.name.ToLowerInvariant();
        if (lowerName.Contains("cannon"))
            return string.Empty;

        return "Assets/Audio/Reload.mp3";
    }

    float GetClampedFireStartTime()
    {
        if (fireClip == null)
            return 0f;

        return Mathf.Clamp(fireStartTime, 0f, Mathf.Max(0f, fireClip.length - 0.01f));
    }

    float GetObservationMultiplier(TrainObservationVolumeProxy proxy)
    {
        return proxy != null ? proxy.ObservationMultiplier : 1f;
    }

#if UNITY_EDITOR
    void QueueEditorEnsureAudioSources()
    {
        if (editorEnsureQueued)
            return;

        editorEnsureQueued = true;
        EditorApplication.delayCall += DelayedEditorEnsureAudioSources;
    }

    void DelayedEditorEnsureAudioSources()
    {
        editorEnsureQueued = false;

        if (this == null)
            return;

        EnsureAudioSources();
        AssignDefaultClipsIfMissing();
        ConfigureSource(fireSource);
        ConfigureSource(reloadSource);
        EditorUtility.SetDirty(this);
    }
#endif
}
