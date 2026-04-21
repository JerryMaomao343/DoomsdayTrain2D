using UnityEngine;

public enum LocalAxis
{
    PositiveX,
    NegativeX,
    PositiveY,
    NegativeY,
    PositiveZ,
    NegativeZ
}

public enum TurretAimMode
{
    HorizontalOnly,
    YawPitch
}

public class TurretRig : MonoBehaviour
{
    [Header("Rig")]
    [SerializeField] private TurretAimMode aimMode = TurretAimMode.HorizontalOnly;
    [SerializeField] private Transform yawRoot;
    [SerializeField] private Transform pitchRoot;
    [SerializeField] private Transform aimOrigin;
    [SerializeField] private Transform[] firePoints;

    [Header("Yaw")]
    [SerializeField] private LocalAxis yawForwardAxis = LocalAxis.NegativeX;
    [SerializeField] private LocalAxis yawRotationAxis = LocalAxis.PositiveY;

    [Header("Pitch")]
    [SerializeField] private LocalAxis pitchForwardAxis = LocalAxis.NegativeX;
    [SerializeField] private LocalAxis pitchRotationAxis = LocalAxis.PositiveX;

    public bool IsConfigured => yawRoot != null && GetFirePoint() != null;
    public bool SupportsPitch => aimMode == TurretAimMode.YawPitch && pitchRoot != null;
    public Transform AimOrigin => aimOrigin != null ? aimOrigin : yawRoot;

    void Reset()
    {
        AutoAssignLegacyReferences();
    }

    void OnValidate()
    {
        AutoAssignLegacyReferences();
    }

    [ContextMenu("Auto Assign Legacy References")]
    void AutoAssignLegacyReferences()
    {
        if (yawRoot == null)
            yawRoot = transform.Find("Body") ?? transform.Find("body");

        if (pitchRoot == null && yawRoot != null)
            pitchRoot = yawRoot.Find("barrel") ?? FindDeep(yawRoot, "barrel");

        if (pitchRoot != null)
            aimMode = TurretAimMode.YawPitch;

        if (aimOrigin == null)
            aimOrigin = pitchRoot != null ? pitchRoot : yawRoot;

        if (firePoints != null && firePoints.Length > 0)
            return;

        Transform effectPoint = FindEffectPoint(pitchRoot);
        if (effectPoint == null)
            effectPoint = FindEffectPoint(yawRoot);

        if (effectPoint != null)
            firePoints = new[] { effectPoint };
    }

    public void RotateToward(Vector3 targetPosition, float speed, bool usePitch)
    {
        if (yawRoot == null)
            return;

        RotateSingleAxis(
            yawRoot,
            targetPosition,
            speed,
            yawForwardAxis,
            yawRotationAxis,
            false);

        if (usePitch && SupportsPitch)
        {
            RotateSingleAxis(
                pitchRoot,
                targetPosition,
                speed,
                pitchForwardAxis,
                pitchRotationAxis,
                true);
        }
    }

    public bool IsAligned(Vector3 targetPosition, float maxAngle, bool usePitch)
    {
        Transform activeRoot = usePitch && SupportsPitch ? pitchRoot : yawRoot;
        if (activeRoot == null)
            return false;

        Vector3 currentForward = GetAimForward(usePitch);
        Vector3 desiredDirection = GetDirectionToTarget(targetPosition, usePitch, GetAimOriginPosition());
        if (currentForward.sqrMagnitude < 0.001f || desiredDirection.sqrMagnitude < 0.001f)
            return false;

        return Vector3.Angle(currentForward, desiredDirection) <= maxAngle;
    }

    public Transform GetFirePoint(int shotIndex = 0)
    {
        if (firePoints == null || firePoints.Length == 0)
            return null;

        shotIndex = Mathf.Clamp(shotIndex, 0, firePoints.Length - 1);
        return firePoints[shotIndex];
    }

    public Transform GetEffectPoint()
    {
        return FindEffectPoint(pitchRoot) ?? FindEffectPoint(yawRoot) ?? GetFirePoint();
    }

