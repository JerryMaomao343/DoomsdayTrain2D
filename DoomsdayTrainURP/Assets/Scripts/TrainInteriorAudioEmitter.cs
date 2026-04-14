using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class TrainInteriorAudioEmitter : MonoBehaviour
{
    [Header("Binding")]
    [SerializeField] private Transform ownerCarRoot;
    [SerializeField] private AudioSource audioSource;

    [Header("Playback")]
    [SerializeField] private AudioClip clip;
    [SerializeField] private bool playOnEnable = true;
    [SerializeField] private bool loop = true;

    [Header("Levels")]
    [SerializeField] private float baseVolume = 0.55f;
    [SerializeField] private float focusedVolumeMultiplier = 1f;
    [SerializeField] private float muffledVolumeMultiplier = 0.12f;

    [Header("Filtering")]
    [SerializeField] private float focusedLowPassCutoff = 22000f;
    [SerializeField] private float muffledLowPassCutoff = 900f;

    [Header("Spatial")]
    [SerializeField, Range(0f, 1f)] private float spatialBlend = 0.85f;
    [SerializeField] private float minDistance = 1.25f;
    [SerializeField] private float maxDistance = 12f;

    public Transform OwnerCarRoot => ownerCarRoot;
    public AudioSource Source => audioSource;
    public float BaseVolume => baseVolume;
    public float FocusedVolumeMultiplier => focusedVolumeMultiplier;
    public float MuffledVolumeMultiplier => muffledVolumeMultiplier;
    public float FocusedLowPassCutoff => focusedLowPassCutoff;
    public float MuffledLowPassCutoff => muffledLowPassCutoff;

    private void Reset()
    {
        CacheReferences();
        AssignDefaultClipIfMissing();
        ConfigureSource();
    }

    private void OnValidate()
    {
        baseVolume = Mathf.Max(0f, baseVolume);
        focusedVolumeMultiplier = Mathf.Max(0f, focusedVolumeMultiplier);
        muffledVolumeMultiplier = Mathf.Clamp01(muffledVolumeMultiplier);
        focusedLowPassCutoff = Mathf.Max(10f, focusedLowPassCutoff);
        muffledLowPassCutoff = Mathf.Max(10f, muffledLowPassCutoff);
        minDistance = Mathf.Max(0.01f, minDistance);
        maxDistance = Mathf.Max(minDistance, maxDistance);

        CacheReferences();
        AssignDefaultClipIfMissing();
        ConfigureSource();
    }

    private void Awake()
    {
        CacheReferences();
        ConfigureSource();
    }

    private void OnEnable()
    {
        if (audioSource == null || clip == null)
            return;

        if (!playOnEnable || audioSource.isPlaying)
            return;

        audioSource.clip = clip;
        audioSource.volume = baseVolume;
        audioSource.Play();
    }

    private void CacheReferences()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (ownerCarRoot == null)
        {
            TrainCarObserver observer = GetComponentInParent<TrainCarObserver>();
            if (observer != null)
                ownerCarRoot = observer.transform;
        }
    }

    private void ConfigureSource()
    {
        if (audioSource == null)
            return;

        audioSource.playOnAwake = false;
        audioSource.loop = loop;
        audioSource.clip = clip;
        audioSource.volume = baseVolume;
        audioSource.spatialBlend = spatialBlend;
        audioSource.minDistance = minDistance;
        audioSource.maxDistance = maxDistance;
        audioSource.dopplerLevel = 0f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;
    }

    private void AssignDefaultClipIfMissing()
    {
#if UNITY_EDITOR
        if (clip == null)
            clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/PlayGameAudio.mp3");
#endif
    }
}
