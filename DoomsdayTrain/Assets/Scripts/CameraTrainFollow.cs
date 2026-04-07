using UnityEngine;
using DG.Tweening;

public class CameraTrainFollow : MonoBehaviour
{
    [Header("Orbit Camera")]
    public float orbitDistance = 53f;
    public float orbitYaw = -42.4f;
    public float orbitPitch = 31.2f;
    public Vector3 focusOffset = new Vector3(0f, 0f, 0f);

    [Header("Drag Offset")]
    public float maxOffsetAngle = 10f;
    public float dragDamping = 8f;
    public float returnDelay = 3f;
    public float returnSpeed = 4f;

    [Header("Ambient Shake")]
    public float shakeAmount = 0.04f;
    public float rotShakeAmount = 0.1f;
    public float noiseSpeed = 2f;

    [Header("Fire Shake")]
    public float fireShakeTraumaPerShot = 0.35f;
    public float fireShakePositionStrength = 0.25f;
    public float fireShakeRotationStrength = 0.9f;
    public float fireShakeNoiseSpeed = 24f;
    public float fireShakeRecoveryDuration = 0.3f;

    public float ShakeDampen { get; set; } = 1f;

    private Vector3 focusPoint;
    private Tween focusTween;
    private Tween fireShakeTween;
    private float yawOffset;
    private float pitchOffset;
    private float targetYawOffset;
    private float targetPitchOffset;
    private float lastInputTime;
    private float noiseOffsetX;
    private float noiseOffsetY;
    private float noiseOffsetRZ;
    private float fireNoiseOffsetX;
    private float fireNoiseOffsetY;
    private float fireNoiseOffsetRZ;
    private float fireShakeTrauma;

    void Start()
    {
        noiseOffsetX = Random.Range(0f, 100f);
        noiseOffsetY = Random.Range(0f, 100f);
        noiseOffsetRZ = Random.Range(0f, 100f);
        fireNoiseOffsetX = Random.Range(100f, 200f);
        fireNoiseOffsetY = Random.Range(100f, 200f);
        fireNoiseOffsetRZ = Random.Range(100f, 200f);
        lastInputTime = -returnDelay;
    }

    void LateUpdate()
    {
        if (Time.time - lastInputTime > returnDelay)
        {
            targetYawOffset = 0f;
            targetPitchOffset = 0f;
        }

        yawOffset = Mathf.Lerp(yawOffset, targetYawOffset, Time.deltaTime * dragDamping);
        pitchOffset = Mathf.Lerp(pitchOffset, targetPitchOffset, Time.deltaTime * dragDamping);

        if (Mathf.Abs(yawOffset) < 0.01f && targetYawOffset == 0f) yawOffset = 0f;
        if (Mathf.Abs(pitchOffset) < 0.01f && targetPitchOffset == 0f) pitchOffset = 0f;

        float finalYaw = orbitYaw + yawOffset;
        float finalPitch = orbitPitch + pitchOffset;
        Quaternion rot = Quaternion.Euler(finalPitch, finalYaw, 0f);
        Vector3 lookTarget = focusPoint + focusOffset;
        Vector3 offset = rot * (Vector3.back * orbitDistance);

        transform.position = lookTarget + offset;
        transform.LookAt(lookTarget);

        ApplyAmbientShake();
        ApplyFireShake();
    }

    void ApplyAmbientShake()
    {
        float dampen = ShakeDampen;
        if (dampen <= 0f) return;

        float t = Time.time * noiseSpeed;
        float nx = (Mathf.PerlinNoise(t, noiseOffsetX) - 0.5f) * 2f;
        float ny = (Mathf.PerlinNoise(t * 1.1f, noiseOffsetY) - 0.5f) * 2f;
        float nrz = (Mathf.PerlinNoise(t * 0.8f, noiseOffsetRZ) - 0.5f) * 2f;

        transform.position += transform.right * (nx * shakeAmount * 0.5f * dampen)
                            + transform.up * (ny * shakeAmount * dampen);
        transform.Rotate(0f, 0f, nrz * rotShakeAmount * 0.5f * dampen, Space.Self);
    }

    void ApplyFireShake()
    {
        float trauma = fireShakeTrauma * fireShakeTrauma;
        if (trauma <= 0f) return;

        float t = Time.time * fireShakeNoiseSpeed;
        float nx = (Mathf.PerlinNoise(t, fireNoiseOffsetX) - 0.5f) * 2f;
        float ny = (Mathf.PerlinNoise(t * 1.13f, fireNoiseOffsetY) - 0.5f) * 2f;
        float nrz = (Mathf.PerlinNoise(t * 0.91f, fireNoiseOffsetRZ) - 0.5f) * 2f;

        transform.position += transform.right * (nx * fireShakePositionStrength * 0.6f * trauma)
                            + transform.up * (ny * fireShakePositionStrength * trauma);
        transform.Rotate(-ny * fireShakeRotationStrength * trauma,
                         nx * fireShakeRotationStrength * 0.3f * trauma,
                         nrz * fireShakeRotationStrength * 0.45f * trauma,
                         Space.Self);
    }

    public void PlayFireShake(float intensity = 1f)
    {
        fireShakeTrauma = Mathf.Clamp01(fireShakeTrauma + fireShakeTraumaPerShot * Mathf.Max(0f, intensity));

        fireShakeTween?.Kill();
        float duration = Mathf.Max(0.05f, fireShakeRecoveryDuration * Mathf.Lerp(0.6f, 1.4f, fireShakeTrauma));
        fireShakeTween = DOVirtual.Float(fireShakeTrauma, 0f, duration, value => fireShakeTrauma = value)
            .SetEase(Ease.OutQuad);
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
        focusTween = DOTween.To(() => focusPoint, value => focusPoint = value, newFocusPoint, duration)
            .SetEase(Ease.InOutQuad);
    }

    void OnDestroy()
    {
        focusTween?.Kill();
        fireShakeTween?.Kill();
    }
}
