using UnityEngine;
using UnityEngine.AI;

public class CharacterLoopPoseController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Animator characterAnimator;
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private MonoBehaviour[] behavioursToDisable;

    [Header("Pose")]
    [SerializeField] private string loopStateName = "Gaming";
    [SerializeField] private float crossFadeDuration = 0.1f;
    [SerializeField] private bool disableRootMotion = true;
    [SerializeField] private bool disableAgent = true;

    private int loopStateHash;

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
        loopStateHash = Animator.StringToHash(loopStateName);
        ApplyLockdown();
    }

    void OnEnable()
    {
        PlayLoopState(true);
    }

    void Start()
    {
        PlayLoopState(true);
    }

    void Update()
    {
        PlayLoopState(false);
    }

    void ApplyLockdown()
    {
        if (disableRootMotion && characterAnimator != null)
            characterAnimator.applyRootMotion = false;

        if (disableAgent && agent != null)
        {
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.ResetPath();
                agent.isStopped = true;
            }

            agent.velocity = Vector3.zero;
            agent.enabled = false;
        }

        if (behavioursToDisable == null)
            return;

        for (int i = 0; i < behavioursToDisable.Length; i++)
        {
            MonoBehaviour behaviour = behavioursToDisable[i];
            if (behaviour != null && behaviour != this)
                behaviour.enabled = false;
        }
    }

    void PlayLoopState(bool forceRestart)
    {
        if (characterAnimator == null || string.IsNullOrEmpty(loopStateName))
            return;

        AnimatorStateInfo stateInfo = characterAnimator.GetCurrentAnimatorStateInfo(0);
        if (!forceRestart && stateInfo.shortNameHash == loopStateHash)
            return;

        characterAnimator.CrossFade(loopStateName, crossFadeDuration, 0, 0f);
    }

    void CacheReferences()
    {
        if (characterAnimator == null)
            characterAnimator = GetComponentInChildren<Animator>(true);

        if (agent == null)
            agent = GetComponent<NavMeshAgent>();

        if (behavioursToDisable == null || behavioursToDisable.Length == 0)
        {
            CharacterPatrol patrol = GetComponent<CharacterPatrol>();
            CharacterKiraController kiraController = GetComponent<CharacterKiraController>();

            int count = 0;
            if (patrol != null)
                count++;
            if (kiraController != null)
                count++;

            if (count == 0)
                return;

            behavioursToDisable = new MonoBehaviour[count];
            int index = 0;
            if (patrol != null)
                behavioursToDisable[index++] = patrol;
            if (kiraController != null)
                behavioursToDisable[index] = kiraController;
        }
    }
}
