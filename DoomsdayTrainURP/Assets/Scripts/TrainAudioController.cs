using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class TrainAudioController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TrainController trainController;
    [SerializeField] private GroundScroller groundScroller;

    [Header("Clips")]
    [SerializeField] private AudioClip brakeClip;
    [SerializeField] private AudioClip railwayLoopClip;

    [Header("Sources")]
    [SerializeField] private AudioSource brakeSource;
    [SerializeField] private AudioSource railwaySource;

    [Header("Mix")]
    [SerializeField] private float brakeVolume = 1f;
    [SerializeField] private float railwayMaxVolume = 0.9f;
    [SerializeField] private float railwayMinPitch = 0.85f;
    [SerializeField] private float railwayMaxPitch = 1f;
    [SerializeField] private float fadeSpeed = 4f;
    [SerializeField] private float spatialBlend = 1f;

    private const float PlaybackThreshold = 0.001f;
    private float railwayRuntimeVolume;
    private TrainObservationVolumeProxy railwayVolumeProxy;

    void Reset()
    {
        CacheReferences();
        EnsureAudioSources();
        ConfigureSource(brakeSource, false);
        ConfigureSource(railwaySource, true);
        AssignDefaultClipsIfMissing();
        railwayRuntimeVolume = 0f;
    }

    void OnValidate()
    {
        CacheReferences();
        AssignDefaultClipsIfMissing();
        ConfigureSource(brakeSource, false);
        ConfigureSource(railwaySource, true);
    }

    void Awake()
    {
        CacheReferences();
        EnsureAudioSources();
        ConfigureSource(brakeSource, false);
        ConfigureSource(railwaySource, true);
        CacheObservationProxies();
        railwayRuntimeVolume = 0f;
    }

    void OnEnable()
    {
        if (trainController != null)
            trainController.OnStateChanged += HandleStateChanged;
    }

    void OnDisable()
    {
        if (trainController != null)
            trainController.OnStateChanged -= HandleStateChanged;

        StopAll();
    }

    void Update()
    {
        if (railwaySource == null || railwayLoopClip == null || groundScroller == null)
            return;

        bool shouldPlayRailway = ShouldPlayRailwayLoop();
        float speedRatio = shouldPlayRailway ? groundScroller.SpeedNormalized : 0f;
        float targetVolume = speedRatio * railwayMaxVolume;
        float targetPitch = Mathf.Lerp(railwayMinPitch, railwayMaxPitch, speedRatio);

        if (shouldPlayRailway && targetVolume > PlaybackThreshold)
        {
            if (!railwaySource.isPlaying || railwaySource.clip != railwayLoopClip)
            {
                railwaySource.clip = railwayLoopClip;
                railwayRuntimeVolume = 0f;
                railwaySource.volume = 0f;
                railwaySource.Play();
            }
        }

        railwayRuntimeVolume = Mathf.MoveTowards(railwayRuntimeVolume, targetVolume, fadeSpeed * Time.deltaTime);
        float observationMultiplier = railwayVolumeProxy != null ? railwayVolumeProxy.ObservationMultiplier : 1f;
        railwaySource.volume = railwayRuntimeVolume * observationMultiplier;
        railwaySource.pitch = targetPitch;

        if (railwaySource.isPlaying && railwayRuntimeVolume <= PlaybackThreshold && targetVolume <= PlaybackThreshold)
        {
            railwayRuntimeVolume = 0f;
            railwaySource.volume = 0f;
            railwaySource.Stop();
        }
    }

    void HandleStateChanged(TrainCycleState previousState, TrainCycleState nextState)
    {
        if (nextState == TrainCycleState.Braking)
            PlayBrake();
    }

    void PlayBrake()
    {
        if (brakeSource == null || brakeClip == null)
            return;

        brakeSource.pitch = 1f;
        brakeSource.PlayOneShot(brakeClip, brakeVolume);
    }

    void StopAll()
    {
        if (brakeSource != null)
            brakeSource.Stop();

        if (railwaySource != null)
        {
            railwayRuntimeVolume = 0f;
            railwaySource.volume = 0f;
            railwaySource.Stop();
        }
    }

    bool ShouldPlayRailwayLoop()
    {
        if (groundScroller == null || !groundScroller.IsScrolling)
            return false;

        return trainController == null || !trainController.IsBraked;
    }

    void CacheReferences()
    {
        if (trainController == null)
            trainController = GetComponent<TrainController>();

        if (trainController == null)
            trainController = TrainController.Instance;

        if (groundScroller == null && trainController != null)
            groundScroller = trainController.GroundScroller;

        if (groundScroller == null)
            groundScroller = DoomsdayTrainSceneReferences.Resolve(groundScroller, r => r.GroundScroller);
    }

    void CacheObservationProxies()
    {
        if (railwaySource != null)
            railwayVolumeProxy = railwaySource.GetComponent<TrainObservationVolumeProxy>();
    }

    void EnsureAudioSources()
    {
        if (brakeSource == null)
            brakeSource = gameObject.AddComponent<AudioSource>();

        if (railwaySource == null || railwaySource == brakeSource)
            railwaySource = gameObject.AddComponent<AudioSource>();
    }

    void ConfigureSource(AudioSource source, bool loop)
    {
        if (source == null)
            return;

        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = spatialBlend;
        source.dopplerLevel = 0f;
        source.minDistance = 10f;
        source.maxDistance = 100f;
        source.rolloffMode = AudioRolloffMode.Linear;
    }

    void AssignDefaultClipsIfMissing()
    {
#if UNITY_EDITOR
        if (brakeClip == null)
            brakeClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Brake.mp3");

        if (railwayLoopClip == null)
            railwayLoopClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Railway.mp3");
#endif
    }
}
