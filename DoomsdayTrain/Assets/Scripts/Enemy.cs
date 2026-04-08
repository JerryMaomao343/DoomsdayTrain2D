using UnityEngine;

public class Enemy : MonoBehaviour, IDamageable
{
    [SerializeField] private float maxHp = 100f;
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private TrainController trainController;
    [SerializeField] private GroundScroller groundScroller;

    private float currentHp;

    void Awake()
    {
        currentHp = maxHp;
        CacheReferences();
    }

    void OnEnable()
    {
        currentHp = maxHp;
        EnemyRegistry.Instance?.Register(this);
    }

    void OnDisable()
    {
        EnemyRegistry.Instance?.Unregister(this);
    }

    public void Initialize(TrainController controller, GroundScroller scroller)
    {
        trainController = controller;
        groundScroller = scroller;
    }

    void OnValidate()
    {
        CacheReferences();
    }

    void Update()
    {
        if (trainController == null)
            return;

        Vector3 movement = Vector3.zero;

        if (trainController.IsDeparting && groundScroller != null)
            movement += groundScroller.GetScrollDelta(Time.deltaTime);

        Vector3 target = trainController.GetNearestCarPosition(transform.position);
        Vector3 direction = target - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude > 1f)
        {
            movement += direction.normalized * moveSpeed * Time.deltaTime;
            transform.rotation = Quaternion.LookRotation(direction);
        }

        transform.position += movement;
    }

    public void TakeDamage(float amount)
    {
        currentHp -= amount;
        if (currentHp <= 0f)
            Destroy(gameObject);
    }

    void CacheReferences()
    {
        if (trainController == null)
            trainController = TrainController.Instance;

        if (groundScroller == null && trainController != null)
            groundScroller = trainController.GroundScroller;
    }
}
