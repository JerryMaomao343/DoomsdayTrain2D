using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public enum CharacterActionState
{
    Idle,
    Patrol,
    MoveToActionPoint,
    Conversation,
    Situps,
    WorkTravel,
    Working
}

public enum CharacterActionCancelReason
{
    ReplaceAction,
    WorkRequested,
    ConversationEnded,
    EquipmentReleased,
    Disabled
}

[RequireComponent(typeof(NavMeshAgent))]
public class CharacterActionController : MonoBehaviour, ICharacterWorker, ICharacterWorkController
{
    [Header("References")]
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private Animator characterAnimator;
    [SerializeField] private Renderer trainFloor;
    [SerializeField] private CharacterSelection characterSelection;
    [SerializeField] private Transform meshTransform;

    [Header("Movement")]
    [SerializeField] private float destinationThreshold = 0.35f;
    [SerializeField] private float actionPointArrivalThreshold = 0.08f;
    [SerializeField] private float actionPointStoppingDistance = 0.05f;
    [SerializeField] private float navMeshSampleRadius = 3f;
    [SerializeField] private float floorPadding = 0.35f;
    [SerializeField] private int randomPointAttempts = 20;

    [Header("Animation")]
    [SerializeField] private string idleStateName = "Idle";
    [SerializeField] private string walkStateName = "Walk";
    [SerializeField] private string moveSpeedParameter = "MoveSpeed";
    [SerializeField] private float crossFadeDuration = 0.15f;
    [SerializeField] private float walkCrossFadeDuration = 0.05f;

    [Header("Situps")]
    [SerializeField] private Transform situpsPoint;
    [SerializeField] private string idleToSitupsStateName = "Idle to Situps";
    [SerializeField] private string situpsStateName = "Situps";
    [SerializeField] private string situpsToIdleStateName = "Situps to Idle";
    [SerializeField] private float idleToSitupsDuration = 3.87f;
    [SerializeField] private float situpsToIdleDuration = 4.4f;

    [Header("Conversation")]
    [SerializeField] private string talkingStateName = "FemaleTalking";
    [SerializeField] private string alternateTalkingStateName = "FemaleTalking2";

    [Header("Behavior Queue")]
    [SerializeField] private CharacterBehaviorQueueDefinition defaultBehaviorQueue;

    private CharacterActionState currentAction = CharacterActionState.Idle;
    private Equipment activeEquipment;
    private Transform activeActionPoint;
    private Vector3 actionDestination;
    private Coroutine activeRoutine;
    private Action conversationArrivedCallback;
    private float savedStoppingDistance;
    private bool hasSavedStoppingDistance;
    private int moveSpeedHash;
    private bool hasMoveSpeedParameter;
    private Coroutine behaviorLoopRoutine;
    private CharacterBehaviorActionDefinition currentBehaviorAction;
    private NavMeshPath activePath;
    private int activeCornerIndex;

    public CharacterActionState CurrentAction => currentAction;
    public bool IsWorking => currentAction == CharacterActionState.WorkTravel || currentAction == CharacterActionState.Working;
    public bool HasReservedEquipment => activeEquipment != null;
    public Transform Transform => transform;

    void Reset()
    {
        CacheReferences();
    }

    void OnValidate()
    {
        CacheReferences();
        destinationThreshold = Mathf.Max(0.02f, destinationThreshold);
        actionPointArrivalThreshold = Mathf.Max(0.02f, actionPointArrivalThreshold);
        navMeshSampleRadius = Mathf.Max(0.1f, navMeshSampleRadius);
        randomPointAttempts = Mathf.Max(1, randomPointAttempts);
    }

    void Awake()
    {
        CacheReferences();
        moveSpeedHash = Animator.StringToHash(moveSpeedParameter);
        hasMoveSpeedParameter = HasAnimatorParameter(moveSpeedParameter, AnimatorControllerParameterType.Float);
        activePath = new NavMeshPath();

        if (agent != null)
        {
            agent.updatePosition = false;
            agent.updateRotation = false;
        }
    }

