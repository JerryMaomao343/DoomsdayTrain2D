using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

#if UNITY_EDITOR
using UnityEditor;
#endif

[DisallowMultipleComponent]
public sealed class DebugEncounterEventController : MonoBehaviour
{
    private enum EncounterActivationMode
    {
        None,
        StoppedEncounter,
        MovingChase
    }

    [Header("Debug UI")]
    [SerializeField] private bool debugUiEnabled = true;
    [SerializeField] private KeyCode toggleUiKey = KeyCode.BackQuote;
    [SerializeField] private Rect windowRect = new Rect(24f, 24f, 220f, 96f);

    [Header("Scene References")]
    [SerializeField] private Volume globalVolume;
    [SerializeField] private RedVolumeLightFlicker[] redVolumeLights;
    [SerializeField] private EnemyDirector enemyDirector;

    [Header("Post FX")]
    [SerializeField] private float effectBlendSpeed = 2.2f;

    [Header("Train Reaction")]
    [SerializeField] private float autoBrakeDelay = 3f;
    [SerializeField] private bool autoTriggerEncounterWhileMoving = true;
    [SerializeField] private float autoEncounterInterval = 10f;
    [SerializeField] private float encounterVisualDelay = 1.5f;
    [SerializeField] private float movingChaseDuration = 30f;

    [Header("Audio")]
    [SerializeField] private AudioClip enterDarkSpaceClip;
    [SerializeField] private AudioClip horrorEnvironmentClip;
    [SerializeField] private AudioSource enterDarkSpaceSource;
    [SerializeField] private AudioSource horrorEnvironmentSource;
    [SerializeField] private TrainObservationVolumeProxy horrorEnvironmentVolumeProxy;
    [SerializeField] private float enterDarkSpaceVolume = 1f;
    [SerializeField] private float horrorEnvironmentVolume = 1f;
    [SerializeField] private float horrorEnvironmentFadeDuration = 0.9f;

    private ChromaticAberration chromaticAberration;
    private ShadowsMidtonesHighlights shadowsMidtonesHighlights;
    private bool isEncounterActive;
    private bool isMovingChaseActive;
    private bool isWindowOpen;
    private float encounterBlend;
    private float autoEncounterTimer;
    private Coroutine autoBrakeCoroutine;
    private Coroutine encounterActivationCoroutine;
    private EncounterActivationMode pendingActivationMode;
    private Tween horrorEnvironmentFadeTween;
    private Color baseShadows;
    private Color baseMidtones;
    private Color baseHighlights;
    private float baseChromaticIntensity;

    public bool IsEncounterActive => isEncounterActive;
    public bool IsMovingChaseActive => isMovingChaseActive;

    private bool IsAnyEncounterBusy => isEncounterActive || isMovingChaseActive || encounterActivationCoroutine != null;
    private bool IsEncounterAtmosphereActive => isEncounterActive || isMovingChaseActive;

    private void Reset()
    {
        AutoResolveReferences();
    }

    private void OnValidate()
    {
        effectBlendSpeed = Mathf.Max(0.01f, effectBlendSpeed);
        autoBrakeDelay = Mathf.Max(0f, autoBrakeDelay);
        autoEncounterInterval = Mathf.Max(0.1f, autoEncounterInterval);
        encounterVisualDelay = Mathf.Max(0f, encounterVisualDelay);
        movingChaseDuration = Mathf.Max(0.1f, movingChaseDuration);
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
        AutoResolveReferences();
        CacheVolumeOverrides();
        EnsureAudioSources();
        encounterBlend = 0f;
        autoEncounterTimer = 0f;
        pendingActivationMode = EncounterActivationMode.None;
        ApplyPostFx(0f);
        BroadcastEncounterState(false);
        SetHorrorEnvironmentImmediate(0f, false);
    }

    private void Update()
    {
        if (debugUiEnabled && Input.GetKeyDown(toggleUiKey))
            isWindowOpen = !isWindowOpen;

        AutoResolveReferences();
        UpdateAutoEncounterTimer();

        float targetBlend = IsEncounterAtmosphereActive ? 1f : 0f;
        encounterBlend = Mathf.MoveTowards(encounterBlend, targetBlend, effectBlendSpeed * Time.unscaledDeltaTime);
        ApplyPostFx(encounterBlend);
    }

