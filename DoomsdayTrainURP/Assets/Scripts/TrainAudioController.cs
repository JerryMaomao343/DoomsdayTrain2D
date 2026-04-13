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
    [SerializeField] private float spatialBlend = 0f;

    void Reset()
    {
        CacheReferences();
        EnsureAudioSources();
        ConfigureSource(brakeSource, false);
        ConfigureSource(railwaySource, true);
        AssignDefaultClipsIfMissing();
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

        float speedRatio = groundScroller.SpeedNormalized;
        float targetVolume = speedRatio * railwayMaxVolume;
        float targetPitch = Mathf.Lerp(railwayMinPitch, railwayMaxPitch, speedRatio);

        if (targetVolume > 0.001f)
        {
            if (!railwaySource.isPlaying || railwaySource.clip != railwayLoopClip)
            {
                railwaySource.clip = railwayLoopClip;
                railwaySource.volume = 0f;
                railwaySource.Play();
            }
        }

        railwaySource.volume = Mathf.MoveTowards(railwaySource.volume, targetVolume, fadeSpeed * Time.deltaTime);
        railwaySource.pitch = targetPitch;

        if (railwaySource.isPlaying && railwaySource.volume <= 0.001f && targetVolume <= 0.001f)
            railwaySource.Stop();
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
            railwaySource.Stop();
    }

    void CacheReferences()
    {
        if (trainController == null)
            trainController = GetComponent<TrainController>();

        if (trainController == null)
            trainController = FindObjectOfType<TrainController>();

        if (groundScroller == null && trainController != null)
            groundScroller = trainController.GroundScroller;

        if (groundScroller == null)
            groundScroller = FindObjectOfType<GroundScroller>();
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