    public void ConfigureSceneReferences(Renderer floorRenderer, Transform situpsTarget)
    {
        if (trainFloor == null)
            trainFloor = floorRenderer;

        if (situpsPoint == null)
            situpsPoint = situpsTarget;
    }

    void Start()
    {
        ForceAgentToNearestNavMesh(transform.position);
        StartBehaviorLoop();
    }

    void Update()
    {
        switch (currentAction)
        {
            case CharacterActionState.Patrol:
                UpdatePatrol();
                break;
            case CharacterActionState.MoveToActionPoint:
            case CharacterActionState.WorkTravel:
                UpdateMoveToActionPoint();
                break;
            case CharacterActionState.Idle:
            case CharacterActionState.Conversation:
            case CharacterActionState.Situps:
            case CharacterActionState.Working:
                SetMoveSpeed(0f);
                break;
        }
    }

    void OnDisable()
    {
        StopBehaviorLoop();
        StopActionRoutine();
        RestoreAgentStoppingDistance();
        StopAgent();
        ReleaseWorkReference(true);
    }

    public void RequestIdle()
    {
        CancelCurrentAction(CharacterActionCancelReason.ReplaceAction);
        currentAction = CharacterActionState.Idle;
        StopAgent();
        PlayState(idleStateName, crossFadeDuration);
        SetMoveSpeed(0f);
    }

    public void RequestPatrol()
    {
        CancelCurrentAction(CharacterActionCancelReason.ReplaceAction);
        currentAction = CharacterActionState.Patrol;

        if (!EnsureAgentOnNavMesh(transform.position))
        {
            RequestIdle();
            return;
        }

        RestoreAgentStoppingDistance();
        if (agent != null && agent.enabled)
            agent.nextPosition = transform.position;
        PlayState(walkStateName, walkCrossFadeDuration);
        if (!PickNextPatrolDestination())
            RequestIdle();
    }

    public void RequestSitups()
    {
        if (situpsPoint == null)
            return;

        CancelCurrentAction(CharacterActionCancelReason.ReplaceAction);
        activeActionPoint = situpsPoint;

        if (!BeginMoveToPoint(situpsPoint, CharacterActionState.MoveToActionPoint))
        {
            RequestIdle();
            return;
        }

        activeRoutine = StartCoroutine(SitupsArrivalRoutine());
    }

    public bool RequestConversationMove(Transform talkPoint, Action onArrived)
    {
        if (talkPoint == null)
            return false;

        StopBehaviorLoop();
        CancelCurrentAction(CharacterActionCancelReason.ReplaceAction);
        conversationArrivedCallback = onArrived;
        activeActionPoint = talkPoint;

        if (!BeginMoveToPoint(talkPoint, CharacterActionState.MoveToActionPoint))
        {
            RequestIdle();
            return false;
        }

        return true;
    }

    public void BeginConversationPose(bool isSpeaking, bool useAlternateTalking)
    {
        if (IsWorking || HasReservedEquipment)
            return;

        StopActionRoutine();
        StopAgent();
        currentAction = CharacterActionState.Conversation;
        SetMoveSpeed(0f);
        PlayState(isSpeaking ? (useAlternateTalking ? alternateTalkingStateName : talkingStateName) : idleStateName, crossFadeDuration);
    }

    public bool AssignWork(Equipment equipment)
    {
        if (equipment == null || equipment.WorkPoint == null)
            return false;

        if (!equipment.TryAssign(this))
            return false;

        StopBehaviorLoop();
        CharacterConversationDirector conversation = FindObjectOfType<CharacterConversationDirector>(true);
        if (conversation != null && conversation.IsConversationActive)
            conversation.EndConversationForInterruption();

        CancelCurrentAction(CharacterActionCancelReason.WorkRequested);
        activeEquipment = equipment;
        activeActionPoint = equipment.WorkPoint;

        DialogueBubbleSystem.TryGetExisting()?.HideCurrent();

        if (!BeginMoveToPoint(equipment.WorkPoint, CharacterActionState.WorkTravel))
        {
            ReleaseWorkReference(true);
            RequestIdle();
            return false;
        }

        return true;
    }