    public Vector3 GetFireDirection(Vector3 targetPosition, bool usePitch)
    {
        Transform firePoint = GetEffectPoint();
        Vector3 sourcePosition = firePoint != null ? firePoint.position : GetAimOriginPosition();
        return GetDirectionToTarget(targetPosition, usePitch, sourcePosition);
    }

    public Vector3 GetAimOriginPosition()
    {
        Transform origin = AimOrigin != null ? AimOrigin : transform;
        return origin.position;
    }

    void RotateSingleAxis(
        Transform root,
        Vector3 targetPosition,
        float speed,
        LocalAxis forwardAxis,
        LocalAxis rotationAxis,
        bool allowPitch)
    {
        if (root == null)
            return;

        Vector3 axisWorld = root.TransformDirection(ToVector(rotationAxis));
        Vector3 currentForward = root.TransformDirection(ToVector(forwardAxis));
        Vector3 desiredDirection = GetDirectionToTarget(targetPosition, allowPitch, GetAimOriginPosition());

        Vector3 projectedCurrent = Vector3.ProjectOnPlane(currentForward, axisWorld);
        Vector3 projectedDesired = Vector3.ProjectOnPlane(desiredDirection, axisWorld);
        if (projectedCurrent.sqrMagnitude < 0.001f || projectedDesired.sqrMagnitude < 0.001f)
            return;

        Quaternion deltaRotation = Quaternion.FromToRotation(projectedCurrent, projectedDesired);
        Quaternion targetRotation = deltaRotation * root.rotation;
        root.rotation = Quaternion.Slerp(root.rotation, targetRotation, Time.deltaTime * speed);
    }

    Vector3 GetAimForward(bool usePitch)
    {
        if (usePitch && SupportsPitch)
            return pitchRoot.TransformDirection(ToVector(pitchForwardAxis)).normalized;

        return yawRoot != null
            ? yawRoot.TransformDirection(ToVector(yawForwardAxis)).normalized
            : transform.forward;
    }

    Vector3 GetDirectionToTarget(Vector3 targetPosition, bool usePitch, Vector3 sourcePosition)
    {
        Vector3 direction = targetPosition - sourcePosition;
        if (direction.sqrMagnitude < 0.001f)
            return Vector3.zero;

        if (!usePitch || !SupportsPitch)
        {
            Vector3 flattenAxis = yawRoot != null
                ? yawRoot.TransformDirection(ToVector(yawRotationAxis))
                : Vector3.up;
            direction = Vector3.ProjectOnPlane(direction, flattenAxis);
        }

        return direction.sqrMagnitude > 0.001f ? direction.normalized : Vector3.zero;
    }

    static Vector3 ToVector(LocalAxis axis)
    {
        switch (axis)
        {
            case LocalAxis.PositiveX:
                return Vector3.right;
            case LocalAxis.NegativeX:
                return Vector3.left;
            case LocalAxis.PositiveY:
                return Vector3.up;
            case LocalAxis.NegativeY:
                return Vector3.down;
            case LocalAxis.PositiveZ:
                return Vector3.forward;
            case LocalAxis.NegativeZ:
                return Vector3.back;
            default:
                return Vector3.forward;
        }
    }

    static Transform FindDeep(Transform parent, string name)
    {
        if (parent == null)
            return null;

        foreach (Transform child in parent)
        {
            if (child.name == name)
                return child;

            Transform found = FindDeep(child, name);
            if (found != null)
                return found;
        }

        return null;
    }

    static Transform FindEffectPoint(Transform root)
    {
        if (root == null)
            return null;

        Transform effectPoint = root.Find("EffectPoint");
        if (effectPoint != null)
            return effectPoint;

        Transform barrel = root.Find("barrel");
        if (barrel != null)
        {
            effectPoint = barrel.Find("EffectPoint");
            if (effectPoint != null)
                return effectPoint;
        }

        return FindDeep(root, "EffectPoint");
    }
}