    private void OnDisable()
    {
        CancelEncounterActivation();
        CancelAutoBrakeCountdown();
        if (isMovingChaseActive && enemyDirector != null)
            enemyDirector.StopMovingChaseWave(false);

        isEncounterActive = false;
        isMovingChaseActive = false;
        BroadcastEncounterState(false);
        horrorEnvironmentFadeTween?.Kill();
        SetHorrorEnvironmentImmediate(0f, false);
    }

    private void OnGUI()
    {
        if (!debugUiEnabled || !isWindowOpen)
            return;

        windowRect = GUI.Window(GetInstanceID(), windowRect, DrawWindow, "Encounter Debug");
    }

    private void DrawWindow(int windowId)
    {
        GUILayout.BeginVertical();
        GUILayout.Label(GetDebugStateLabel());

        string buttonLabel = IsAnyEncounterBusy ? "Stop Encounter" : "Encounter";
        if (GUILayout.Button(buttonLabel, GUILayout.Height(32f)))
        {
            if (IsAnyEncounterBusy)
                ClearEncounter();
            else
                TriggerEncounter();
        }

        GUILayout.EndVertical();
        GUI.DragWindow(new Rect(0f, 0f, 10000f, 20f));
    }

    [ContextMenu("Trigger Encounter")]
    public void TriggerEncounter()
    {
        SetEncounterActive(true);
    }

    public void TriggerMovingChaseEncounter()
    {
        AutoResolveReferences();

        TrainController trainController = TrainController.Instance;
        if (trainController == null || trainController.CurrentState != TrainCycleState.Moving)
            return;

        if (enemyDirector == null || IsAnyEncounterBusy)
            return;

        autoEncounterTimer = 0f;
        PlayEncounterPrompt();
        BeginEncounterActivation(EncounterActivationMode.MovingChase);
    }

    [ContextMenu("Clear Encounter")]
    public void ClearEncounter()
    {
        SetEncounterActive(false);
    }

    [ContextMenu("Resolve Encounter Wave")]
    public void ResolveEncounterWave()
    {
        SetEncounterActive(false);
    }

    public void CompleteMovingChaseEncounter()
    {
        if (!isMovingChaseActive)
            return;

        isMovingChaseActive = false;
        autoEncounterTimer = 0f;
        RefreshEncounterAtmosphere();
    }

    public void SetEncounterActive(bool active)
    {
        if (active)
        {
            if (IsAnyEncounterBusy)
                return;

            autoEncounterTimer = 0f;
            PlayEncounterPrompt();
            BeginEncounterActivation(EncounterActivationMode.StoppedEncounter);
        }
        else
        {
            if (!IsAnyEncounterBusy)
                return;

            ClearEncounterState();
        }
    }

    private void BeginEncounterActivation(EncounterActivationMode activationMode)
    {
        CancelEncounterActivation();
        pendingActivationMode = activationMode;
        encounterActivationCoroutine = StartCoroutine(ActivateEncounterAfterDelay(activationMode));
    }

    private void CancelEncounterActivation()
    {
        if (encounterActivationCoroutine == null)
        {
            pendingActivationMode = EncounterActivationMode.None;
            return;
        }

        StopCoroutine(encounterActivationCoroutine);
        encounterActivationCoroutine = null;
        pendingActivationMode = EncounterActivationMode.None;
    }

    private IEnumerator ActivateEncounterAfterDelay(EncounterActivationMode activationMode)
    {
        if (encounterVisualDelay > 0f)
            yield return new WaitForSecondsRealtime(encounterVisualDelay);

        encounterActivationCoroutine = null;
        pendingActivationMode = EncounterActivationMode.None;

        switch (activationMode)
        {
            case EncounterActivationMode.StoppedEncounter:
                ActivateStoppedEncounter();
                break;
            case EncounterActivationMode.MovingChase:
                ActivateMovingChaseEncounter();
                break;
        }
    }

