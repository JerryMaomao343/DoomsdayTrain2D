using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class CameraTrainFollow : MonoBehaviour
{
    [Header("Orbit Camera")]
    public Vector3 focusOffset = new Vector3(0f, 0f, 0f);
    [SerializeField] private Transform overviewAnchor;
    [SerializeField] private Transform overviewPivotAnchor;

    [Header("Drag Offset")]
    public float maxOffsetAngle = 10f;
    public float dragDamping = 8f;
    public float returnDelay = 3f;

    [Header("Observe Mode")]
    public float observeTransitionDuration = 0.6f;
    [SerializeField] private Transform observeAnchor;
    [SerializeField] private Volume postProcessVolume;

    [Header("Character Focus")]
    [SerializeField] private Transform characterCameraAnchor;
    [SerializeField] private Vector3 characterCameraOffset = new Vector3(1.55f, 1.2f, -2.15f);
    [SerializeField] private float characterTrackingSharpness = 10f;
    [SerializeField, Range(0.05f, 0.45f)] private float characterFocusViewportX = 0.2f;
    [SerializeField, Range(0.05f, 0.95f)] private float characterFocusViewportY = 0.5f;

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

    [Header("Debug")]
    [SerializeField] private bool drawRotationPivotDebug = true;
    [SerializeField] private float debugPivotSize = 0.45f;
    [SerializeField] private Color debugPivotColor = new Color(1f, 0.35f, 0.1f, 1f);
    [SerializeField] private Color debugCameraLinkColor = new Color(0.2f, 0.85f, 1f, 1f);

    public float ShakeDampen { get; set; } = 1f;
    public bool IsCharacterFocusActive => currentViewMode == CameraViewMode.CharacterFocus || characterFocusBlend > 0.001f;

    private enum CameraViewMode
    {
        Orbit,
        Observe,
        CharacterFocus
    }

    private CameraViewMode currentViewMode = CameraViewMode.Orbit;

    private Vector3 overviewAnchorOffset;
    private Vector3 overviewPivotOffset;
    private Vector3 observeAnchorOffset;

    private Vector3 focusPoint;
    private Vector3 panOffset;
    private Vector3 targetPanOffset;
    private Tween focusTween;
    private Tween panTween;
    private Tween fireShakeTween;
    private Tween observeBlendTween;
    private Tween characterFocusTween;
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
    private Camera renderCamera;
    private Transform characterFocusTarget;
    private Vector3 characterFocusOffset;
    private Vector3 characterTrackedPosition;
    private Vector3 characterTrackedLookTarget;
    private Vector3 characterFocusCameraOffset;
    private Quaternion characterFocusRotation;
    private float characterFocusBlend;
    private bool hasCharacterFocusPose;
    private bool hasCharacterTrackedState;
    private float runtimeCharacterFocusViewportX;
    private float runtimeCharacterFocusViewportY;
    private bool hasCachedCharacterCameraReference;
    private Vector3 cachedCharacterCameraOffset;
    private Quaternion cachedCharacterCameraRotation;

    void Awake()
    {
        renderCamera = GetComponent<Camera>();
        ResolveCharacterCameraAnchor();

        DisableAnchorCamera(overviewAnchor);
        DisableAnchorCamera(observeAnchor);
        DisableAnchorCamera(characterCameraAnchor);
    }

    void Start()
    {
        runtimeCharacterFocusViewportX = characterFocusViewportX;
        runtimeCharacterFocusViewportY = characterFocusViewportY;

        if (overviewAnchor != null)
            overviewAnchorOffset = overviewAnchor.position - (focusPoint + focusOffset);

        if (overviewPivotAnchor != null)
            overviewPivotOffset = overviewPivotAnchor.position - (focusPoint + focusOffset);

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

        CacheInitialCharacterCameraReference();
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

        if (Mathf.Abs(yawOffset) < 0.01f && targetYawOffset == 0f)
            yawOffset = 0f;

        if (Mathf.Abs(pitchOffset) < 0.01f && targetPitchOffset == 0f)
            pitchOffset = 0f;

        Vector3 orbitLookTarget = focusPoint + focusOffset;
        Vector3 orbitPos;
        Quaternion orbitLookRot;
        CalculateOverviewCameraPose(orbitLookTarget, out orbitPos, out orbitLookRot);

        panOffset = Vector3.Lerp(panOffset, targetPanOffset, Time.deltaTime * dragDamping);

        Vector3 observeFocus = focusPoint + panOffset;
        Vector3 observePos = observeFocus + observePositionOffset;

        Vector3 targetPosition = Vector3.Lerp(orbitPos, observePos, observeBlend);
        Quaternion targetRotation = Quaternion.Slerp(orbitLookRot, observeRotation, observeBlend);

        ApplyCharacterFocus(ref targetPosition, ref targetRotation);

        DrawRotationPivotDebug(ResolveOverviewPivot(orbitLookTarget), orbitPos);

        transform.position = targetPosition;
        transform.rotation = targetRotation;

        ApplyAmbientShake();
        ApplyFireShake();
    }

    void SyncAnchorsToFocus()
    {
        if (overviewAnchor != null)
            overviewAnchor.position = focusPoint + focusOffset + overviewAnchorOffset;

        if (overviewPivotAnchor != null)
            overviewPivotAnchor.position = focusPoint + focusOffset + overviewPivotOffset;

        if (observeAnchor != null)
        {
            observeAnchor.position = focusPoint + observeAnchorOffset;
            observeAnchor.rotation = observeRotation;
        }
    }

    void CalculateOverviewCameraPose(Vector3 orbitLookTarget, out Vector3 orbitPos, out Quaternion orbitLookRot)
    {
        if (overviewAnchor != null)
        {
            Vector3 orbitPivot = ResolveOverviewPivot(orbitLookTarget);
            Quaternion baseRotation = overviewAnchor.rotation;
            Quaternion yawRotation = Quaternion.AngleAxis(yawOffset, Vector3.up);
            Quaternion yawAppliedRotation = yawRotation * baseRotation;
            Quaternion pitchRotation = Quaternion.AngleAxis(-pitchOffset, yawAppliedRotation * Vector3.right);
            orbitLookRot = pitchRotation * yawAppliedRotation;

            Vector3 anchorOffsetFromPivot = overviewAnchor.position - orbitPivot;
            Quaternion orbitOffsetRotation = pitchRotation * yawRotation;
            orbitPos = orbitPivot + orbitOffsetRotation * anchorOffsetFromPivot;
            return;
        }

        orbitPos = transform.position;
        Vector3 toTarget = orbitLookTarget - orbitPos;
        orbitLookRot = toTarget.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(toTarget.normalized, Vector3.up)
            : transform.rotation;
    }

    Vector3 ResolveOverviewPivot(Vector3 fallbackPivot)
    {
        if (overviewPivotAnchor != null)
            return overviewPivotAnchor.position;

        return fallbackPivot;
    }

    void DrawRotationPivotDebug(Vector3 pivot, Vector3 orbitCameraPosition)
    {
        if (!drawRotationPivotDebug)
            return;

        float size = Mathf.Max(0.01f, debugPivotSize);
        Debug.DrawLine(pivot - Vector3.right * size, pivot + Vector3.right * size, debugPivotColor);
        Debug.DrawLine(pivot - Vector3.up * size, pivot + Vector3.up * size, debugPivotColor);
        Debug.DrawLine(pivot - Vector3.forward * size, pivot + Vector3.forward * size, debugPivotColor);
        Debug.DrawLine(pivot, orbitCameraPosition, debugCameraLinkColor);
    }

    void ApplyCharacterFocus(ref Vector3 position, ref Quaternion rotation)
    {
        if (characterFocusTarget == null)
            return;

        float followLerp = 1f - Mathf.Exp(-characterTrackingSharpness * Time.deltaTime);
        Vector3 desiredPosition = characterFocusTarget.position;
        Vector3 desiredLookTarget = desiredPosition + characterFocusOffset;

        if (!hasCharacterTrackedState)
        {
            characterTrackedPosition = desiredPosition;
            characterTrackedLookTarget = desiredLookTarget;
            hasCharacterTrackedState = true;
        }
        else
        {
            characterTrackedPosition = Vector3.Lerp(characterTrackedPosition, desiredPosition, followLerp);
            characterTrackedLookTarget = Vector3.Lerp(characterTrackedLookTarget, desiredLookTarget, followLerp);
        }

        Vector3 focusPosition = hasCharacterFocusPose
            ? characterTrackedLookTarget + characterFocusCameraOffset
            : characterTrackedPosition + characterFocusTarget.TransformVector(characterCameraOffset);
        Quaternion focusRotation = hasCharacterFocusPose
            ? characterFocusRotation
            : CalculateFallbackCharacterFocusRotation(focusPosition, characterTrackedLookTarget);

        if (hasCharacterFocusPose)
            focusPosition = CorrectCharacterViewportPosition(focusPosition, focusRotation, characterTrackedLookTarget);

        position = Vector3.Lerp(position, focusPosition, characterFocusBlend);
        rotation = Quaternion.Slerp(rotation, focusRotation, characterFocusBlend);
    }

    Quaternion CalculateFallbackCharacterFocusRotation(Vector3 cameraPosition, Vector3 lookTarget)
    {
        Vector3 toTarget = lookTarget - cameraPosition;
        if (toTarget.sqrMagnitude <= 0.0001f)
            return transform.rotation;

        return Quaternion.LookRotation(toTarget, Vector3.up);
    }

    Vector3 CorrectCharacterViewportPosition(Vector3 cameraPosition, Quaternion cameraRotation, Vector3 lookTarget)
    {
        Camera cameraToUse = renderCamera != null ? renderCamera : GetComponent<Camera>();
        if (cameraToUse == null)
            return cameraPosition;

        Vector3 localLookTarget = Quaternion.Inverse(cameraRotation) * (lookTarget - cameraPosition);
        if (localLookTarget.z <= 0.01f)
            return cameraPosition;

        float verticalHalfFov = cameraToUse.fieldOfView * 0.5f * Mathf.Deg2Rad;
        float horizontalHalfFov = Mathf.Atan(Mathf.Tan(verticalHalfFov) * Mathf.Max(0.01f, cameraToUse.aspect));
        float desiredNdcX = Mathf.Clamp01(runtimeCharacterFocusViewportX) * 2f - 1f;
        float desiredNdcY = Mathf.Clamp01(runtimeCharacterFocusViewportY) * 2f - 1f;
        float desiredLocalX = desiredNdcX * localLookTarget.z * Mathf.Tan(horizontalHalfFov);
        float desiredLocalY = desiredNdcY * localLookTarget.z * Mathf.Tan(verticalHalfFov);
        float rightShift = localLookTarget.x - desiredLocalX;
        float upShift = localLookTarget.y - desiredLocalY;

        return cameraPosition
            + cameraRotation * Vector3.right * rightShift
            + cameraRotation * Vector3.up * upShift;
    }

    void ResolveCharacterCameraAnchor()
    {
        if (characterCameraAnchor != null)
            return;

        DoomsdayTrainSceneReferences references = DoomsdayTrainSceneReferences.Active;
        if (references != null)
            characterCameraAnchor = references.CharacterCameraAnchor;
    }

    void CaptureCharacterFocusPose(Transform target)
    {
        ResolveCharacterCameraAnchor();
        if (characterCameraAnchor == null || target == null)
        {
            hasCharacterFocusPose = false;
            return;
        }

        if (!hasCachedCharacterCameraReference)
            CacheInitialCharacterCameraReference();

        if (!hasCachedCharacterCameraReference)
        {
            hasCharacterFocusPose = false;
            return;
        }

        characterFocusCameraOffset = cachedCharacterCameraOffset;
        characterFocusRotation = cachedCharacterCameraRotation;
        hasCharacterFocusPose = true;
    }

    void CacheInitialCharacterCameraReference()
    {
        ResolveCharacterCameraAnchor();
        if (characterCameraAnchor == null)
            return;

        DoomsdayTrainSceneReferences references = DoomsdayTrainSceneReferences.Active;
        CharacterSelection[] characters = references != null ? references.Characters : null;
        if (characters == null || characters.Length == 0)
            return;

        CharacterSelection bestCharacter = null;
        float bestScore = float.PositiveInfinity;

        foreach (CharacterSelection character in characters)
        {
            if (character == null || character.FocusTarget == null)
                continue;

            Vector3 lookTarget = character.FocusTarget.position + character.CameraFocusOffset;
            Vector3 toLookTarget = lookTarget - characterCameraAnchor.position;
            float distanceScore = toLookTarget.sqrMagnitude;
            if (distanceScore <= 0.0001f)
            {
                bestCharacter = character;
                break;
            }

            Vector3 direction = toLookTarget.normalized;
            float alignmentPenalty = Mathf.Max(0f, 1f - Vector3.Dot(characterCameraAnchor.forward, direction));
            float score = distanceScore + alignmentPenalty * 2f;
            if (score < bestScore)
            {
                bestScore = score;
                bestCharacter = character;
            }
        }

        if (bestCharacter == null)
            return;

        Vector3 referenceLookTarget = bestCharacter.FocusTarget.position + bestCharacter.CameraFocusOffset;
        cachedCharacterCameraOffset = characterCameraAnchor.position - referenceLookTarget;
        cachedCharacterCameraRotation = characterCameraAnchor.rotation;
        hasCachedCharacterCameraReference = true;
    }

    void ApplyAmbientShake()
    {
        float dampen = ShakeDampen;
        if (dampen <= 0f)
            return;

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
        if (trauma <= 0f)
            return;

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
        currentViewMode = CameraViewMode.Observe;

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
        currentViewMode = CameraViewMode.Orbit;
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

    public void EnterCharacterFocus(Transform target, Vector3 followOffset, float duration, float viewportX = 0.2f, float viewportY = 0.5f)
    {
        if (target == null)
            return;

        characterFocusTarget = target;
        characterFocusOffset = followOffset;
        runtimeCharacterFocusViewportX = viewportX;
        runtimeCharacterFocusViewportY = viewportY;
        CaptureCharacterFocusPose(target);

        if (!hasCharacterTrackedState || characterFocusBlend <= 0.001f)
        {
            characterTrackedPosition = target.position;
            characterTrackedLookTarget = target.position + followOffset;
            hasCharacterTrackedState = true;
        }

        currentViewMode = CameraViewMode.CharacterFocus;
        characterFocusTween?.Kill();
        characterFocusTween = DOTween.To(() => characterFocusBlend, value => characterFocusBlend = value, 1f, Mathf.Max(0.01f, duration))
            .SetEase(Ease.InOutQuad);
    }

    public void RetargetCharacterFocus(Transform target, Vector3 followOffset, float duration, float viewportX = 0.2f, float viewportY = 0.5f)
    {
        if (target == null)
            return;

        characterFocusTarget = target;
        characterFocusOffset = followOffset;
        runtimeCharacterFocusViewportX = viewportX;
        runtimeCharacterFocusViewportY = viewportY;
        CaptureCharacterFocusPose(target);
        currentViewMode = CameraViewMode.CharacterFocus;

        if (!hasCharacterTrackedState)
        {
            characterTrackedPosition = target.position;
            characterTrackedLookTarget = target.position + followOffset;
            hasCharacterTrackedState = true;
        }

        if (characterFocusBlend < 0.999f)
        {
            characterFocusTween?.Kill();
            characterFocusTween = DOTween.To(() => characterFocusBlend, value => characterFocusBlend = value, 1f, Mathf.Max(0.01f, duration))
                .SetEase(Ease.InOutQuad);
        }
    }

    public void ExitCharacterFocus(float duration)
    {
        if (!IsCharacterFocusActive && characterFocusTarget == null)
            return;

        characterFocusTween?.Kill();
        characterFocusTween = DOTween.To(() => characterFocusBlend, value => characterFocusBlend = value, 0f, Mathf.Max(0.01f, duration))
            .SetEase(Ease.InOutQuad)
            .OnComplete(() =>
            {
                characterFocusBlend = 0f;
                characterFocusTarget = null;
                hasCharacterFocusPose = false;
                hasCharacterTrackedState = false;
                currentViewMode = observeBlend > 0.001f ? CameraViewMode.Observe : CameraViewMode.Orbit;
            });
    }

    public void SetPanOffset(Vector3 offset)
    {
        targetPanOffset = offset;
    }

    public Camera GetRenderCamera()
    {
        return renderCamera != null ? renderCamera : GetComponent<Camera>();
    }

    void OnDestroy()
    {
        focusTween?.Kill();
        panTween?.Kill();
        fireShakeTween?.Kill();
        observeBlendTween?.Kill();
        characterFocusTween?.Kill();
    }
}
