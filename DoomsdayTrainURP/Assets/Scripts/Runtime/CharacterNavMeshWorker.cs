using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class CharacterNavMeshWorker : MonoBehaviour, ICharacterWorker, ICharacterWorkController
{
    [Header("References")]
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private Animator characterAnimator;
    [SerializeField] private MonoBehaviour[] behavioursToSuspend;

    [Header("Movement")]
    [SerializeField] private float navMeshSampleRadius = 3f;
    [SerializeField] private float arrivalThreshold = 0.1f;
    [SerializeField] private float stoppingDistance = 0.05f;

    [Header("Animation")]
    [SerializeField] private string idleStateName = "Idle";
    [SerializeField] private string walkStateName = "Walk";
    [SerializeField] private string moveSpeedParameter = "MoveSpeed";
    [SerializeField] private float crossFadeDuration = 0.15f;
    [SerializeField] private float walkCrossFadeDuration = 0.05f;

    private readonly List<MonoBehaviour> suspendedBehaviours = new List<MonoBehaviour>();
    private readonly List<bool> suspendedStates = new List<bool>();

    private Equipment activeEquipment;
    private bool movingToWork;
    private bool controlsAcquired;
    private int moveSpeedHash;
    private bool hasMoveSpeedParameter;
    private NavMeshPath activePath;
    private int activeCornerIndex;

    public Transform Transform => transform;
    public bool HasActiveAssignment => activeEquipment != null;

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
        activePath = new NavMeshPath();
    }

    void Update()
    {
        if (!movingToWork || activeEquipment == null)
            return;

        if (!UpdatePathMovement())
        {
            CancelWork("CharacterNavMeshWorker could not follow the NavMesh path to the WorkPoint.");
            return;
        }

        SetMoveSpeed(GetNormalizedSpeed());

        if (!HasArrived())
            return;

        CompleteArrival();
    }

    public bool AssignWork(Equipment equipment)
    {
        if (equipment == null || equipment.WorkPoint == null)
            return false;

        if (!equipment.TryAssign(this))
            return false;

        activeEquipment = equipment;
        CharacterActionCoordinator.InterruptForAction(transform, CharacterActionKind.Work);
        AcquireControl();

        if (!BeginMove(equipment.WorkPoint))
        {
            CancelWork("CharacterNavMeshWorker could not find a reachable WorkPoint on the NavMesh.");
            return false;
        }

        return true;
    }

    void ICharacterWorker.OnWorkCompleted(Equipment equipment)
    {
        if (activeEquipment == equipment)
            activeEquipment = null;

        movingToWork = false;
        RestoreControl();
        PlayState(idleStateName, crossFadeDuration);
        SetMoveSpeed(0f);
    }

    void AcquireControl()
    {
        if (controlsAcquired)
            return;

        suspendedBehaviours.Clear();
        suspendedStates.Clear();

        MonoBehaviour[] targets = behavioursToSuspend;
        if (targets == null || targets.Length == 0)
        {
            List<MonoBehaviour> autoTargets = new List<MonoBehaviour>();
            CharacterPatrol patrol = GetComponent<CharacterPatrol>();
            if (patrol != null)
                autoTargets.Add(patrol);

            CharacterKiraController kiraController = GetComponent<CharacterKiraController>();
            if (kiraController != null)
                autoTargets.Add(kiraController);

            CharacterLoopPoseController loopPose = GetComponent<CharacterLoopPoseController>();
            if (loopPose != null)
                autoTargets.Add(loopPose);

            targets = autoTargets.ToArray();
        }

        for (int i = 0; i < targets.Length; i++)
        {
            MonoBehaviour behaviour = targets[i];
            if (behaviour == null || behaviour == this)
                continue;

            suspendedBehaviours.Add(behaviour);
            suspendedStates.Add(behaviour.enabled);
            behaviour.enabled = false;
        }

        if (agent != null)
        {
            agent.enabled = true;
            agent.updatePosition = false;
            agent.updateRotation = false;
            agent.nextPosition = transform.position;
        }

        controlsAcquired = true;
    }

    void RestoreControl()
    {
        if (agent != null && agent.enabled)
        {
            if (agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
                agent.velocity = Vector3.zero;
                agent.nextPosition = transform.position;
            }
        }

        for (int i = 0; i < suspendedBehaviours.Count; i++)
        {
            MonoBehaviour behaviour = suspendedBehaviours[i];
            if (behaviour != null)
                behaviour.enabled = suspendedStates[i];
        }

        suspendedBehaviours.Clear();
        suspendedStates.Clear();
        controlsAcquired = false;
    }

    bool BeginMove(Transform targetPoint)
    {
        if (targetPoint == null)
            return false;

        Vector3 startPosition = transform.position;
        int areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas;

        if (activePath == null)
            activePath = new NavMeshPath();

        NavMeshHit originHit;
        if (!NavMesh.SamplePosition(startPosition, out originHit, navMeshSampleRadius, areaMask))
            return false;

        NavMeshHit targetHit;
        if (!NavMesh.SamplePosition(targetPoint.position, out targetHit, navMeshSampleRadius, areaMask))
            return false;

        if (!NavMesh.CalculatePath(originHit.position, targetHit.position, areaMask, activePath) ||
            activePath.status != NavMeshPathStatus.PathComplete ||
            activePath.corners == null ||
            activePath.corners.Length == 0)
            return false;

        transform.position = originHit.position;
        activeCornerIndex = activePath.corners.Length > 1 ? 1 : 0;

        if (agent != null && agent.enabled)
            agent.nextPosition = transform.position;

        movingToWork = true;
        PlayState(walkStateName, walkCrossFadeDuration);
        return true;
    }

    bool HasArrived()
    {
        Vector3 targetPosition = activeEquipment != null && activeEquipment.WorkPoint != null
            ? activeEquipment.WorkPoint.position
            : transform.position;

        NavMeshHit hit;
        int areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas;
        if (NavMesh.SamplePosition(targetPosition, out hit, navMeshSampleRadius, areaMask))
            targetPosition = hit.position;

        Vector3 offset = targetPosition - transform.position;
        offset.y = 0f;
        return offset.sqrMagnitude <= arrivalThreshold * arrivalThreshold;
    }

    void CompleteArrival()
    {
        movingToWork = false;
        activeCornerIndex = 0;

        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
            agent.velocity = Vector3.zero;
            agent.nextPosition = transform.position;
        }

        if (activeEquipment != null && activeEquipment.WorkPoint != null)
        {
            NavMeshHit hit;
            Vector3 targetPosition = activeEquipment.WorkPoint.position;
            int areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas;
            if (NavMesh.SamplePosition(targetPosition, out hit, navMeshSampleRadius, areaMask))
                targetPosition = hit.position;

            transform.position = targetPosition;
            if (agent != null && agent.enabled)
                agent.nextPosition = targetPosition;

            Vector3 euler = activeEquipment.WorkPoint.eulerAngles;
            transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
        }

        SetMoveSpeed(0f);
        PlayState(idleStateName, crossFadeDuration);
        activeEquipment.NotifyWorkerArrived();
    }

    void CancelWork(string warning)
    {
        if (!string.IsNullOrEmpty(warning))
            Debug.LogWarning(warning, this);

        movingToWork = false;
        activeCornerIndex = 0;

        if (activeEquipment != null)
        {
            activeEquipment.ForceRelease();
            activeEquipment = null;
        }

        RestoreControl();
        PlayState(idleStateName, crossFadeDuration);
        SetMoveSpeed(0f);
    }

    float GetNormalizedSpeed()
    {
        if (!movingToWork)
            return 0f;

        float maxSpeed = agent != null && agent.speed > 0.01f ? agent.speed : 1f;
        return Mathf.Clamp01(maxSpeed <= 0.01f ? 0f : 1f);
    }

    void SetMoveSpeed(float value)
    {
        if (characterAnimator != null && hasMoveSpeedParameter)
            characterAnimator.SetFloat(moveSpeedHash, value);
    }

    void PlayState(string stateName, float duration)
    {
        if (characterAnimator == null || string.IsNullOrEmpty(stateName))
            return;

        characterAnimator.CrossFade(stateName, duration, 0);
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
    }

    bool UpdatePathMovement()
    {
        if (activePath.corners == null || activePath.corners.Length == 0)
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

            if (toCorner.sqrMagnitude <= stoppingDistance * stoppingDistance)
            {
                activeCornerIndex++;
                continue;
            }

            Vector3 direction = toCorner.normalized;
            Vector3 nextPosition = transform.position + direction * Mathf.Min(step, toCorner.magnitude);

            NavMeshHit hit;
            int areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas;
            if (NavMesh.SamplePosition(nextPosition, out hit, navMeshSampleRadius, areaMask))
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
}
