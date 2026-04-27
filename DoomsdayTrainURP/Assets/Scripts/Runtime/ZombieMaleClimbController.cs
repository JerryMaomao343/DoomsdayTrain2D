using UnityEngine;

[DisallowMultipleComponent]
public sealed class ZombieMaleClimbController : MonoBehaviour, ICombatPoolCallbacks
{
    private enum ZombieMaleState
    {
        Idle,
        RunToClimbPoint,
        Jumping,
        Latched
    }

    [Header("References")]
    [SerializeField] private Animator targetAnimator;
    [SerializeField] private ZombieClimbPointRegistry climbRegistry;
    [SerializeField] private TrainController trainController;
    [SerializeField] private GroundScroller groundScroller;

    [Header("Movement")]
    [SerializeField] private float runSpeed = 5.5f;
    [SerializeField] private float turnSpeed = 10f;
    [SerializeField] private float jumpTriggerDistance = 3f;
    [SerializeField] private float maxRetargetDistance = 1f;

    [Header("Jump")]
    [SerializeField] private float jumpDuration = 0.55f;
    [SerializeField] private float jumpArcHeight = 1.25f;

    private const string IdleStateName = "Zombie_Idle";
    private const string RunStateName = "Zombie_Run";
    private const string RunJumpStateName = "Zombie_RuningJump";
    private const string ClimbStateName = "Climb";

    private ZombieMaleState currentState;
    private Transform assignedClimbPoint;
    private Transform cachedParentBeforeLatch;
    private Vector3 jumpStartPosition;
    private Quaternion jumpStartRotation;
    private float jumpElapsed;

    public bool IsLatched => currentState == ZombieMaleState.Latched;
    public Transform AssignedClimbPoint => assignedClimbPoint;

    void Reset()
    {
        CacheReferences();
    }

    void OnValidate()
    {
        runSpeed = Mathf.Max(0f, runSpeed);
        turnSpeed = Mathf.Max(0f, turnSpeed);
        jumpTriggerDistance = Mathf.Max(0.05f, jumpTriggerDistance);
        jumpDuration = Mathf.Max(0.05f, jumpDuration);
        jumpArcHeight = Mathf.Max(0f, jumpArcHeight);
        CacheReferences();
    }

    void Awake()
    {
        CacheReferences();
        EnterIdle();
    }

    void OnEnable()
    {
        CacheReferences();
        EnterIdle();
    }

    void Update()
    {
        switch (currentState)
        {
            case ZombieMaleState.RunToClimbPoint:
                UpdateRun();
                break;
            case ZombieMaleState.Jumping:
                UpdateJump();
                break;
            case ZombieMaleState.Latched:
                ValidateLatchedPoint();
                break;
        }
    }

    public void AssignClimbPoint(Transform climbPoint)
    {
        if (climbPoint == null)
            return;

        if (assignedClimbPoint != null && assignedClimbPoint != climbPoint)
            ClearAssignment();

        assignedClimbPoint = climbPoint;
        cachedParentBeforeLatch = transform.parent;
        currentState = ZombieMaleState.RunToClimbPoint;
        PlayState(RunStateName);
    }

    public void ClearAssignment(bool releasePoint = true)
    {
        if (releasePoint && climbRegistry != null && assignedClimbPoint != null)
            climbRegistry.Release(assignedClimbPoint);

        assignedClimbPoint = null;

        if (currentState == ZombieMaleState.Latched)
            transform.SetParent(cachedParentBeforeLatch, true);

        jumpElapsed = 0f;
        EnterIdle();
    }

    public void OnSpawnedFromPool()
    {
        CacheReferences();
        assignedClimbPoint = null;
        jumpElapsed = 0f;
        cachedParentBeforeLatch = null;
        EnterIdle();
    }

    public void OnReturnedToPool()
    {
        ClearAssignment();
    }