    public void CancelCurrentAction(CharacterActionCancelReason reason)
    {
        StopActionRoutine();
        conversationArrivedCallback = null;
        activeActionPoint = null;
        RestoreAgentStoppingDistance();
        StopAgent();
        SetMoveSpeed(0f);

        if (reason != CharacterActionCancelReason.WorkRequested)
            ReleaseWorkReference(true);

        if (reason == CharacterActionCancelReason.WorkRequested || reason == CharacterActionCancelReason.ReplaceAction)
            DialogueBubbleSystem.TryGetExisting()?.HideCurrent();
    }

    void ICharacterWorker.OnWorkCompleted(Equipment equipment)
    {
        if (activeEquipment == equipment)
            activeEquipment = null;

        if (currentAction == CharacterActionState.WorkTravel || currentAction == CharacterActionState.Working)
        {
            ResumeDefaultBehaviorAfterWork();
            return;
        }

        StartBehaviorLoop();
    }

    void ResumeDefaultBehaviorAfterWork()
    {
        StopActionRoutine();
        conversationArrivedCallback = null;
        activeActionPoint = null;
        RestoreAgentStoppingDistance();
        StopAgent();
        SetMoveSpeed(0f);
        StartBehaviorLoop();
    }

    void UpdatePatrol()
    {
        if (!EnsureAgentOnNavMesh(transform.position))
            return;

        if (!UpdatePathMovement(destinationThreshold))
        {
            if (!PickNextPatrolDestination())
                RequestIdle();
            return;
        }

        if (HasReachedPosition(actionDestination, destinationThreshold))
            PickNextPatrolDestination();

        SetMoveSpeed(1f);
    }

    void UpdateMoveToActionPoint()
    {
        if (!EnsureAgentOnNavMesh(transform.position))
            return;

        if (!UpdatePathMovement(actionPointArrivalThreshold))
        {
            RequestIdle();
            return;
        }

        SetMoveSpeed(1f);

        if (!HasArrivedAtDestination())
            return;

        CompleteActionPointArrival();
    }

    void CompleteActionPointArrival()
    {
        RestoreAgentStoppingDistance();
        StopAgent();
        SnapToActionPointPose();
        SetMoveSpeed(0f);

        if (currentAction == CharacterActionState.WorkTravel)
        {
            currentAction = CharacterActionState.Working;
            PlayState(idleStateName, crossFadeDuration);
            activeEquipment?.NotifyWorkerArrived();
            return;
        }

        if (activeActionPoint == situpsPoint && conversationArrivedCallback == null)
        {
            currentAction = CharacterActionState.Situps;
            PlayState(situpsStateName, crossFadeDuration);
            return;
        }

        Action arrived = conversationArrivedCallback;
        conversationArrivedCallback = null;
        currentAction = CharacterActionState.Conversation;
        PlayState(idleStateName, crossFadeDuration);
        arrived?.Invoke();
    }

    IEnumerator SitupsArrivalRoutine()
    {
        while (currentAction == CharacterActionState.MoveToActionPoint)
            yield return null;

        if (activeActionPoint != situpsPoint)
            yield break;

        currentAction = CharacterActionState.Situps;
        yield return PlayTimedState(idleToSitupsStateName, idleToSitupsDuration);
        PlayState(situpsStateName, crossFadeDuration);
        activeRoutine = null;
    }

