using UnityEngine;

/// <summary>
/// 让地面沿Z轴向后持续移动并循环，制造火车前进的视觉效果。
/// </summary>
public class GroundScroller : MonoBehaviour
{
    [Header("滚动设置")]
    [Tooltip("地面移动速度（米/秒）")]
    public float scrollSpeed = 15f;

    [Tooltip("单段铁轨长度，移动超过此距离后回弹")]
    public float segmentLength = 44.18f;

    private Vector3 startPos;

    void Start()
    {
        startPos = transform.position;
    }

    void Update()
    {
        transform.Translate(Vector3.forward * scrollSpeed * Time.deltaTime, Space.World);

        // 当移动超过一个段长度时，回弹一个段长度实现无缝循环
        float moved = transform.position.z - startPos.z;
        if (moved >= segmentLength)
        {
            Vector3 pos = transform.position;
            pos.z -= segmentLength;
            transform.position = pos;
        }
    }
}
