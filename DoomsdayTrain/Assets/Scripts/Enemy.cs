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

        // 火车启动后，敌人随地面一起向后移动（模拟火车离开）
        if (TrainController.Instance.IsDeparting)
        {
            if (groundScroller != null)
                transform.position += Vector3.back * groundScroller.scrollSpeed * Time.deltaTime;
            return;
        }

        Vector3 target = TrainController.Instance.GetNearestCarPosition(transform.position);
        Vector3 dir = target - transform.position;
        dir.y = 0f;

        if (dir.sqrMagnitude > 1f)
        {
            transform.position += dir.normalized * moveSpeed * Time.deltaTime;
            transform.rotation = Quaternion.LookRotation(dir);
        }
    }

    public void TakeDamage(float amount)
    {
        currentHp -= amount;
        if (currentHp <= 0f)
            Destroy(gameObject);
    }
}
