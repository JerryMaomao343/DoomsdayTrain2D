using UnityEngine;
using DG.Tweening;

/// <summary>
/// 两组车厢震动：
/// 1) 底噪 - 持续的微弱Perlin噪声位移+旋转，幅度可调为0关闭
/// 2) 随机颠簸 - 不规则间隔触发一次较明显的震动晃动，模拟过轨缝/颠簸
/// </summary>
public class TrainCarShake : MonoBehaviour
{
    [Header("=== 底噪（持续） ===")]
    [Tooltip("持续位移噪声幅度，设为0可关闭")]
    public float noisePositionAmount = 0.01f;
    [Tooltip("持续旋转噪声幅度（度），设为0可关闭")]
    public float noiseRotationAmount = 0.15f;
    [Tooltip("噪声变化速度")]
    public float noiseSpeed = 3f;

    [Header("=== 随机颠簸 ===")]
    [Tooltip("颠簸位移强度")]
    public float bumpPositionStrength = 0.06f;
    [Tooltip("颠簸旋转强度（度）")]
    public float bumpRotationStrength = 0.8f;
    [Tooltip("颠簸持续时间（秒）")]
    public float bumpDuration = 0.25f;
    [Tooltip("两次颠簸最小间隔（秒）")]
    public float bumpIntervalMin = 1.5f;
    [Tooltip("两次颠簸最大间隔（秒）")]
    public float bumpIntervalMax = 4f;

    private Vector3 baseLocalPos;
    private Vector3 baseLocalRot;
    private float noiseOffsetX;
    private float noiseOffsetY;
    private float noiseOffsetZ;
    private float nextBumpTime;
    private bool isBumping;

    void Start()
    {
        baseLocalPos = transform.localPosition;
        baseLocalRot = transform.localEulerAngles;

        // 每个车厢用不同的噪声偏移，避免同步
        noiseOffsetX = Random.Range(0f, 100f);
        noiseOffsetY = Random.Range(0f, 100f);
        noiseOffsetZ = Random.Range(0f, 100f);

        ScheduleNextBump();
    }

    void Update()
    {
        // --- 底噪 ---
        if (noisePositionAmount > 0f || noiseRotationAmount > 0f)
        {
            float t = Time.time * noiseSpeed;

            float nx = (Mathf.PerlinNoise(t, noiseOffsetX) - 0.5f) * 2f;
            float ny = (Mathf.PerlinNoise(t * 1.1f, noiseOffsetY) - 0.5f) * 2f;
            float nz = (Mathf.PerlinNoise(t * 0.9f, noiseOffsetZ) - 0.5f) * 2f;

            if (!isBumping)
            {
                transform.localPosition = baseLocalPos + new Vector3(
                    nx * noisePositionAmount,
                    ny * noisePositionAmount,
                    0f);

                transform.localEulerAngles = baseLocalRot + new Vector3(
                    nx * noiseRotationAmount,
                    0f,
                    nz * noiseRotationAmount);
            }
        }

        // --- 随机颠簸 ---
        if (!isBumping && Time.time >= nextBumpTime)
        {
            TriggerBump();
        }
    }

    void TriggerBump()
    {
        isBumping = true;

        // 随机方向的位移偏移
        float bx = Random.Range(-1f, 1f) * bumpPositionStrength;
        float by = Random.Range(0.5f, 1f) * bumpPositionStrength; // 颠簸主要向上
        Vector3 bumpTarget = baseLocalPos + new Vector3(bx, by, 0f);

        // 随机方向的旋转偏移
        float rx = Random.Range(-1f, 1f) * bumpRotationStrength;
        float rz = Random.Range(-1f, 1f) * bumpRotationStrength;
        Vector3 bumpRot = baseLocalRot + new Vector3(rx, 0f, rz);

        Sequence seq = DOTween.Sequence();

        // 快速弹起
        seq.Append(transform.DOLocalMove(bumpTarget, bumpDuration * 0.4f).SetEase(Ease.OutQuad));
        seq.Join(transform.DOLocalRotate(bumpRot, bumpDuration * 0.4f).SetEase(Ease.OutQuad));

        // 回落
        seq.Append(transform.DOLocalMove(baseLocalPos, bumpDuration * 0.6f).SetEase(Ease.InOutSine));
        seq.Join(transform.DOLocalRotate(baseLocalRot, bumpDuration * 0.6f).SetEase(Ease.InOutSine));

        seq.OnComplete(() =>
        {
            isBumping = false;
            ScheduleNextBump();
        });
    }

    void ScheduleNextBump()
    {
        nextBumpTime = Time.time + Random.Range(bumpIntervalMin, bumpIntervalMax);
    }

    void OnDestroy()
    {
        transform.DOKill();
    }
}
