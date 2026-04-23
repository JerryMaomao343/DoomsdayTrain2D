using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public enum KiraCharacterState
{
    Idle,
    Walk,
    Situps,
    Sit,
    Working
}

[RequireComponent(typeof(NavMeshAgent))]
public class CharacterKiraController : MonoBehaviour, ICharacterWorker, ICharacterWorkController
{
    private enum KiraPoseStage
    {
        Standing,
        MovingToChair,
        ChairStandToSit,
        ChairSitting,
        ChairSitToStand,
        MovingToSitups,
        SitupsEntry,
        SitupsLoop,
        SitupsExit,
        MovingToWork,
        Working
    }

    [Header("References")]
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private Animator characterAnimator;
    [SerializeField] private Renderer trainFloor;
    [SerializeField] private Transform sitPoint;
    [SerializeField] private Transform situpsPoint;

    [Header("Debug Input")]
    [SerializeField] private GameInputRouter inputRouter;
    [SerializeField] private bool debugInputEnabled = true;

    [Header("Movement")]
    [SerializeField] private KiraCharacterState initialState = KiraCharacterState.Idle;
    [SerializeField] private float destinationThreshold = 0.35f;
    [SerializeField] private float actionPointArrivalThreshold = 0.08f;
    [SerializeField] private float actionPointStoppingDistance = 0.05f;
    [SerializeField] private float navMeshSampleRadius = 2f;
    [SerializeField] private float floorPadding = 0.35f;
    [SerializeField] private int randomPointAttempts = 20;

    [Header("Animation")]
    [SerializeField] private string idleStateName = "Idle";
    [SerializeField] private string walkStateName = "Walk";
    [SerializeField] private string moveSpeedParameter = "MoveSpeed";
    [SerializeField] private float crossFadeDuration = 0.15f;
    [SerializeField] private float walkStartCrossFadeDuration = 0.02f;

    [Header("Chair Sit Animation")]
    [SerializeField] private string standToSitStateName = "Stand to Sit";
    [SerializeField] private string sittingStateName = "Sitting";
    [SerializeField] private string sitToStandStateName = "Sit to Stand";
    [SerializeField] private float standToSitDuration = 2.23f;
    [SerializeField] private float sitToStandDuration = 2.27f;

    [Header("Situps Animation")]
    [SerializeField] private string idleToSitupsStateName = "Idle to Situps";
    [SerializeField] private string situpsStateName = "Situps";
    [SerializeField] private string situpsToIdleStateName = "Situps to Idle";
    [SerializeField] private float idleToSitupsDuration = 3.87f;
    [SerializeField] private float situpsToIdleDuration = 4.4f;

    private KiraCharacterState currentState = (KiraCharacterState)(-1);
    private KiraPoseStage poseStage = KiraPoseStage.Standing;
    private int moveSpeedHash;
    private bool hasMoveSpeedParameter;
    private Vector3 actionDestination;
    private Transform activeActionPoint;
    private float savedAgentStoppingDistance;
    private bool hasSavedAgentStoppingDistance;
    private Coroutine sequenceRoutine;
    private Equipment activeEquipment;

    public KiraCharacterState CurrentState => currentState;

    void Reset()
    {
        CacheReferences();
    }

    void OnValidate()
    {
        CacheReferences();
    }

    void Awake()
    {
        CacheReferences();
        moveSpeedHash = Animator.StringToHash(moveSpeedParameter);
        hasMoveSpeedParameter = HasAnimatorParameter(moveSpeedParameter, AnimatorControllerParameterType.Float);

        if (agent != null)
        {
            agent.updatePosition = false;
            agent.updateRotation = false;
        }
    }

    void Start()
    {
        EnsureAgentOnNavMesh(transform.position);
        SetState(initialState);
    }

    void Update()
    {
        if (debugInputEnabled)
            HandleDebugInput();

        switch (currentState)
        {
            case KiraCharacterState.Walk:
                if (poseStage == KiraPoseStage.Standing)
                    UpdateWalk();
                else
                    SetMoveSpeed(0f);
                break;
            case KiraCharacterState.Sit:
            case KiraCharacterState.Situps:
                if (poseStage == KiraPoseStage.MovingToChair || poseStage == KiraPoseStage.MovingToSitups)
                    UpdateMoveToActionPoint();
                else
                    SetMoveSpeed(0f);
                break;
            case KiraCharacterState.Working:
                if (poseStage == KiraPoseStage.MovingToWork)
                    UpdateMoveToWorkPoint();
                else
                    SetMoveSpeed(0f);
                break;
            case KiraCharacterState.Idle:
                SetMoveSpeed(0f);
                break;
        }
    }

