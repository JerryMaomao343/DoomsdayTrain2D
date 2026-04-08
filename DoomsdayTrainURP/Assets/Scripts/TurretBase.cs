using UnityEngine;

public abstract class TurretBase : MonoBehaviour
{
    [Header("Turret")]
    [SerializeField] protected Transform body;
    [SerializeField] protected Transform effectPoint;
    [SerializeField] protected float rotateSpeed = 5f;
    [SerializeField] protected float modelYawOffset = 90f;

    protected Transform currentTarget;
    protected Quaternion restRotation;

    protected virtual void Reset()
    {
        ResolveReferences();
    }

    protected virtual void OnValidate()
    {
        ResolveReferences();
    }

    protected virtual void Awake()
    {
        ResolveReferences();

        if (body != null)
            restRotation = body.rotation;
    }

    protected virtual void Update()
    {
        Transform detectedTarget = FindTarget();
        currentTarget = SelectTarget(detectedTarget);

        if (currentTarget != null && !currentTarget.gameObject.activeInHierarchy)
            currentTarget = null;

        if (ShouldTrackTarget && currentTarget != null)
            RotateToTarget();
        else if (ShouldReturnToRest)
            RotateToRest();

        OnFireUpdate(currentTarget != null);
    }

    protected virtual bool ShouldTrackTarget => true;
    protected virtual bool ShouldReturnToRest => false;
    protected virtual float RotationSpeedMultiplier => 1f;
    protected virtual Transform SelectTarget(Transform detectedTarget) => detectedTarget;

    Transform FindTarget()
    {
        EnemyRegistry registry = EnemyRegistry.Instance;
        if (registry == null)
            return null;

        Enemy enemy = registry.GetNearest(transform.position);
        return enemy != null ? enemy.transform : null;
    }

    void RotateToTarget()
    {
        if (body == null || currentTarget == null)
            return;

        Vector3 toTarget = currentTarget.position - body.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.001f)
            return;

        Quaternion targetRotation = Quaternion.LookRotation(toTarget) * Quaternion.Euler(0f, modelYawOffset, 0f);
        body.rotation = Quaternion.Slerp(body.rotation, targetRotation, Time.deltaTime * rotateSpeed * RotationSpeedMultiplier);
    }

    void RotateToRest()
    {
        if (body == null)
            return;

        body.rotation = Quaternion.Slerp(body.rotation, restRotation, Time.deltaTime * rotateSpeed * RotationSpeedMultiplier);
    }

    protected bool IsAimAligned(float maxAngle)
    {
        if (body == null || currentTarget == null)
            return false;

        Vector3 toTarget = currentTarget.position - body.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.001f)
            return false;

        Quaternion aimRotation = body.rotation * Quaternion.Euler(0f, -modelYawOffset, 0f);
        Vector3 aimForward = aimRotation * Vector3.forward;
        return Vector3.Angle(aimForward, toTarget.normalized) <= maxAngle;
    }

    protected void TriggerCameraShake(float intensity)
    {
        CameraTrainFollow cameraFollow = TrainController.Instance != null ? TrainController.Instance.GetCamera() : null;
        if (cameraFollow != null)
            cameraFollow.PlayFireShake(intensity);
    }

    void ResolveReferences()
    {
        if (body == null)
            body = transform.Find("Body") ?? transform.Find("body");

        if (effectPoint == null && body != null)
        {
            Transform directEffectPoint = body.Find("barrel/EffectPoint");
            effectPoint = directEffectPoint != null ? directEffectPoint : body.FindDeep("EffectPoint");
        }
    }

    protected abstract void OnFireUpdate(bool hasTarget);
}

public static class TransformExtensions
{
    public static Transform FindDeep(this Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name)
                return child;

            Transform found = child.FindDeep(name);
            if (found != null)
                return found;
        }

        return null;
    }
}
