using UnityEngine;

public class Enemy : MonoBehaviour
{
    [SerializeField] private float maxHp = 100f;
    [SerializeField] private float moveSpeed = 5f;

    private float currentHp;
    private GroundScroller groundScroller;

    void Awake()
    {
        currentHp = maxHp;
        groundScroller = FindObjectOfType<GroundScroller>();
    }

    void Update()
    {
        if (TrainController.Instance == null) return;

        Vector3 movement = Vector3.zero;

        if (TrainController.Instance.IsDeparting && groundScroller != null)
            movement += groundScroller.GetScrollDelta(Time.deltaTime);

        Vector3 target = TrainController.Instance.GetNearestCarPosition(transform.position);
        Vector3 dir = target - transform.position;
        dir.y = 0f;

        if (dir.sqrMagnitude > 1f)
        {
            movement += dir.normalized * moveSpeed * Time.deltaTime;
            transform.rotation = Quaternion.LookRotation(dir);
        }

        transform.position += movement;
    }

    public void TakeDamage(float amount)
    {
        currentHp -= amount;
        if (currentHp <= 0f)
            Destroy(gameObject);
    }
}