    public void SetState(KiraCharacterState state)
    {
        if (currentState == state)
            return;

        currentState = state;

        switch (currentState)
        {
            case KiraCharacterState.Idle:
                EnterIdle();
                break;
            case KiraCharacterState.Walk:
                EnterWalk();
                break;
            case KiraCharacterState.Situps:
                EnterSitups();
                break;
            case KiraCharacterState.Sit:
                EnterSit();
                break;
        }
    }

    public void ForceIdleImmediate()
    {
        ReleaseActiveEquipment();
        currentState = KiraCharacterState.Idle;
        EnterIdleImmediate();
    }

    public bool AssignWork(Equipment equipment)
    {
        if (equipment == null || equipment.WorkPoint == null)
            return false;

        if (!equipment.TryAssign(this))
            return false;

        activeEquipment = equipment;
        currentState = KiraCharacterState.Working;

        if (NeedsExitSequence())
        {
            StartWorkExitThenMove();
            return true;
        }

        BeginMoveToWork();
        return true;
    }

    Transform ICharacterWorker.Transform => transform;

    void ICharacterWorker.OnWorkCompleted(Equipment equipment)
    {
        if (activeEquipment == equipment)
            activeEquipment = null;

        if (currentState == KiraCharacterState.Working)
        {
            currentState = (KiraCharacterState)(-1);
            SetState(KiraCharacterState.Walk);
        }
    }

    void BeginMoveToWork()
    {
        if (activeEquipment == null ||
            !TryBeginMoveToPoint(activeEquipment.WorkPoint, KiraPoseStage.MovingToWork,
                "CharacterKiraController could not find a reachable WorkPoint on the NavMesh."))
            return;

        PlayState(walkStateName, walkStartCrossFadeDuration);
    }

    void StartWorkExitThenMove()
    {
        StopSequence();
        sequenceRoutine = StartCoroutine(WorkExitRoutine());
    }

    System.Collections.IEnumerator WorkExitRoutine()
    {
        StopAgent();
        SetMoveSpeed(0f);

        if (IsSitupsStage())
        {
            SnapToActionPointPose();
            poseStage = KiraPoseStage.SitupsExit;
            yield return PlayTimedState(situpsToIdleStateName, situpsToIdleDuration);
        }
        else if (IsChairStage())
        {
            SnapToActionPointPose();
            poseStage = KiraPoseStage.ChairSitToStand;
            yield return PlayTimedState(sitToStandStateName, sitToStandDuration);
        }

        poseStage = KiraPoseStage.Standing;
        activeActionPoint = null;
        ForceAgentToNearestNavMesh(transform.position);
        sequenceRoutine = null;

        BeginMoveToWork();
    }

    void UpdateMoveToWorkPoint()
    {
        if (agent == null || !agent.isActiveAndEnabled)
            return;

        if (!agent.isOnNavMesh && !EnsureAgentOnNavMesh(transform.position))
            return;

        ApplyAgentMotion();
        SetMoveSpeed(GetNormalizedAgentSpeed());

        if (!HasArrivedAtDestination())
            return;

        CompleteWorkArrival();
    }

    void CompleteWorkArrival()
    {
        RestoreAgentStoppingDistance();
        StopAgent();
        SnapToActionPointPose();
        SetMoveSpeed(0f);

        poseStage = KiraPoseStage.Working;
        PlayState(idleStateName);

        if (activeEquipment != null)
            activeEquipment.NotifyWorkerArrived();
    }

    void HandleDebugInput()
    {
        if (inputRouter == null)
            return;

        if (inputRouter.WasKiraDebugStatePressed(KiraCharacterState.Walk))
            SetState(KiraCharacterState.Walk);
        else if (inputRouter.WasKiraDebugStatePressed(KiraCharacterState.Situps))
            SetState(KiraCharacterState.Situps);
        else if (inputRouter.WasKiraDebugStatePressed(KiraCharacterState.Idle))
            SetState(KiraCharacterState.Idle);
        else if (inputRouter.WasKiraDebugStatePressed(KiraCharacterState.Sit))
            SetState(KiraCharacterState.Sit);
    }