    bool BeginMoveToPoint(Transform targetPoint, CharacterActionState travelState)
    {
        if (targetPoint == null || agent == null)
            return false;

        Vector3 origin = meshTransform != null ? meshTransform.position : transform.position;
        if (!EnsureAgentOnNavMesh(origin))
            return false;

        int areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas;
        if (!NavMesh.SamplePosition(targetPoint.position, out NavMeshHit hit, navMeshSampleRadius, areaMask))
            return false;

        if (activePath == null)
            activePath = new NavMeshPath();

        Vector3 startPosition = transform.position;
        if (!NavMesh.SamplePosition(startPosition, out NavMeshHit originHit, navMeshSampleRadius, areaMask))
            return false;

        Vector3 planarTargetPosition = new Vector3(targetPoint.position.x, originHit.position.y, targetPoint.position.z);
        if (!NavMesh.SamplePosition(planarTargetPosition, out hit, navMeshSampleRadius, areaMask))
            return false;

        if (!NavMesh.CalculatePath(originHit.position, hit.position, areaMask, activePath) ||
            activePath.status != NavMeshPathStatus.PathComplete ||
            activePath.corners == null ||
            activePath.corners.Length == 0)
            return false;

        transform.position = originHit.position;
        actionDestination = hit.position;
        currentAction = travelState;
        activeCornerIndex = activePath.corners.Length > 1 ? 1 : 0;
        SaveAgentStoppingDistance();
        if (agent != null && agent.enabled)
            agent.nextPosition = transform.position;

        PlayState(walkStateName, walkCrossFadeDuration);
        SetMoveSpeed(1f);
        return true;
    }

    bool PickNextPatrolDestination()
    {
        if (!TryGetPatrolBounds(out Bounds bounds))
            return false;
        float minX = bounds.min.x + floorPadding;
        float maxX = bounds.max.x - floorPadding;
        float minZ = bounds.min.z + floorPadding;
        float maxZ = bounds.max.z - floorPadding;
        if (minX >= maxX || minZ >= maxZ)
            return false;

        for (int i = 0; i < randomPointAttempts; i++)
        {
            Vector3 candidate = new Vector3(UnityEngine.Random.Range(minX, maxX), bounds.center.y, UnityEngine.Random.Range(minZ, maxZ));
            int areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas;
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, navMeshSampleRadius, areaMask))
                continue;

            if (!bounds.Contains(new Vector3(hit.position.x, bounds.center.y, hit.position.z)))
                continue;

