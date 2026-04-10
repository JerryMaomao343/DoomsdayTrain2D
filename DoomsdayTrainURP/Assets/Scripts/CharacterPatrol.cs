using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class CharacterPatrol : MonoBehaviour
{
    [Header("Patrol")]
    [SerializeField] private float destinationThreshold = 0.5f;
    [SerializeField] private float waitMin = 1f;
    [SerializeField] private float waitMax = 3f;

    [Header("NavMesh")]
    [SerializeField] private float navMeshSnapRadius = 4f;
    [SerializeField] private float navMeshRetryDelay = 0.5f;

    [SerializeField] private Transform meshTransform;

    [Header("Animation")]
    [SerializeField] private Animator characterAnimator;
    [SerializeField] private string moveSpeedParameter = "MoveSpeed";
    [SerializeField] private float movementThreshold = 0.05f;
    [SerializeField] private float animationDampTime = 0.1f;

    private NavMeshAgent agent;
    private int moveSpeedHash;
    private Vector3 pointA;
    private Vector3 pointB;
    private bool movingToB;
    private float waitTimer;
    private bool waiting;
    private bool patrolStarted;
    private bool hasPatrolPoints;
    private float navMeshRetryTimer;
    private bool missingNavMeshLogged;

    void Reset()
    {
        CacheReferences();
    }

    void OnValidate()
    {
        CacheReferences();
        moveSpeedHash = Animator.StringToHash(moveSpeedParameter);
    }

    void Awake()
    {
        CacheReferences();
        moveSpeedHash = Animator.StringToHash(moveSpeedParameter);
    }

    void Start()
    {
        movingToB = true;
        RefreshPatrolPoints();
        TryStartPatrol();
    }

    void Update()
    {
        RefreshPatrolPoints();

        if (!TryStartPatrol())
        {
            UpdateAnimation();
            return;
        }

        if (waiting)
        {
            waitTimer -= Time.deltaTime;
            if (waitTimer <= 0f)
            {
                waiting = false;
                movingToB = !movingToB;
                SetDestination(movingToB ? pointB : pointA);
            }
        }
        else if (!agent.pathPending && agent.remainingDistance <= destinationThreshold)
        {
            waiting = true;
            waitTimer = Random.Range(waitMin, waitMax);
        }

        UpdateAgentMovement();
        UpdateAnimation();
    }

    bool TryStartPatrol()
    {
        if (!hasPatrolPoints || agent == null)
            return false;

        if (!EnsureAgentOnNavMesh())
            return false;

        if (patrolStarted)
            return true;

        patrolStarted = SetDestination(movingToB ? pointB : pointA);
        waiting = false;
        return patrolStarted;
    }

    bool EnsureAgentOnNavMesh()
    {
        if (agent == null || !agent.isActiveAndEnabled)
            return false;

        if (agent.isOnNavMesh)
        {
            missingNavMeshLogged = false;
            return true;
        }

        if (navMeshRetryTimer > 0f)
        {
            navMeshRetryTimer -= Time.deltaTime;
            return false;
        }

        Vector3 sampleOrigin = transform.position;
        if (meshTransform != null)
            sampleOrigin = meshTransform.position;

        if (NavMesh.SamplePosition(sampleOrigin, out NavMeshHit hit, navMeshSnapRadius, agent.areaMask))
        {
            transform.position = hit.position;
            if (agent.Warp(hit.position) || agent.isOnNavMesh)
            {
                missingNavMeshLogged = false;
                return true;
            }
        }

        if (!missingNavMeshLogged)
        {
            Debug.LogWarning($"Character '{name}' could not find a NavMesh within {navMeshSnapRadius} units.", this);
            missingNavMeshLogged = true;
        }

        navMeshRetryTimer = navMeshRetryDelay;
        return false;
    }

    bool SetDestination(Vector3 target)
    {
        if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh)
            return false;

        if (!NavMesh.SamplePosition(target, out NavMeshHit hit, navMeshSnapRadius, agent.areaMask))
            hit.position = target;

        return agent.SetDestination(hit.position);
    }

    void UpdateAgentMovement()
    {
        if (agent == null || !agent.isOnNavMesh)
            return;

        if (!waiting && !agent.pathPending && agent.desiredVelocity.sqrMagnitude > 0.0001f)
        {
            Vector3 candidatePosition = agent.nextPosition + agent.desiredVelocity * Time.deltaTime;
            if (NavMesh.SamplePosition(candidatePosition, out NavMeshHit hit, navMeshSnapRadius, agent.areaMask))
                agent.nextPosition = hit.position;
            else
                agent.nextPosition = candidatePosition;
        }

        transform.position = agent.nextPosition;

        Vector3 forward = agent.desiredVelocity;
        forward.y = 0f;
        if (forward.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, agent.angularSpeed * Time.deltaTime);
        }
    }

    void UpdateAnimation()
    {
        if (characterAnimator == null)
            return;

        float movementSpeed = 0f;
        if (agent != null && agent.isOnNavMesh && !waiting)
            movementSpeed = Mathf.Max(agent.velocity.magnitude, agent.desiredVelocity.magnitude);

        if (movementSpeed < movementThreshold)
            movementSpeed = 0f;

        float normalizedSpeed = agent != null && agent.speed > 0.01f
            ? Mathf.Clamp01(movementSpeed / agent.speed)
            : movementSpeed;

        characterAnimator.SetFloat(moveSpeedHash, normalizedSpeed, animationDampTime, Time.deltaTime);
    }

    void RefreshPatrolPoints()
    {
        if (TrainController.Instance == null)
        {
            hasPatrolPoints = false;
            return;
        }

        pointA = TrainController.Instance.FirstCarPosition;
        pointB = TrainController.Instance.LastCarPosition;
        hasPatrolPoints = true;
    }

    void CacheReferences()
    {
        moveSpeedHash = Animator.StringToHash(moveSpeedParameter);

        if (agent == null)
            agent = GetComponent<NavMeshAgent>();

        if (agent != null)
        {
            agent.updatePosition = false;
            agent.updateRotation = false;
        }

        if (meshTransform == null)
            meshTransform = transform.Find("Mesh");
        
        if (characterAnimator == null && meshTransform != null)
            characterAnimator = meshTransform.GetComponentInChildren<Animator>(true);
    }
}
