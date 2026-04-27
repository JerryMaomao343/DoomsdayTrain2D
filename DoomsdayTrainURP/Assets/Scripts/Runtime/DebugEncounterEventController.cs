using System.Collections;
using UnityEngine;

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
    [SerializeField] private GameInputRouter inputRouter;
    [SerializeField] private Rect windowRect = new Rect(24f, 24f, 220f, 148f);

    [Header("Scene References")]
    [SerializeField] private EnemyDirector enemyDirector;
    [SerializeField] private DangerAtmosphereController dangerAtmosphereController;
    [SerializeField] private ZombieMaleDebugSpawner zombieMaleDebugSpawner;

    [Header("Encounter Audio")]
    [SerializeField] private AudioClip encounterPromptClip;
    [SerializeField] private AudioClip encounterAmbientClip;

    [Header("Train Reaction")]
    [SerializeField] private float autoBrakeDelay = 3f;
    [SerializeField] private bool autoTriggerEncounterWhileMoving = false;
    [SerializeField] private float autoEncounterInterval = 10f;
    [SerializeField] private float encounterVisualDelay = 1.5f;
    [SerializeField] private float movingChaseDuration = 30f;
    private bool isEncounterActive;
    private bool isMovingChaseActive;
    private bool isWindowOpen;
    private float autoEncounterTimer;
    private Coroutine autoBrakeCoroutine;
    private Coroutine encounterActivationCoroutine;
    private EncounterActivationMode pendingActivationMode;

    public bool IsEncounterActive => isEncounterActive;
    public bool IsMovingChaseActive => isMovingChaseActive;

    private bool IsAnyEncounterBusy => isEncounterActive || isMovingChaseActive || encounterActivationCoroutine != null;

    private void Reset()
    {
        AutoResolveReferences();
    }

    private void OnValidate()
    {
        autoBrakeDelay = Mathf.Max(0f, autoBrakeDelay);
        autoEncounterInterval = Mathf.Max(0.1f, autoEncounterInterval);
        encounterVisualDelay = Mathf.Max(0f, encounterVisualDelay);
        movingChaseDuration = Mathf.Max(0.1f, movingChaseDuration);
        AutoResolveReferences();
    }

    private void Awake()
    {
        AutoResolveReferences();
        autoEncounterTimer = 0f;
        pendingActivationMode = EncounterActivationMode.None;
    }

    private void Update()
    {
        if (debugUiEnabled && inputRouter != null && inputRouter.WasDebugEncounterWindowTogglePressed())
            isWindowOpen = !isWindowOpen;

        AutoResolveReferences();
        UpdateAutoEncounterTimer();
    }

    private void OnDisable()
    {
        CancelEncounterActivation();
        CancelAutoBrakeCountdown();
        if (isMovingChaseActive && enemyDirector != null)
            enemyDirector.StopMovingChaseWave(false);

        isEncounterActive = false;
        isMovingChaseActive = false;
        SetEncounterAtmosphereActive(false);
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

        if (GUILayout.Button("Zombie Climb", GUILayout.Height(32f)))
            zombieMaleDebugSpawner?.SpawnZombieWave();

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
        SetEncounterAtmosphereActive(isEncounterActive || isMovingChaseActive);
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

    private void SetEncounterAtmosphereActive(bool active)
    {
        if (dangerAtmosphereController == null)
            return;

        dangerAtmosphereController.SetPostFxActive("encounter", active);
        dangerAtmosphereController.SetAmbientClip("encounter", active ? encounterAmbientClip : null);
    }

    private void PlayEncounterPrompt()
    {
        if (dangerAtmosphereController != null)
            dangerAtmosphereController.PlayPrompt(encounterPromptClip);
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
        DoomsdayTrainSceneReferences references = DoomsdayTrainSceneReferences.Active;
        if (references == null)
            return;

        if (inputRouter == null)
            inputRouter = references.InputRouter;

        if (enemyDirector == null)
            enemyDirector = references.EnemyDirector;

        if (dangerAtmosphereController == null)
            dangerAtmosphereController = references.DangerAtmosphereController;

        if (zombieMaleDebugSpawner == null)
            zombieMaleDebugSpawner = GetComponent<ZombieMaleDebugSpawner>();
    }
}