            actionDestination = hit.position;
            if (BuildPathToCurrentDestination(destinationThreshold))
                return true;
        }

        return false;
    }

    bool TryGetPatrolBounds(out Bounds bounds)
    {
        if (trainFloor != null)
        {
            bounds = trainFloor.bounds;
            return true;
        }

        TrainCarObserver ownerCar = GetComponentInParent<TrainCarObserver>();
        if (ownerCar != null && TryBuildBoundsFromRenderers(ownerCar.GetComponentsInChildren<Renderer>(true), out bounds))
            return true;

        bounds = default;
        return false;
    }

    static bool TryBuildBoundsFromRenderers(Renderer[] renderers, out Bounds bounds)
    {
        bounds = default;
        bool hasBounds = false;

        if (renderers == null)
            return false;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.enabled)
                continue;

            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return hasBounds;
    }

    bool HasArrivedAtDestination()
    {
        return HasReachedPosition(actionDestination, actionPointArrivalThreshold);
    }

    void SnapToActionPointPose()
    {
        transform.position = actionDestination;
        if (activeActionPoint != null)
            transform.rotation = Quaternion.Euler(0f, activeActionPoint.eulerAngles.y, 0f);

        if (agent != null && agent.enabled)
            agent.nextPosition = transform.position;
    }

    bool UpdatePathMovement(float stoppingThreshold)
    {
        if (activePath == null || activePath.corners == null || activePath.corners.Length == 0)
            return false;

        float moveSpeed = agent != null ? Mathf.Max(0.01f, agent.speed) : 2f;
        float rotateSpeed = agent != null ? Mathf.Max(1f, agent.angularSpeed) : 360f;
        float step = moveSpeed * Time.deltaTime;

        while (activeCornerIndex < activePath.corners.Length)
        {
            Vector3 corner = activePath.corners[activeCornerIndex];
            corner.y = transform.position.y;
            Vector3 toCorner = corner - transform.position;
            toCorner.y = 0f;

            if (toCorner.sqrMagnitude <= stoppingThreshold * stoppingThreshold)
            {
                activeCornerIndex++;
                continue;
            }

            Vector3 direction = toCorner.normalized;
            Vector3 nextPosition = transform.position + direction * Mathf.Min(step, toCorner.magnitude);
            int areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas;
            if (NavMesh.SamplePosition(nextPosition, out NavMeshHit hit, navMeshSampleRadius, areaMask))
                nextPosition = hit.position;

            transform.position = nextPosition;
            if (agent != null && agent.enabled)
                agent.nextPosition = nextPosition;

            if (direction.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, rotateSpeed * Time.deltaTime);
            }

            return true;
        }

        return true;
    }

    bool EnsureAgentOnNavMesh(Vector3 preferredPosition)
    {
        if (agent == null || !agent.isActiveAndEnabled)
            return false;

        if (agent.isOnNavMesh)
        {
            agent.nextPosition = transform.position;
            return true;
        }

        Vector3 sampleOrigin = meshTransform != null ? meshTransform.position : preferredPosition;
        if (ForceAgentToNearestNavMesh(sampleOrigin))
            return true;

        return ForceAgentToNearestNavMesh(preferredPosition);
    }

    bool ForceAgentToNearestNavMesh(Vector3 preferredPosition)
    {
        if (agent == null || !agent.isActiveAndEnabled)
            return false;

        if (!NavMesh.SamplePosition(preferredPosition, out NavMeshHit hit, navMeshSampleRadius, agent.areaMask))
            return false;

        transform.position = hit.position;
        if (agent != null && agent.enabled)
            agent.nextPosition = hit.position;
        return true;
    }

    void StopAgent()
    {
        if (agent == null || !agent.isActiveAndEnabled)
            return;

        activeCornerIndex = 0;
        agent.nextPosition = transform.position;
    }

    void SaveAgentStoppingDistance()
    {
        if (agent == null || hasSavedStoppingDistance)
            return;

        savedStoppingDistance = agent.stoppingDistance;
        hasSavedStoppingDistance = true;
    }

    void RestoreAgentStoppingDistance()
    {
        if (agent == null || !hasSavedStoppingDistance)
            return;

        agent.stoppingDistance = savedStoppingDistance;
        hasSavedStoppingDistance = false;
    }

    void ReleaseWorkReference(bool forceReleaseEquipment)
    {
        if (activeEquipment == null)
            return;

        if (forceReleaseEquipment)
            activeEquipment.ForceRelease();

        activeEquipment = null;
    }

    void StopActionRoutine()
    {
        if (activeRoutine == null)
            return;

        StopCoroutine(activeRoutine);
        activeRoutine = null;
    }

    IEnumerator PlayTimedState(string stateName, float duration)
    {
        PlayState(stateName, crossFadeDuration);
        if (duration > 0f)
            yield return new WaitForSeconds(duration);
        else
            yield return null;
    }

    void PlayState(string stateName, float duration)
    {
        if (characterAnimator == null || string.IsNullOrEmpty(stateName))
            return;

        int stateHash = Animator.StringToHash(stateName);
        if (characterAnimator.HasState(0, stateHash))
            characterAnimator.CrossFadeInFixedTime(stateHash, duration, 0, 0f);
    }

    void SetMoveSpeed(float value)
    {
        if (characterAnimator != null && hasMoveSpeedParameter)
            characterAnimator.SetFloat(moveSpeedHash, value);
    }

    float GetNormalizedAgentSpeed()
    {
        return currentAction == CharacterActionState.Patrol ||
               currentAction == CharacterActionState.MoveToActionPoint ||
               currentAction == CharacterActionState.WorkTravel
            ? 1f
            : 0f;
    }

    bool HasAnimatorParameter(string parameterName, AnimatorControllerParameterType parameterType)
    {
        if (characterAnimator == null || string.IsNullOrEmpty(parameterName))
            return false;

        AnimatorControllerParameter[] parameters = characterAnimator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].type == parameterType && parameters[i].name == parameterName)
                return true;
        }

        return false;
    }

    void CacheReferences()
    {
        if (agent == null)
            agent = GetComponent<NavMeshAgent>();

        if (characterAnimator == null)
            characterAnimator = GetComponentInChildren<Animator>(true);

        if (characterSelection == null)
            characterSelection = GetComponent<CharacterSelection>();

        if (meshTransform == null)
            meshTransform = transform.Find("Mesh");

        DoomsdayTrainSceneReferences references = DoomsdayTrainSceneReferences.Active;
        if (references != null)
        {
            if (trainFloor == null)
                trainFloor = references.TrainFloorRenderer;

            if (situpsPoint == null)
                situpsPoint = references.SitupsPoint;
        }

        if (defaultBehaviorQueue == null && characterSelection != null && characterSelection.ProfileData != null)
            defaultBehaviorQueue = characterSelection.ProfileData.DefaultBehaviorQueue;
    }

    void StartBehaviorLoop()
    {
        StopBehaviorLoop();
        CacheReferences();

        if (defaultBehaviorQueue == null || defaultBehaviorQueue.Actions == null || defaultBehaviorQueue.Actions.Length == 0)
        {
            RequestIdle();
            return;
        }

        behaviorLoopRoutine = StartCoroutine(BehaviorLoopRoutine());
    }

    void StopBehaviorLoop()
    {
        if (behaviorLoopRoutine == null)
            return;

        StopCoroutine(behaviorLoopRoutine);
        behaviorLoopRoutine = null;
        currentBehaviorAction = null;
    }

    IEnumerator BehaviorLoopRoutine()
    {
        CharacterBehaviorActionDefinition[] actions = defaultBehaviorQueue.Actions;
        int index = 0;

        while (actions != null && actions.Length > 0)
        {
            if (index >= actions.Length)
            {
                if (!defaultBehaviorQueue.Loop)
                    yield break;

                index = 0;
            }

            CharacterBehaviorActionDefinition action = actions[index++];
            if (action == null)
                continue;

            currentBehaviorAction = action;
            RunBehaviorAction(action);

            float endTime = Time.time + action.Duration;
            while (Time.time < endTime)
            {
                if (IsWorking || HasReservedEquipment)
                    yield break;

                yield return null;
            }
        }

        behaviorLoopRoutine = null;
    }

    void RunBehaviorAction(CharacterBehaviorActionDefinition action)
    {
        switch (action.ActionType)
        {
            case CharacterBehaviorActionType.Patrol:
                RequestPatrol();
                break;
            case CharacterBehaviorActionType.Situps:
                RequestSitups();
                break;
            case CharacterBehaviorActionType.Conversation:
            {
                CharacterConversationDirector conversation = FindObjectOfType<CharacterConversationDirector>(true);
                if (conversation != null)
                    conversation.BeginConversation();
                else
                    RequestIdle();
                break;
            }
            default:
                RequestIdle();
                break;
        }
    }

    bool BuildPathToCurrentDestination(float stopThreshold)
    {
        if (activePath == null)
            activePath = new NavMeshPath();

        Vector3 origin = meshTransform != null ? meshTransform.position : transform.position;
        int areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas;
        if (!NavMesh.SamplePosition(origin, out NavMeshHit originHit, navMeshSampleRadius, areaMask))
            return false;

        if (!NavMesh.SamplePosition(actionDestination, out NavMeshHit destinationHit, navMeshSampleRadius, areaMask))
            return false;

        if (!NavMesh.CalculatePath(originHit.position, destinationHit.position, areaMask, activePath) ||
            activePath.status != NavMeshPathStatus.PathComplete ||
            activePath.corners == null ||
            activePath.corners.Length == 0)
            return false;

        transform.position = originHit.position;
        actionDestination = destinationHit.position;
        activeCornerIndex = activePath.corners.Length > 1 ? 1 : 0;
        if (agent != null && agent.enabled)
            agent.nextPosition = transform.position;
        return true;
    }

    bool HasReachedPosition(Vector3 destination, float threshold)
    {
        Vector3 offset = destination - transform.position;
        offset.y = 0f;
        return offset.sqrMagnitude <= threshold * threshold;
    }
}
