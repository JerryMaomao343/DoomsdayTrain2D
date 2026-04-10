using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using DG.Tweening;

public class CameraTrainFollow : MonoBehaviour
{
    [Header("Orbit Camera")]
    public Vector3 focusOffset = new Vector3(0f, 0f, 0f);
    [SerializeField] private Transform overviewAnchor;

    [Header("Drag Offset")]
    public float maxOffsetAngle = 10f;
    public float dragDamping = 8f;
    public float returnDelay = 3f;

    [Header("Observe Mode")]
    public float observeTransitionDuration = 0.6f;
    [SerializeField] private Transform observeAnchor;
    [SerializeField] private Volume postProcessVolume;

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

    // Orbit parameters (computed from overviewAnchor at Start)
    private float orbitRadius;
    private float orbitHeight;
    private float orbitYaw;
    private Vector3 overviewAnchorOffset;
    private Vector3 observeAnchorOffset;

    private Vector3 focusPoint;
    private Vector3 panOffset;
    private Vector3 targetPanOffset;
    private Tween focusTween;
    private Tween panTween;
    private Tween fireShakeTween;
    private Tween observeBlendTween;
    private DepthOfField dofOverride;
    private float observeBlend;
    private Vector3 observePositionOffset;
    private Quaternion observeRotation;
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

    void Awake()
    {
        DisableAnchorCamera(overviewAnchor);
        DisableAnchorCamera(observeAnchor);
    }

    void Start()
    {
        if (overviewAnchor != null)
        {
            Vector3 lookTarget = focusPoint + focusOffset;
            overviewAnchorOffset = overviewAnchor.position - lookTarget;
            Vector3 delta = overviewAnchorOffset;
            orbitHeight = delta.y;
            orbitRadius = new Vector2(delta.x, delta.z).magnitude;
            orbitYaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
        }

        if (observeAnchor != null)
        {
            observeAnchorOffset = observeAnchor.position - focusPoint;
            observeRotation = observeAnchor.rotation;
        }

        if (postProcessVolume != null && postProcessVolume.profile != null)
            postProcessVolume.profile.TryGet(out dofOverride);

        noiseOffsetX = Random.Range(0f, 100f);
        noiseOffsetY = Random.Range(0f, 100f);
        noiseOffsetRZ = Random.Range(0f, 100f);
        fireNoiseOffsetX = Random.Range(100f, 200f);
        fireNoiseOffsetY = Random.Range(100f, 200f);
        fireNoiseOffsetRZ = Random.Range(100f, 200f);
        lastInputTime = -returnDelay;
    }

    void DisableAnchorCamera(Transform anchor)
    {
        if (anchor == null || anchor == transform)
            return;

        Camera anchorCamera = anchor.GetComponent<Camera>();
        if (anchorCamera != null)
            anchorCamera.enabled = false;

        AudioListener anchorListener = anchor.GetComponent<AudioListener>();
        if (anchorListener != null)
            anchorListener.enabled = false;

        if (anchor.CompareTag("MainCamera"))
            anchor.tag = "Untagged";
    }