    private void ActivateStoppedEncounter()
    {
        if (isEncounterActive || isMovingChaseActive)
            return;

        isEncounterActive = true;
        RefreshEncounterAtmosphere();
        BeginAutoBrakeCountdown();
    }

    private void ActivateMovingChaseEncounter()
    {
        AutoResolveReferences();

        TrainController trainController = TrainController.Instance;
        if (trainController == null || trainController.CurrentState != TrainCycleState.Moving)
            return;

        if (enemyDirector == null || isEncounterActive || isMovingChaseActive)
            return;

        isMovingChaseActive = true;
        RefreshEncounterAtmosphere();
        enemyDirector.StartMovingChaseWave(movingChaseDuration);
    }

    private void ClearEncounterState()
    {
        CancelEncounterActivation();
        CancelAutoBrakeCountdown();

        bool shouldStopMovingChaseWave = isMovingChaseActive;
        isEncounterActive = false;
        isMovingChaseActive = false;
        autoEncounterTimer = 0f;

        if (shouldStopMovingChaseWave && enemyDirector != null)
            enemyDirector.StopMovingChaseWave(false);

        RefreshEncounterAtmosphere();
    }

    private void RefreshEncounterAtmosphere()
    {
        BroadcastEncounterState(IsEncounterAtmosphereActive);

        if (IsEncounterAtmosphereActive)
            PlayHorrorEnvironmentLoop();
        else
            FadeOutHorrorEnvironment();
    }

    private string GetDebugStateLabel()
    {
        if (encounterActivationCoroutine != null)
        {
            return pendingActivationMode == EncounterActivationMode.MovingChase
                ? "State: Chase Pending"
                : "State: Encounter Pending";
        }

        if (isMovingChaseActive)
            return "State: Moving Chase";

        if (isEncounterActive)
            return "State: Encounter";

        return "State: Idle";
    }

    private void BeginAutoBrakeCountdown()
    {
        CancelAutoBrakeCountdown();
        autoBrakeCoroutine = StartCoroutine(AutoBrakeAfterDelay());
    }

    private void CancelAutoBrakeCountdown()
    {
        if (autoBrakeCoroutine == null)
            return;

        StopCoroutine(autoBrakeCoroutine);
        autoBrakeCoroutine = null;
    }

    private IEnumerator AutoBrakeAfterDelay()
    {
        if (autoBrakeDelay > 0f)
            yield return new WaitForSecondsRealtime(autoBrakeDelay);

        autoBrakeCoroutine = null;

        if (!isEncounterActive)
            yield break;

        TrainController.Instance?.Brake();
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

    private void PlayEncounterPrompt()
    {
        EnsureAudioSources();

        if (enterDarkSpaceSource != null && enterDarkSpaceClip != null)
            enterDarkSpaceSource.PlayOneShot(enterDarkSpaceClip, enterDarkSpaceVolume);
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

        horrorEnvironmentSource.volume = Mathf.Max(0f, volume);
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

    private void UpdateAutoEncounterTimer()
    {
        if (!autoTriggerEncounterWhileMoving)
            return;

        if (IsAnyEncounterBusy)
        {
            autoEncounterTimer = 0f;
            return;
        }

        TrainController trainController = TrainController.Instance;
        bool isTrainMoving = trainController != null && trainController.CurrentState == TrainCycleState.Moving;
        if (!isTrainMoving)
        {
            autoEncounterTimer = 0f;
            return;
        }

        autoEncounterTimer += Time.unscaledDeltaTime;
        if (autoEncounterTimer < autoEncounterInterval)
            return;

        autoEncounterTimer = 0f;
        SetEncounterActive(true);
    }

    private void AutoResolveReferences()
    {
        if (globalVolume == null)
            globalVolume = FindVolumeByName("GlobalVolum");

        if (enemyDirector == null)
            enemyDirector = FindObjectOfType<EnemyDirector>();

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

    private void BroadcastEncounterState(bool active)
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
