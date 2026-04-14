using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class CharacterConversationDirector : MonoBehaviour
{
    private struct BehaviourRestoreState
    {
        public Behaviour Behaviour;
        public bool WasEnabled;
    }

    [Header("Input")]
    [SerializeField] private KeyCode toggleKey = KeyCode.F5;

    [Header("Character Names")]
    [SerializeField] private string kiraObjectName = "Character_Kira";
    [SerializeField] private string hansObjectName = "Character_Hans";
    [SerializeField] private string talkPointObjectName = "TalkPoint";

    [Header("Resolved References")]
    [SerializeField] private Transform kiraRoot;
    [SerializeField] private Animator kiraAnimator;
    [SerializeField] private NavMeshAgent kiraAgent;
    [SerializeField] private CharacterKiraController kiraController;
    [SerializeField] private CharacterPatrol kiraPatrol;
    [SerializeField] private Transform hansRoot;
    [SerializeField] private Animator hansAnimator;
    [SerializeField] private NavMeshAgent hansAgent;
    [SerializeField] private CharacterKiraController hansController;
    [SerializeField] private CharacterPatrol hansPatrol;
    [SerializeField] private CharacterLoopPoseController hansLoopPoseController;
    [SerializeField] private Transform talkPoint;
    [SerializeField] private DialogueBubbleSystem dialogueBubbleSystem;

    [Header("Conversation")]
    [SerializeField] private float destinationTolerance = 0.08f;
    [SerializeField] private float conversationStoppingDistance = 0.05f;
    [SerializeField] private float navMeshSampleRadius = 4f;
    [SerializeField] private float speechDurationMin = 1.8f;
    [SerializeField] private float speechDurationMax = 3.2f;

    [Header("State Names")]
    [SerializeField] private string idleStateName = "Idle";
    [SerializeField] private string walkStateName = "Walk";
    [SerializeField] private string hansTalkingStateName = "MaleTalking";
    [SerializeField] private string kiraTalkingStateName = "FemaleTalking";
    [SerializeField] private string kiraAltTalkingStateName = "FemaleTalking2";
    [SerializeField] private string moveSpeedParameter = "MoveSpeed";
    [SerializeField] private float crossFadeDuration = 0.15f;

    private readonly List<BehaviourRestoreState> restoreStates = new List<BehaviourRestoreState>(6);

    private Coroutine conversationRoutine;
    private bool isConversationActive;
    private float kiraOriginalStoppingDistance;
    private bool hasKiraStoppingDistance;
    private int moveSpeedHash;
    private bool kiraHasMoveSpeedParameter;
    private bool hansHasMoveSpeedParameter;

    void Reset()
    {
        AutoResolveReferences();
    }

    void OnValidate()
    {
        AutoResolveReferences();
        speechDurationMax = Mathf.Max(speechDurationMin, speechDurationMax);
        destinationTolerance = Mathf.Max(0.02f, destinationTolerance);
        conversationStoppingDistance = Mathf.Clamp(conversationStoppingDistance, 0f, destinationTolerance);
        navMeshSampleRadius = Mathf.Max(0.1f, navMeshSampleRadius);
    }

    void Awake()
    {
        AutoResolveReferences();
        CacheAnimatorParameters();
    }

    void Start()
    {
        WarmupConversationAnimations(kiraAnimator, walkStateName, idleStateName, kiraTalkingStateName, kiraAltTalkingStateName);
        WarmupConversationAnimations(hansAnimator, idleStateName, hansTalkingStateName);
    }

    void Update()
    {
        if (!Input.GetKeyDown(toggleKey))
            return;

        if (isConversationActive)
            EndConversation();
        else
            BeginConversation();
    }

    void BeginConversation()
    {
        AutoResolveReferences();
        if (!ValidateReferences())
            return;

        EndConversation(false);

        ResetAnimatorPlayback(kiraAnimator);
        ResetAnimatorPlayback(hansAnimator);
        isConversationActive = true;
        conversationRoutine = StartCoroutine(ConversationFlow());
    }

    void EndConversation()
    {
        EndConversation(true);
    }

    void EndConversation(bool restoreBehaviours)
    {
        isConversationActive = false;

        if (conversationRoutine != null)
        {
            StopCoroutine(conversationRoutine);
            conversationRoutine = null;
        }

        StopAgent(kiraAgent, kiraRoot);
        StopAgent(hansAgent, hansRoot);
        RestoreKiraStoppingDistance();
        ResetAnimatorPlayback(kiraAnimator);
        ResetAnimatorPlayback(hansAnimator);
        SetConversationMoveSpeed(kiraAnimator, kiraHasMoveSpeedParameter, 0f);
        SetConversationMoveSpeed(hansAnimator, hansHasMoveSpeedParameter, 0f);
        ResolveDialogueBubbleSystem()?.HideCurrent();

        PlayState(kiraAnimator, idleStateName);
        PlayState(hansAnimator, idleStateName);

        if (restoreBehaviours)
        {
            RestoreBehaviours();
            ForceIdleOnRestoredControllers();
        }
    }

    IEnumerator ConversationFlow()
    {
        SaveAndDisableBehaviours();

        if (!MoveAgentToNearestNavMesh(kiraAgent, kiraRoot))
        {
            Debug.LogWarning("CharacterConversationDirector could not place Kira onto the NavMesh for conversation.", this);
            EndConversation();
            yield break;
        }

        Vector3 destination = talkPoint.position;
        if (!TrySampleOnNavMesh(destination, kiraAgent, out destination))
        {
            Debug.LogWarning("CharacterConversationDirector could not find a valid conversation destination for Kira.", this);
            EndConversation();
            yield break;
        }

        destination.y = kiraRoot.position.y;
        NavMeshPath path = new NavMeshPath();
        if (!NavMesh.CalculatePath(kiraAgent.nextPosition, destination, kiraAgent.areaMask, path) ||
            path.status != NavMeshPathStatus.PathComplete)
        {
            Debug.LogWarning("CharacterConversationDirector could not build a complete NavMesh path for Kira conversation.", this);
            EndConversation();
            yield break;
        }

        SaveKiraStoppingDistance();
        kiraAgent.stoppingDistance = conversationStoppingDistance;
        kiraAgent.isStopped = false;
        kiraAgent.ResetPath();
        kiraAgent.nextPosition = kiraRoot.position;

        if (!kiraAgent.SetPath(path))
        {
            Debug.LogWarning("CharacterConversationDirector failed to assign the NavMesh path for conversation.", this);
            EndConversation();
            yield break;
        }

        SetConversationMoveSpeed(kiraAnimator, kiraHasMoveSpeedParameter, 1f);
        PlayState(kiraAnimator, walkStateName);
        PlayState(hansAnimator, idleStateName);
        SetConversationMoveSpeed(hansAnimator, hansHasMoveSpeedParameter, 0f);

        while (isConversationActive)
        {
            UpdateAgentTransformAndRotation(kiraAgent, kiraRoot);
            SetConversationMoveSpeed(kiraAnimator, kiraHasMoveSpeedParameter, GetNormalizedAgentSpeed(kiraAgent));

            if (HasArrivedAtConversationDestination(kiraAgent, kiraRoot, destination))
                break;

            yield return null;
        }

        if (!isConversationActive)
            yield break;

        SnapToTalkPointPose(destination);

        StopAgent(kiraAgent, kiraRoot);
        RestoreKiraStoppingDistance();
        SetConversationMoveSpeed(kiraAnimator, kiraHasMoveSpeedParameter, 0f);

        bool hansSpeaks = Random.value < 0.5f;
        while (isConversationActive)
        {
            ApplyConversationState(hansSpeaks);
            float duration = Random.Range(speechDurationMin, speechDurationMax);
            float elapsed = 0f;

            while (isConversationActive && elapsed < duration)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            hansSpeaks = !hansSpeaks;
        }
    }

    void ApplyConversationState(bool hansSpeaks)
    {
        DialogueBubbleSystem bubbleSystem = ResolveDialogueBubbleSystem();
        Sprite expression = bubbleSystem != null ? bubbleSystem.GetRandomExpression() : null;

        if (hansSpeaks)
        {
            SetConversationMoveSpeed(kiraAnimator, kiraHasMoveSpeedParameter, 0f);
            SetConversationMoveSpeed(hansAnimator, hansHasMoveSpeedParameter, 0f);
            bubbleSystem?.ShowForSpeaker(hansRoot, expression);
            PlayState(hansAnimator, hansTalkingStateName);
            PlayState(kiraAnimator, idleStateName);
            return;
        }

        SetConversationMoveSpeed(kiraAnimator, kiraHasMoveSpeedParameter, 0f);
        SetConversationMoveSpeed(hansAnimator, hansHasMoveSpeedParameter, 0f);
        string kiraState = Random.value < 0.5f ? kiraTalkingStateName : kiraAltTalkingStateName;
        bubbleSystem?.ShowForSpeaker(kiraRoot, expression);
        PlayState(kiraAnimator, kiraState);
        PlayState(hansAnimator, idleStateName);
    }

    void SaveAndDisableBehaviours()
    {
        restoreStates.Clear();

        CaptureAndDisable(kiraController);
        CaptureAndDisable(kiraPatrol);
        CaptureAndDisable(hansController);
        CaptureAndDisable(hansPatrol);
        CaptureAndDisable(hansLoopPoseController);
    }

    void RestoreBehaviours()
    {
        for (int i = 0; i < restoreStates.Count; i++)
        {
            BehaviourRestoreState state = restoreStates[i];
            if (state.Behaviour != null)
                state.Behaviour.enabled = state.WasEnabled;
        }

        restoreStates.Clear();
    }

    void ForceIdleOnRestoredControllers()
    {
        if (kiraController != null)
        {
            // Kira's debug hotkeys should always come back after conversation ends.
            kiraController.enabled = true;
            kiraController.ForceIdleImmediate();
        }

        if (hansController != null && hansController.enabled)
            hansController.ForceIdleImmediate();
    }

    void CaptureAndDisable(Behaviour behaviour)
    {
        if (behaviour == null)
            return;

        BehaviourRestoreState state;
        state.Behaviour = behaviour;
        state.WasEnabled = behaviour.enabled;
        restoreStates.Add(state);
        behaviour.enabled = false;
    }

    void PlayState(Animator animator, string stateName)
    {
        if (animator == null || string.IsNullOrEmpty(stateName))
            return;

        animator.CrossFade(stateName, crossFadeDuration, 0, 0f);
    }

    bool HasReached(Vector3 currentPosition, Vector3 destination, float tolerance)
    {
        Vector3 delta = destination - currentPosition;
        delta.y = 0f;
        return delta.sqrMagnitude <= tolerance * tolerance;
    }

    bool HasArrivedAtConversationDestination(NavMeshAgent agent, Transform actor, Vector3 destination)
    {
        if (agent == null || actor == null)
            return false;

        if (agent.pathPending)
            return false;

        if (agent.hasPath && agent.remainingDistance > destinationTolerance)
            return false;

        return HasReached(actor.position, destination, destinationTolerance);
    }

    float GetNormalizedAgentSpeed(NavMeshAgent agent)
    {
        if (agent == null || !agent.isActiveAndEnabled)
            return 0f;

        if (agent.pathPending)
            return 1f;

        if (agent.hasPath && agent.remainingDistance > agent.stoppingDistance + 0.01f)
            return 1f;

        if (agent.desiredVelocity.sqrMagnitude > 0.0001f)
            return 1f;

        return 0f;
    }

    void SnapToTalkPointPose(Vector3 destination)
    {
        if (kiraRoot == null)
            return;

        kiraRoot.position = destination;
        if (talkPoint != null)
        {
            Vector3 euler = talkPoint.eulerAngles;
            kiraRoot.rotation = Quaternion.Euler(0f, euler.y, 0f);
        }

        if (kiraAgent != null && kiraAgent.isActiveAndEnabled)
        {
            kiraAgent.Warp(destination);
            kiraAgent.nextPosition = destination;
        }
    }

    bool MoveAgentToNearestNavMesh(NavMeshAgent agent, Transform actor)
    {
        if (agent == null || actor == null || !agent.isActiveAndEnabled)
            return false;

        if (agent.isOnNavMesh)
        {
            agent.nextPosition = actor.position;
            return true;
        }

        if (!TrySampleOnNavMesh(actor.position, agent, out Vector3 snappedPosition))
            return false;

        actor.position = snappedPosition;
        agent.Warp(snappedPosition);
        agent.nextPosition = snappedPosition;
        return agent.isOnNavMesh;
    }

    bool TrySampleOnNavMesh(Vector3 position, NavMeshAgent agent, out Vector3 result)
    {
        int areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas;
        if (NavMesh.SamplePosition(position, out NavMeshHit hit, navMeshSampleRadius, areaMask))
        {
            result = hit.position;
            return true;
        }

        result = position;
        return false;
    }

    void UpdateAgentTransformAndRotation(NavMeshAgent agent, Transform actor)
    {
        if (agent == null || actor == null || !agent.isActiveAndEnabled)
            return;

        actor.position = agent.nextPosition;

        Vector3 forward = agent.desiredVelocity;
        forward.y = 0f;
        if (forward.sqrMagnitude <= 0.0001f)
            return;

        Quaternion targetRotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
        actor.rotation = Quaternion.RotateTowards(actor.rotation, targetRotation, agent.angularSpeed * Time.deltaTime);
    }

    void StopAgent(NavMeshAgent agent, Transform actor)
    {
        if (agent == null || actor == null || !agent.isActiveAndEnabled)
            return;

        if (agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
            agent.velocity = Vector3.zero;
            agent.nextPosition = actor.position;
        }
    }

    void SaveKiraStoppingDistance()
    {
        if (kiraAgent == null || hasKiraStoppingDistance)
            return;

        kiraOriginalStoppingDistance = kiraAgent.stoppingDistance;
        hasKiraStoppingDistance = true;
    }

    void RestoreKiraStoppingDistance()
    {
        if (kiraAgent == null || !hasKiraStoppingDistance)
            return;

        kiraAgent.stoppingDistance = kiraOriginalStoppingDistance;
        hasKiraStoppingDistance = false;
    }

    bool ValidateReferences()
    {
        if (kiraRoot == null || hansRoot == null)
        {
            Debug.LogWarning("CharacterConversationDirector could not find Kira or Hans in the scene.", this);
            return false;
        }

        if (talkPoint == null)
        {
            Debug.LogWarning("CharacterConversationDirector could not find TalkPoint in the scene.", this);
            return false;
        }

        if (kiraAnimator == null || hansAnimator == null)
        {
            Debug.LogWarning("CharacterConversationDirector is missing one or more Animator references.", this);
            return false;
        }

        if (kiraAgent == null || hansAgent == null)
        {
            Debug.LogWarning("CharacterConversationDirector is missing one or more NavMeshAgent references.", this);
            return false;
        }

        return true;
    }

    void CacheAnimatorParameters()
    {
        moveSpeedHash = Animator.StringToHash(moveSpeedParameter);
        kiraHasMoveSpeedParameter = HasAnimatorParameter(kiraAnimator, moveSpeedParameter, AnimatorControllerParameterType.Float);
        hansHasMoveSpeedParameter = HasAnimatorParameter(hansAnimator, moveSpeedParameter, AnimatorControllerParameterType.Float);
    }

    bool HasAnimatorParameter(Animator animator, string parameterName, AnimatorControllerParameterType parameterType)
    {
        if (animator == null || string.IsNullOrEmpty(parameterName))
            return false;

        AnimatorControllerParameter[] parameters = animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].type == parameterType && parameters[i].name == parameterName)
                return true;
        }

        return false;
    }

    void SetConversationMoveSpeed(Animator animator, bool hasParameter, float value)
    {
        if (animator == null || !hasParameter)
            return;

        animator.SetFloat(moveSpeedHash, value);
    }

    void ResetAnimatorPlayback(Animator animator)
    {
        if (animator == null)
            return;

        animator.speed = 1f;
        animator.Update(0f);
    }

    void WarmupConversationAnimations(Animator animator, params string[] stateNames)
    {
        if (animator == null || !animator.isActiveAndEnabled)
            return;

        ResetAnimatorPlayback(animator);

        for (int i = 0; i < stateNames.Length; i++)
        {
            string stateName = stateNames[i];
            if (string.IsNullOrEmpty(stateName))
                continue;

            int stateHash = Animator.StringToHash(stateName);
            if (!animator.HasState(0, stateHash))
                continue;

            animator.Play(stateHash, 0, 0f);
            animator.Update(0f);
        }

        int idleHash = Animator.StringToHash(idleStateName);
        if (animator.HasState(0, idleHash))
        {
            animator.Play(idleHash, 0, 0f);
            animator.Update(0f);
        }

        if (animator == kiraAnimator)
            SetConversationMoveSpeed(animator, kiraHasMoveSpeedParameter, 0f);
        else if (animator == hansAnimator)
            SetConversationMoveSpeed(animator, hansHasMoveSpeedParameter, 0f);
    }

    DialogueBubbleSystem ResolveDialogueBubbleSystem()
    {
        if (dialogueBubbleSystem == null)
            dialogueBubbleSystem = DialogueBubbleSystem.GetOrCreate();

        return dialogueBubbleSystem;
    }

    void AutoResolveReferences()
    {
        if (kiraRoot == null)
            kiraRoot = FindCharacterRoot(kiraObjectName);

        if (hansRoot == null)
            hansRoot = FindCharacterRoot(hansObjectName);

        if (talkPoint == null)
            talkPoint = FindSceneTransform(talkPointObjectName);

        if (kiraRoot != null)
        {
            if (kiraAnimator == null)
                kiraAnimator = kiraRoot.GetComponentInChildren<Animator>(true);
            if (kiraAgent == null)
                kiraAgent = kiraRoot.GetComponent<NavMeshAgent>();
            if (kiraController == null)
                kiraController = kiraRoot.GetComponent<CharacterKiraController>();
            if (kiraPatrol == null)
                kiraPatrol = kiraRoot.GetComponent<CharacterPatrol>();
        }

        if (hansRoot != null)
        {
            if (hansAnimator == null)
                hansAnimator = hansRoot.GetComponentInChildren<Animator>(true);
            if (hansAgent == null)
                hansAgent = hansRoot.GetComponent<NavMeshAgent>();
            if (hansController == null)
                hansController = hansRoot.GetComponent<CharacterKiraController>();
            if (hansPatrol == null)
                hansPatrol = hansRoot.GetComponent<CharacterPatrol>();
            if (hansLoopPoseController == null)
                hansLoopPoseController = hansRoot.GetComponent<CharacterLoopPoseController>();
        }

        if (dialogueBubbleSystem == null)
            dialogueBubbleSystem = DialogueBubbleSystem.TryGetExisting();

        CacheAnimatorParameters();
    }

    Transform FindCharacterRoot(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return null;

        GameObject exactMatch = GameObject.Find(objectName);
        if (exactMatch != null)
            return exactMatch.transform;

        CharacterSelection[] selections = FindObjectsOfType<CharacterSelection>(true);
        for (int i = 0; i < selections.Length; i++)
        {
            CharacterSelection selection = selections[i];
            if (selection != null && selection.name == objectName)
                return selection.transform;
        }

        return null;
    }

    Transform FindSceneTransform(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return null;

        GameObject exactMatch = GameObject.Find(objectName);
        return exactMatch != null ? exactMatch.transform : null;
    }
}