    void EnterIdle()
    {
        if (NeedsExitSequence())
        {
            StartExitSequence(KiraCharacterState.Idle);
            return;
        }

        EnterIdleImmediate();
    }

    void EnterWalk()
    {
        if (NeedsExitSequence())
        {
            StartExitSequence(KiraCharacterState.Walk);
            return;
        }

        EnterWalkImmediate();
    }

    void EnterSit()
    {
        if (poseStage == KiraPoseStage.ChairSitting)
            return;

        if (NeedsExitSequence())
        {
            StartExitSequence(KiraCharacterState.Sit);
            return;
        }

        BeginMoveToChair();
    }

    void EnterSitups()
    {
        if (poseStage == KiraPoseStage.SitupsLoop)
            return;

        if (NeedsExitSequence())
        {
            StartExitSequence(KiraCharacterState.Situps);
            return;
        }

        BeginMoveToSitups();
    }

    void EnterIdleImmediate()
    {
        StopSequence();
        poseStage = KiraPoseStage.Standing;
        activeActionPoint = null;
        RestoreAgentStoppingDistance();
        StopAgent();
        SetMoveSpeed(0f);
        PlayState(idleStateName);
    }

    void EnterWalkImmediate()
    {
        StopSequence();
        poseStage = KiraPoseStage.Standing;
        activeActionPoint = null;
        RestoreAgentStoppingDistance();

        if (!ForceAgentToNearestNavMesh(transform.position))
        {
            SwitchToIdleFallback("CharacterKiraController could not place the character on the NavMesh for Walk.");
            return;
        }

        agent.isStopped = false;
        PlayState(walkStateName, walkStartCrossFadeDuration);
        PickNextWalkDestination();
    }

    void BeginMoveToChair()
    {
        if (!TryBeginMoveToPoint(sitPoint, KiraPoseStage.MovingToChair, "CharacterKiraController could not find a reachable SitPoint on the NavMesh."))
            return;

        PlayState(walkStateName, walkStartCrossFadeDuration);
    }

    void BeginMoveToSitups()
    {
        if (!TryBeginMoveToPoint(situpsPoint, KiraPoseStage.MovingToSitups, "CharacterKiraController could not find a reachable SitupsPoint on the NavMesh."))
            return;

        PlayState(walkStateName, walkStartCrossFadeDuration);
    }

    void UpdateWalk()
    {
        if (agent == null || !agent.isActiveAndEnabled)
            return;

        if (!agent.isOnNavMesh && !EnsureAgentOnNavMesh(transform.position))
            return;

        if (!agent.pathPending && (!agent.hasPath || agent.remainingDistance <= destinationThreshold))
            PickNextWalkDestination();

        ApplyAgentMotion();
        SetMoveSpeed(GetNormalizedAgentSpeed());
    }

    void UpdateMoveToActionPoint()
    {
        if (agent == null || !agent.isActiveAndEnabled)
            return;

        if (!agent.isOnNavMesh && !EnsureAgentOnNavMesh(transform.position))
            return;

        ApplyAgentMotion();
        SetMoveSpeed(GetNormalizedAgentSpeed());

        if (!HasArrivedAtDestination())
            return;

        if (poseStage == KiraPoseStage.MovingToChair)
            CompleteChairArrival();
        else if (poseStage == KiraPoseStage.MovingToSitups)
            CompleteSitupsArrival();
    }

    bool PickNextWalkDestination()
    {
        if (agent == null || trainFloor == null || !agent.isOnNavMesh)
            return false;

        Bounds bounds = trainFloor.bounds;
        float minX = bounds.min.x + floorPadding;
        float maxX = bounds.max.x - floorPadding;
        float minZ = bounds.min.z + floorPadding;
        float maxZ = bounds.max.z - floorPadding;
        if (minX >= maxX || minZ >= maxZ)
            return false;

        for (int i = 0; i < randomPointAttempts; i++)
        {
            Vector3 candidate = new Vector3(
                Random.Range(minX, maxX),
                bounds.center.y,
                Random.Range(minZ, maxZ));

            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, navMeshSampleRadius, agent.areaMask))
                continue;

            if (!bounds.Contains(new Vector3(hit.position.x, bounds.center.y, hit.position.z)))
                continue;