    void CacheReferences()
    {
        if (targetAnimator == null)
            targetAnimator = GetComponentInChildren<Animator>(true);

        if (trainController == null)
            trainController = TrainController.Instance;

        if (groundScroller == null && trainController != null)
            groundScroller = trainController.GroundScroller;

        if (climbRegistry == null)
            climbRegistry = FindObjectOfType<ZombieClimbPointRegistry>(true);
    }

    void EnterIdle()
    {
        currentState = ZombieMaleState.Idle;
        PlayState(IdleStateName);
    }

    void UpdateRun()
    {
        if (!EnsureAssignedPoint())
            return;

        if (trainController != null && trainController.IsDeparting && groundScroller != null)
            transform.position += groundScroller.GetScrollDelta(Time.deltaTime);

        Vector3 targetPosition = assignedClimbPoint.position;
        Vector3 flatTarget = targetPosition;
        flatTarget.y = transform.position.y;

        Vector3 toTarget = flatTarget - transform.position;
        toTarget.y = 0f;

        if (toTarget.sqrMagnitude <= jumpTriggerDistance * jumpTriggerDistance)
        {
            BeginJump();
            return;
        }

        Vector3 moveDirection = toTarget.normalized;
        transform.position += moveDirection * (runSpeed * Time.deltaTime);

        Quaternion targetRotation = Quaternion.LookRotation(moveDirection, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
    }

    void BeginJump()
    {
        if (!EnsureAssignedPoint())
            return;

        currentState = ZombieMaleState.Jumping;
        jumpStartPosition = transform.position;
        jumpStartRotation = transform.rotation;
        jumpElapsed = 0f;
        PlayState(RunJumpStateName);
    }

    void UpdateJump()
    {
        if (!EnsureAssignedPoint())
            return;

        jumpElapsed += Time.deltaTime;
        float t = Mathf.Clamp01(jumpElapsed / jumpDuration);

        Vector3 targetPosition = assignedClimbPoint.position;
        Vector3 basePosition = Vector3.Lerp(jumpStartPosition, targetPosition, t);
        basePosition.y += Mathf.Sin(t * Mathf.PI) * jumpArcHeight;
        transform.position = basePosition;
        transform.rotation = Quaternion.Slerp(jumpStartRotation, assignedClimbPoint.rotation, t);

        if (t < 1f)
            return;

        transform.SetParent(assignedClimbPoint, true);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        currentState = ZombieMaleState.Latched;
        PlayState(ClimbStateName);
    }

    void ValidateLatchedPoint()
    {
        if (assignedClimbPoint != null)
            return;

        EnterIdle();
    }

    bool EnsureAssignedPoint()
    {
        if (assignedClimbPoint == null)
        {
            EnterIdle();
            return false;
        }

        if (climbRegistry == null)
            return true;

        if (climbRegistry.IsReservedBy(assignedClimbPoint, this))
            return true;

        if (!climbRegistry.TryReserveNearest(transform.position, this, out Transform newPoint))
        {
            assignedClimbPoint = null;
            EnterIdle();
            return false;
        }

        Vector3 currentPointPosition = assignedClimbPoint.position;
        if ((newPoint.position - currentPointPosition).sqrMagnitude <= maxRetargetDistance * maxRetargetDistance)
        {
            assignedClimbPoint = newPoint;
            return true;
        }

        assignedClimbPoint = newPoint;
        if (currentState == ZombieMaleState.Jumping)
        {
            currentState = ZombieMaleState.RunToClimbPoint;
            PlayState(RunStateName);
        }

        return true;
    }

    void PlayState(string stateName)
    {
        if (targetAnimator == null)
        {
            Debug.LogWarning($"ZombieMaleClimbController on {name} could not find Animator.", this);
            return;
        }

        if (!targetAnimator.HasState(0, Animator.StringToHash(stateName)))
        {
            Debug.LogWarning($"ZombieMaleClimbController could not find animator state '{stateName}' on {targetAnimator.runtimeAnimatorController}.", this);
            return;
        }

        targetAnimator.CrossFade(stateName, 0.08f, 0);
    }
}
