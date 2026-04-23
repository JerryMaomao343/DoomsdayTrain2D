using System.Collections;
using UnityEngine;

public class CharacterConversationDirector : MonoBehaviour
{
    [Header("Debug Input")]
    [SerializeField] private GameInputRouter inputRouter;

    [Header("Character Names")]
    [SerializeField] private string kiraObjectName = "Character_Kira";
    [SerializeField] private string hansObjectName = "Character_Hans";

    [Header("References")]
    [SerializeField] private CharacterActionController kiraActionController;
    [SerializeField] private CharacterActionController hansActionController;
    [SerializeField] private Transform kiraRoot;
    [SerializeField] private Transform hansRoot;
    [SerializeField] private Transform talkPoint;
    [SerializeField] private DialogueBubbleSystem dialogueBubbleSystem;

    [Header("Conversation")]
    [SerializeField] private float speechDuration = 3f;

    private Coroutine conversationRoutine;
    private bool isConversationActive;
    private bool kiraArrived;

    public bool IsConversationActive => isConversationActive;

    void Reset()
    {
        AutoResolveReferences();
    }

    void OnValidate()
    {
        AutoResolveReferences();
        speechDuration = Mathf.Max(0.1f, speechDuration);
    }

    void Awake()
    {
        AutoResolveReferences();
    }

    void Update()
    {
        if (inputRouter == null || !inputRouter.WasConversationTogglePressed())
            return;

        if (isConversationActive)
            EndConversation();
        else
            BeginConversation();
    }

    public void BeginConversation()
    {
        AutoResolveReferences();
        if (!ValidateReferences())
            return;

        EndConversationForInterruption();

        isConversationActive = true;
        kiraArrived = false;
        hansActionController.BeginConversationPose(false, false);

        if (!kiraActionController.RequestConversationMove(talkPoint, HandleKiraArrivedAtTalkPoint))
        {
            EndConversation();
            return;
        }

        conversationRoutine = StartCoroutine(ConversationFlow());
    }

    public void EndConversation()
    {
        EndConversationInternal(true);
    }

    public void EndConversationForInterruption()
    {
        EndConversationInternal(false);
    }

    void EndConversationInternal(bool returnCharactersToPatrol)
    {
        isConversationActive = false;
        kiraArrived = false;

        if (conversationRoutine != null)
        {
            StopCoroutine(conversationRoutine);
            conversationRoutine = null;
        }

        ResolveDialogueBubbleSystem()?.HideCurrent();

        if (returnCharactersToPatrol)
        {
            kiraActionController?.RequestPatrol();
            hansActionController?.RequestPatrol();
        }
        else
        {
            kiraActionController?.CancelCurrentAction(CharacterActionCancelReason.ReplaceAction);
            hansActionController?.CancelCurrentAction(CharacterActionCancelReason.ReplaceAction);
        }
    }

    void HandleKiraArrivedAtTalkPoint()
    {
        kiraArrived = true;
    }

    IEnumerator ConversationFlow()
    {
        while (isConversationActive && !kiraArrived)
            yield return null;

        bool hansSpeaks = Random.value < 0.5f;
        while (isConversationActive)
        {
            ApplyConversationState(hansSpeaks);
            float elapsed = 0f;
            while (isConversationActive && elapsed < speechDuration)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            hansSpeaks = !hansSpeaks;
        }
    }

    void ApplyConversationState(bool hansSpeaks)
    {
        DialogueBubbleSystem bubbles = ResolveDialogueBubbleSystem();
        Sprite expression = bubbles != null ? bubbles.GetRandomExpression() : null;

        if (hansSpeaks)
        {
            bubbles?.ShowForSpeaker(hansRoot, expression);
            hansActionController.BeginConversationPose(true, false);
            kiraActionController.BeginConversationPose(false, false);
            return;
        }

        bubbles?.ShowForSpeaker(kiraRoot, expression);
        kiraActionController.BeginConversationPose(true, Random.value < 0.5f);
        hansActionController.BeginConversationPose(false, false);
    }

    bool ValidateReferences()
    {
        if (kiraActionController == null || hansActionController == null || kiraRoot == null || hansRoot == null)
        {
            Debug.LogWarning("CharacterConversationDirector is missing Kira or Hans action references.", this);
            return false;
        }

        if (talkPoint == null)
        {
            Debug.LogWarning("CharacterConversationDirector is missing TalkPoint.", this);
            return false;
        }

        return true;
    }

    DialogueBubbleSystem ResolveDialogueBubbleSystem()
    {
        if (dialogueBubbleSystem == null)
            dialogueBubbleSystem = DialogueBubbleSystem.GetOrCreate();

        return dialogueBubbleSystem;
    }

    void AutoResolveReferences()
    {
        DoomsdayTrainSceneReferences references = DoomsdayTrainSceneReferences.Active;
        if (references != null)
        {
            if (inputRouter == null)
                inputRouter = references.InputRouter;

            if (kiraRoot == null)
                references.TryGetCharacterRoot(kiraObjectName, out kiraRoot);

            if (hansRoot == null)
                references.TryGetCharacterRoot(hansObjectName, out hansRoot);

            if (talkPoint == null)
                talkPoint = references.TalkPoint;

            if (dialogueBubbleSystem == null)
                dialogueBubbleSystem = references.DialogueBubbleSystem;
        }

        if (kiraActionController == null && kiraRoot != null)
            kiraActionController = kiraRoot.GetComponent<CharacterActionController>();

        if (hansActionController == null && hansRoot != null)
            hansActionController = hansRoot.GetComponent<CharacterActionController>();
    }
}