            if (agent.SetDestination(hit.position))
                return true;
        }

        return false;
    }

    bool TryBeginMoveToPoint(Transform targetPoint, KiraPoseStage movingStage, string warning)
    {
        if (targetPoint == null)
        {
            SwitchToIdleFallback(warning);
            return false;
        }

        StopSequence();

        if (!EnsureAgentOnNavMesh(transform.position))
        {
            SwitchToIdleFallback(warning);
            return false;
        }

        if (!NavMesh.SamplePosition(targetPoint.position, out NavMeshHit hit, navMeshSampleRadius, agent.areaMask))
        {
            SwitchToIdleFallback(warning);
            return false;
        }

        actionDestination = hit.position;
        activeActionPoint = targetPoint;
        NavMeshPath path = new NavMeshPath();
        if (!NavMesh.CalculatePath(agent.nextPosition, actionDestination, agent.areaMask, path) ||
            path.status != NavMeshPathStatus.PathComplete)
        {
            SwitchToIdleFallback(warning);
            return false;
        }

        agent.isStopped = false;
        agent.ResetPath();
        agent.nextPosition = transform.position;
        SaveAgentStoppingDistance();
        agent.stoppingDistance = Mathf.Min(savedAgentStoppingDistance, actionPointStoppingDistance);

        if (!agent.SetPath(path))
        {
            RestoreAgentStoppingDistance();
            SwitchToIdleFallback(warning);
            return false;
        }

        poseStage = movingStage;
        return true;
    }

    void CompleteChairArrival()
    {
        RestoreAgentStoppingDistance();
        StopAgent();
        SnapToActionPointPose();
        StartChairSitSequence();
    }

    void CompleteSitupsArrival()
    {
        RestoreAgentStoppingDistance();
        StopAgent();
        SnapToActionPointPose();
        StartSitupsSequence();
    }

    void StartChairSitSequence()
    {
        StopSequence();
        sequenceRoutine = StartCoroutine(ChairSitSequence());
    }

    IEnumerator ChairSitSequence()
    {
        StopAgent();
        SetMoveSpeed(0f);
        SnapToActionPointPose();

        poseStage = KiraPoseStage.ChairStandToSit;
        yield return PlayTimedState(standToSitStateName, standToSitDuration);

        poseStage = KiraPoseStage.ChairSitting;
        SnapToActionPointPose();
        SetMoveSpeed(0f);
        PlayState(sittingStateName);
        sequenceRoutine = null;
    }

    void StartSitupsSequence()
    {
        StopSequence();
        sequenceRoutine = StartCoroutine(SitupsSequence());
    }

    IEnumerator SitupsSequence()
    {
        StopAgent();
        SetMoveSpeed(0f);
        SnapToActionPointPose();

        poseStage = KiraPoseStage.SitupsEntry;
        yield return PlayTimedState(idleToSitupsStateName, idleToSitupsDuration);

        poseStage = KiraPoseStage.SitupsLoop;
        SnapToActionPointPose();
        SetMoveSpeed(0f);
        PlayState(situpsStateName);
        sequenceRoutine = null;
    }

    void StartExitSequence(KiraCharacterState nextState)
    {
        StopSequence();
        sequenceRoutine = StartCoroutine(ExitSequence(nextState));
    }

    IEnumerator ExitSequence(KiraCharacterState nextState)
    {
        StopAgent();
        SetMoveSpeed(0f);

        if (IsSitupsStage())
        {
            SnapToActionPointPose();
            poseStage = KiraPoseStage.SitupsExit;
            yield return PlayTimedState(situpsToIdleStateName, situpsToIdleDuration);
        }
        else if (IsChairStage())
        {
            SnapToActionPointPose();
            poseStage = KiraPoseStage.ChairSitToStand;
            yield return PlayTimedState(sitToStandStateName, sitToStandDuration);
        }

        poseStage = KiraPoseStage.Standing;
        activeActionPoint = null;
        ForceAgentToNearestNavMesh(transform.position);
        sequenceRoutine = null;

        if (nextState == KiraCharacterState.Walk)
            EnterWalkImmediate();
        else if (nextState == KiraCharacterState.Sit)
            BeginMoveToChair();
        else if (nextState == KiraCharacterState.Situps)
            BeginMoveToSitups();
        else
            EnterIdleImmediate();
    }

    IEnumerator PlayTimedState(string stateName, float duration)
    {
        PlayState(stateName);
        if (duration > 0f)
            yield return new WaitForSeconds(duration);
        else
            yield return null;
    }

    bool NeedsExitSequence()
    {
        return IsChairStage() || IsSitupsStage();
    }

    bool IsChairStage()
    {
        return poseStage == KiraPoseStage.ChairStandToSit ||
               poseStage == KiraPoseStage.ChairSitting ||
               poseStage == KiraPoseStage.ChairSitToStand;
    }

    bool IsSitupsStage()
    {
        return poseStage == KiraPoseStage.SitupsEntry ||
               poseStage == KiraPoseStage.SitupsLoop ||
               poseStage == KiraPoseStage.SitupsExit;
    }

    void StopSequence()
    {
        if (sequenceRoutine == null)
            return;

        StopCoroutine(sequenceRoutine);
        sequenceRoutine = null;
    }

    bool HasArrivedAtDestination()
    {
        if (agent == null || agent.pathPending)
            return false;

        if (agent.hasPath && agent.remainingDistance > actionPointArrivalThreshold)
            return false;

        Vector3 flatOffset = actionDestination - transform.position;
        flatOffset.y = 0f;
        return flatOffset.magnitude <= actionPointArrivalThreshold;
    }

    void SnapToActionPointPose()
    {
        if (activeActionPoint == null)
            return;

        Quaternion targetRotation = Quaternion.Euler(0f, activeActionPoint.eulerAngles.y, 0f);
        transform.position = actionDestination;
        transform.rotation = targetRotation;
    }

    void ApplyAgentMotion()
    {
        transform.position = agent.nextPosition;

        Vector3 forward = agent.desiredVelocity;
        forward.y = 0f;
        if (forward.sqrMagnitude <= 0.0001f)
            return;

        Quaternion targetRotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, agent.angularSpeed * Time.deltaTime);
    }

    bool EnsureAgentOnNavMesh(Vector3 preferredPosition)
    {
        if (agent == null || !agent.isActiveAndEnabled)
            return false;

        if (agent.isOnNavMesh)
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
        agent.Warp(hit.position);
        agent.nextPosition = hit.position;
        return agent.isOnNavMesh;
    }

    void StopAgent()
    {
        if (agent == null || !agent.isActiveAndEnabled)
            return;

        if (agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
            agent.velocity = Vector3.zero;
            agent.nextPosition = transform.position;
        }
    }

    void SwitchToIdleFallback(string warning)
    {
        if (!string.IsNullOrEmpty(warning))
            Debug.LogWarning(warning, this);

        ReleaseActiveEquipment();
        RestoreAgentStoppingDistance();
        currentState = KiraCharacterState.Idle;
        EnterIdleImmediate();
    }

    void ReleaseActiveEquipment()
    {
        if (activeEquipment == null)
            return;

        activeEquipment.ForceRelease();
        activeEquipment = null;
    }

    void SaveAgentStoppingDistance()
    {
        if (agent == null || hasSavedAgentStoppingDistance)
            return;

        savedAgentStoppingDistance = agent.stoppingDistance;
        hasSavedAgentStoppingDistance = true;
    }

    void RestoreAgentStoppingDistance()
    {
        if (agent == null || !hasSavedAgentStoppingDistance)
            return;

        agent.stoppingDistance = savedAgentStoppingDistance;
        hasSavedAgentStoppingDistance = false;
    }

    void PlayState(string stateName)
    {
        PlayState(stateName, crossFadeDuration);
    }

    void PlayState(string stateName, float transitionDuration)
    {
        if (characterAnimator == null || string.IsNullOrEmpty(stateName))
            return;

        characterAnimator.CrossFade(stateName, transitionDuration, 0);
    }

    void SetMoveSpeed(float value)
    {
        if (characterAnimator != null && hasMoveSpeedParameter)
            characterAnimator.SetFloat(moveSpeedHash, value);
    }

    float GetNormalizedAgentSpeed()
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
        DoomsdayTrainSceneReferences references = DoomsdayTrainSceneReferences.Active;
        if (references != null)
        {
            if (inputRouter == null)
                inputRouter = references.InputRouter;

            if (trainFloor == null)
                trainFloor = references.TrainFloorRenderer;

            if (sitPoint == null || sitPoint.name == "SitupsPoint")
                sitPoint = references.SitPoint;

            if (situpsPoint == null || situpsPoint.name == "SitPoint")
                situpsPoint = references.SitupsPoint;
        }

        if (agent == null)
            agent = GetComponent<NavMeshAgent>();

        if (characterAnimator == null)
            characterAnimator = GetComponentInChildren<Animator>(true);
    }
}
