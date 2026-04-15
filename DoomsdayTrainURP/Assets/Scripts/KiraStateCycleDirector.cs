using UnityEngine;

public class KiraStateCycleDirector : MonoBehaviour
{
    private enum CycleStep
    {
        Walk,
        Talk,
        Idle,
        Situps
    }

    [Header("References")]
    [SerializeField] private string kiraObjectName = "Character_Kira";
    [SerializeField] private CharacterKiraController kiraController;
    [SerializeField] private CharacterConversationDirector conversationDirector;

    [Header("Cycle")]
    [SerializeField] private bool autoCycleEnabled = true;
    [SerializeField] private float walkDuration = 7f;
    [SerializeField] private float talkDuration = 10f;
    [SerializeField] private float idleDuration = 2f;
    [SerializeField] private float situpsDuration = 20f;

    [Header("Manual Override")]
    [SerializeField] private bool resetCycleOnManualStateChange = true;

    private CycleStep currentStep = CycleStep.Walk;
    private float stepEndTime;
    private KiraCharacterState lastObservedState = (KiraCharacterState)(-1);

    void Reset()
    {
        CacheReferences();
    }

    void OnValidate()
    {
        CacheReferences();
        walkDuration = Mathf.Max(0.1f, walkDuration);
        talkDuration = Mathf.Max(0.1f, talkDuration);
        idleDuration = Mathf.Max(0.1f, idleDuration);
        situpsDuration = Mathf.Max(0.1f, situpsDuration);
    }

    void Awake()
    {
        CacheReferences();
    }

    void OnEnable()
    {
        CacheReferences();
        RestartCycle();
    }

    void Update()
    {
        if (!autoCycleEnabled || kiraController == null)
            return;

        DetectManualOverride();

        if (Time.time < stepEndTime)
            return;

        AdvanceCycle();
    }

    public void RestartCycle()
    {
        currentStep = CycleStep.Walk;
        ApplyStep(currentStep);
    }

    void AdvanceCycle()
    {
        currentStep = GetNextStep(currentStep);
        ApplyStep(currentStep);
    }

    void ApplyStep(CycleStep step)
    {
        switch (step)
        {
            case CycleStep.Walk:
                conversationDirector?.EndConversation();
                kiraController.SetState(KiraCharacterState.Walk);
                stepEndTime = Time.time + walkDuration;
                break;
            case CycleStep.Talk:
                conversationDirector?.BeginConversation();
                stepEndTime = Time.time + talkDuration;
                break;
            case CycleStep.Idle:
                conversationDirector?.EndConversation();
                kiraController.SetState(KiraCharacterState.Idle);
                stepEndTime = Time.time + idleDuration;
                break;
            case CycleStep.Situps:
                conversationDirector?.EndConversation();
                kiraController.SetState(KiraCharacterState.Situps);
                stepEndTime = Time.time + situpsDuration;
                break;
        }

        if (kiraController != null)
            lastObservedState = kiraController.CurrentState;
    }

    void DetectManualOverride()
    {
        if (!resetCycleOnManualStateChange || kiraController == null)
            return;

        KiraCharacterState currentState = kiraController.CurrentState;
        bool stateChanged = currentState != lastObservedState;
        bool conversationStateChanged = conversationDirector != null &&
                                        currentStep == CycleStep.Talk &&
                                        !conversationDirector.IsConversationActive;

        if (!stateChanged && !conversationStateChanged)
            return;

        if (currentStep == CycleStep.Walk && currentState == KiraCharacterState.Walk)
        {
            lastObservedState = currentState;
            return;
        }

        if (currentStep == CycleStep.Idle && currentState == KiraCharacterState.Idle)
        {
            lastObservedState = currentState;
            return;
        }

        if (currentStep == CycleStep.Situps && currentState == KiraCharacterState.Situps)
        {
            lastObservedState = currentState;
            return;
        }

        RestartCycle();
    }

    CycleStep GetNextStep(CycleStep step)
    {
        switch (step)
        {
            case CycleStep.Walk:
                return CycleStep.Talk;
            case CycleStep.Talk:
                return CycleStep.Idle;
            case CycleStep.Idle:
                return CycleStep.Situps;
            default:
                return CycleStep.Walk;
        }
    }

    void CacheReferences()
    {
        if (kiraController == null || !IsMatchingKira(kiraController))
            kiraController = FindKiraController();

        if (conversationDirector == null)
            conversationDirector = FindObjectOfType<CharacterConversationDirector>(true);
    }

    CharacterKiraController FindKiraController()
    {
        if (!string.IsNullOrWhiteSpace(kiraObjectName))
        {
            GameObject kiraObject = GameObject.Find(kiraObjectName);
            if (kiraObject != null)
            {
                CharacterKiraController exactController = kiraObject.GetComponent<CharacterKiraController>();
                if (exactController != null)
                    return exactController;
            }
        }

        CharacterKiraController[] controllers = FindObjectsOfType<CharacterKiraController>(true);
        for (int i = 0; i < controllers.Length; i++)
        {
            if (IsMatchingKira(controllers[i]))
                return controllers[i];
        }

        return controllers.Length > 0 ? controllers[0] : null;
    }

    bool IsMatchingKira(CharacterKiraController controller)
    {
        return controller != null &&
               (string.IsNullOrWhiteSpace(kiraObjectName) || controller.name == kiraObjectName);
    }
}
