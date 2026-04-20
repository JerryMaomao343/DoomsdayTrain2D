using UnityEngine;
using DG.Tweening;

public class TrainCarShake : MonoBehaviour
{
    [Header("=== 底噪（持续） ===")]
    public float noisePositionAmount = 0.01f;
    public float noiseRotationAmount = 0.15f;
    public float noiseSpeed = 3f;

    [Header("=== 随机颠簸 ===")]
    public float bumpPositionStrength = 0.06f;
    public float bumpRotationStrength = 0.8f;
    public float bumpDuration = 0.25f;
    public float bumpIntervalMin = 1.5f;
    public float bumpIntervalMax = 4f;

    [Header("=== 视觉中心（本地坐标偏移） ===")]
    public Vector3 centerOffset = Vector3.zero;

    public Vector3 Center => transform.TransformPoint(centerOffset);

    // 刹车进度: 0=正常行驶, 1=完全停车
    public float BrakeProgress { get; set; }

    private Vector3 baseLocalPos;
    private Vector3 baseLocalRot;
    private float noiseOffsetX, noiseOffsetY, noiseOffsetZ;
    private float nextBumpTime;
    private bool isBumping;

    // 缓存初始值
    private float origNoisePos, origNoiseRot;
    private float origBumpPosStr, origBumpRotStr;
    private float origIntervalMin, origIntervalMax;

    void Start()
    {
        baseLocalPos = transform.localPosition;
        baseLocalRot = transform.localEulerAngles;

        noiseOffsetX = Random.Range(0f, 100f);
        noiseOffsetY = Random.Range(0f, 100f);
        noiseOffsetZ = Random.Range(0f, 100f);

        origNoisePos = noisePositionAmount;
        origNoiseRot = noiseRotationAmount;
        origBumpPosStr = bumpPositionStrength;
        origBumpRotStr = bumpRotationStrength;
        origIntervalMin = bumpIntervalMin;
        origIntervalMax = bumpIntervalMax;

        ScheduleNextBump();
    }

    void Update()
    {
        float dampen = 1f - BrakeProgress;

        // --- 底噪 ---
        float effNoisePos = origNoisePos * dampen;
        float effNoiseRot = origNoiseRot * dampen;

        if (effNoisePos > 0f || effNoiseRot > 0f)
        {
            float t = Time.time * noiseSpeed;
            float nx = (Mathf.PerlinNoise(t, noiseOffsetX) - 0.5f) * 2f;
            float ny = (Mathf.PerlinNoise(t * 1.1f, noiseOffsetY) - 0.5f) * 2f;
            float nz = (Mathf.PerlinNoise(t * 0.9f, noiseOffsetZ) - 0.5f) * 2f;

            if (!isBumping)
            {
                transform.localPosition = baseLocalPos + new Vector3(
                    nx * effNoisePos, ny * effNoisePos, 0f);
                transform.localEulerAngles = baseLocalRot + new Vector3(
                    nx * effNoiseRot, 0f, nz * effNoiseRot);
            }
        }
        else if (!isBumping)
        {
            // 完全停车时归位
            transform.localPosition = baseLocalPos;
            transform.localEulerAngles = baseLocalRot;
        }

        // --- 随机颠簸 ---
        if (!isBumping && BrakeProgress < 1f && Time.time >= nextBumpTime)
        {
            TriggerBump();
        }
    }

    void TriggerBump()
    {
        isBumping = true;
        float dampen = 1f - BrakeProgress;

        float bx = Random.Range(-1f, 1f) * origBumpPosStr * dampen;
        float by = Random.Range(0.5f, 1f) * origBumpPosStr * dampen;
        Vector3 bumpTarget = baseLocalPos + new Vector3(bx, by, 0f);

        float rx = Random.Range(-1f, 1f) * origBumpRotStr * dampen;
        float rz = Random.Range(-1f, 1f) * origBumpRotStr * dampen;
        Vector3 bumpRot = baseLocalRot + new Vector3(rx, 0f, rz);

        Sequence seq = DOTween.Sequence();
        seq.Append(transform.DOLocalMove(bumpTarget, bumpDuration * 0.4f).SetEase(Ease.OutQuad));
        seq.Join(transform.DOLocalRotate(bumpRot, bumpDuration * 0.4f).SetEase(Ease.OutQuad));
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
        float intervalScale = 1f + BrakeProgress * 4f;
        nextBumpTime = Time.time + Random.Range(origIntervalMin * intervalScale, origIntervalMax * intervalScale);
    }

    void OnDestroy()
    {
        transform.DOKill();
    }
}