    void LateUpdate()
    {
        SyncAnchorsToFocus();

        if (Time.time - lastInputTime > returnDelay)
        {
            targetYawOffset = 0f;
            targetPitchOffset = 0f;
        }

        yawOffset = Mathf.Lerp(yawOffset, targetYawOffset, Time.deltaTime * dragDamping);
        pitchOffset = Mathf.Lerp(pitchOffset, targetPitchOffset, Time.deltaTime * dragDamping);

        if (Mathf.Abs(yawOffset) < 0.01f && targetYawOffset == 0f) yawOffset = 0f;
        if (Mathf.Abs(pitchOffset) < 0.01f && targetPitchOffset == 0f) pitchOffset = 0f;

        // Orbit position: horizontal circle at fixed height
        float finalYaw = (orbitYaw + yawOffset) * Mathf.Deg2Rad;
        Vector3 orbitLookTarget = focusPoint + focusOffset;
        Vector3 orbitPos = orbitLookTarget + new Vector3(
            Mathf.Sin(finalYaw) * orbitRadius,
            orbitHeight + pitchOffset * 0.5f,
            Mathf.Cos(finalYaw) * orbitRadius
        );
        Quaternion orbitLookRot = Quaternion.LookRotation(orbitLookTarget - orbitPos);

        // Smooth pan offset
        panOffset = Vector3.Lerp(panOffset, targetPanOffset, Time.deltaTime * dragDamping);

        // Observe position
        Vector3 observeFocus = focusPoint + panOffset;
        Vector3 observePos = observeFocus + observePositionOffset;

        // Blend between orbit and observe
        transform.position = Vector3.Lerp(orbitPos, observePos, observeBlend);
        transform.rotation = Quaternion.Slerp(orbitLookRot, observeRotation, observeBlend);

        ApplyAmbientShake();
        ApplyFireShake();
    }

    void SyncAnchorsToFocus()
    {
        if (overviewAnchor != null)
            overviewAnchor.position = focusPoint + focusOffset + overviewAnchorOffset;

        if (observeAnchor != null)
        {
            observeAnchor.position = focusPoint + observeAnchorOffset;
            observeAnchor.rotation = observeRotation;
        }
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

    public void MoveObserveTo(Vector3 newFocusPoint, Vector3 newPanOffset, float duration)
    {
        focusTween?.Kill();
        panTween?.Kill();

        focusTween = DOTween.To(() => focusPoint, value => focusPoint = value, newFocusPoint, duration)
            .SetEase(Ease.InOutQuad);

        Vector3 startPanOffset = panOffset;
        targetPanOffset = newPanOffset;
        panTween = DOTween.To(() => startPanOffset, value =>
            {
                startPanOffset = value;
                panOffset = value;
                targetPanOffset = value;
            }, newPanOffset, duration)
            .SetEase(Ease.InOutQuad)
            .OnComplete(() =>
            {
                panOffset = newPanOffset;
                targetPanOffset = newPanOffset;
            });
    }

    public void EnterObserveMode()
    {
        observePositionOffset = observeAnchorOffset;

        observeBlendTween?.Kill();
        observeBlendTween = DOTween.To(() => observeBlend, v => observeBlend = v, 1f, observeTransitionDuration)
            .SetEase(Ease.InOutQuad);

        if (dofOverride != null)
        {
            dofOverride.mode.overrideState = true;
            dofOverride.mode.value = DepthOfFieldMode.Gaussian;
            dofOverride.gaussianStart.overrideState = true;
            dofOverride.gaussianStart.value = 15f;
            dofOverride.gaussianEnd.overrideState = true;
            dofOverride.gaussianEnd.value = 80f;
            dofOverride.gaussianMaxRadius.overrideState = true;
            dofOverride.gaussianMaxRadius.value = 0.8f;
        }
    }

    public void ExitObserveMode()
    {
        observeBlendTween?.Kill();
        observeBlendTween = DOTween.To(() => observeBlend, v => observeBlend = v, 0f, observeTransitionDuration)
            .SetEase(Ease.InOutQuad);

        panOffset = Vector3.zero;
        targetPanOffset = Vector3.zero;

        if (dofOverride != null)
        {
            dofOverride.mode.overrideState = false;
            dofOverride.gaussianStart.overrideState = false;
            dofOverride.gaussianEnd.overrideState = false;
            dofOverride.gaussianMaxRadius.overrideState = false;
        }
    }

    public void SetPanOffset(Vector3 offset)
    {
        targetPanOffset = offset;
    }

    public Camera GetRenderCamera()
    {
        return GetComponent<Camera>();
    }

    void OnDestroy()
    {
        focusTween?.Kill();
        panTween?.Kill();
        fireShakeTween?.Kill();
        observeBlendTween?.Kill();
    }
}
