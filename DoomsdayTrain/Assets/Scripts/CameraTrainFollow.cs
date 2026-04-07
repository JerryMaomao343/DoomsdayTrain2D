using UnityEngine;
using DG.Tweening;

public class CameraTrainFollow : MonoBehaviour
{
    [Header("轨道相机")]
    public float orbitDistance = 53f;
    public float orbitYaw = -42.4f;
    public float orbitPitch = 31.2f;
    public Vector3 focusOffset = new Vector3(0f, 0f, 0f);

    [Header("拖拽偏移")]
    public float maxOffsetAngle = 10f;
    public float dragDamping = 8f;
    public float returnDelay = 3f;
    public float returnSpeed = 4f;

    [Header("镜头微晃")]
    public float shakeAmount = 0.04f;
    public float rotShakeAmount = 0.1f;
    public float noiseSpeed = 2f;

    public float ShakeDampen { get; set; } = 1f;

    private Vector3 focusPoint;
    private Tween focusTween;
    private float yawOffset, pitchOffset;
    private float targetYawOffset, targetPitchOffset;
    private float lastInputTime;
    private float noiseOffsetX, noiseOffsetY, noiseOffsetRZ;

    void Start()
    {
        noiseOffsetX = Random.Range(0f, 100f);
        noiseOffsetY = Random.Range(0f, 100f);
        noiseOffsetRZ = Random.Range(0f, 100f);
        lastInputTime = -returnDelay; // 初始就在默认角度
    }

    void LateUpdate()
    {
        // 无操作超时，目标回中
        if (Time.time - lastInputTime > returnDelay)
        {
            targetYawOffset = 0f;
            targetPitchOffset = 0f;
        }

        // 阻尼插值跟随目标
        yawOffset = Mathf.Lerp(yawOffset, targetYawOffset, Time.deltaTime * dragDamping);
        pitchOffset = Mathf.Lerp(pitchOffset, targetPitchOffset, Time.deltaTime * dragDamping);

        if (Mathf.Abs(yawOffset) < 0.01f && targetYawOffset == 0f) yawOffset = 0f;
        if (Mathf.Abs(pitchOffset) < 0.01f && targetPitchOffset == 0f) pitchOffset = 0f;

        // 轨道位置 = 默认角度 + 偏移
        float finalYaw = orbitYaw + yawOffset;
        float finalPitch = orbitPitch + pitchOffset;
        Quaternion rot = Quaternion.Euler(finalPitch, finalYaw, 0f);
        Vector3 lookTarget = focusPoint + focusOffset;
        Vector3 offset = rot * (Vector3.back * orbitDistance);

        transform.position = lookTarget + offset;
        transform.LookAt(lookTarget);

        // 叠加晃动
        float d = ShakeDampen;
        if (d > 0f)
        {
            float t = Time.time * noiseSpeed;
            float nx = (Mathf.PerlinNoise(t, noiseOffsetX) - 0.5f) * 2f;
            float ny = (Mathf.PerlinNoise(t * 1.1f, noiseOffsetY) - 0.5f) * 2f;
            float nrz = (Mathf.PerlinNoise(t * 0.8f, noiseOffsetRZ) - 0.5f) * 2f;

            transform.position += transform.right * (nx * shakeAmount * 0.5f * d)
                                + transform.up * (ny * shakeAmount * d);
            transform.Rotate(0f, 0f, nrz * rotShakeAmount * 0.5f * d);
        }
    }

    public void Orbit(float deltaYaw, float deltaPitch)
    {
        targetYawOffset = Mathf.Clamp(targetYawOffset + deltaYaw, -maxOffsetAngle, maxOffsetAngle);
        targetPitchOffset = Mathf.Clamp(targetPitchOffset + deltaPitch, -maxOffsetAngle, maxOffsetAngle);
        lastInputTime = Time.time;
    }

    public void SetFocus(Vector3 point)
    {
        focusTween?.Kill();
        focusPoint = point;
    }

    public void MoveTo(Vector3 newFocusPoint, float duration)
    {
        focusTween?.Kill();
        focusTween = DOTween.To(() => focusPoint, x => focusPoint = x, newFocusPoint, duration)
            .SetEase(Ease.InOutQuad);
    }

    void OnDestroy()
    {
        focusTween?.Kill();
    }
}
