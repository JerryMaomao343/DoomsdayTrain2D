using UnityEngine;

public abstract class TurretBase : MonoBehaviour
{
    [Header("Turret")]
    [SerializeField] private TurretRig rig;
    [SerializeField] protected float rotateSpeed = 5f;
    [SerializeField] private float targetingRange = 40f;

    protected Transform currentTarget;

    protected virtual bool ShouldTrackTarget => true;
    protected virtual float RotationSpeedMultiplier => 1f;
    protected virtual bool UsePitchAim => rig != null && rig.SupportsPitch;
    protected virtual Transform SelectTarget(Transform detectedTarget) => detectedTarget;

    protected TurretRig Rig => rig;

    protected virtual void Reset()
    {
        ResolveRig();
    }

    protected virtual void OnValidate()
    {
        ResolveRig();
    }

    protected virtual void Awake()
    {
        ResolveRig();

        if (rig == null)
            Debug.LogError("TurretRig reference is missing.", this);
    }

    protected virtual void Update()
    {
        Transform detectedTarget = FindTarget();
        currentTarget = SelectTarget(detectedTarget);

        if (currentTarget != null && !currentTarget.gameObject.activeInHierarchy)
            currentTarget = null;

        bool hasTarget = currentTarget != null;
        bool canTrack = hasTarget && rig != null && rig.IsConfigured;

        if (ShouldTrackTarget && canTrack)
            rig.RotateToward(currentTarget.position, rotateSpeed * RotationSpeedMultiplier, UsePitchAim);

        OnFireUpdate(canTrack);
    }

    Transform FindTarget()
    {
        EnemyRegistry registry = EnemyRegistry.Instance;
        if (registry == null)
            return null;

        Vector3 searchPosition = rig != null ? rig.GetAimOriginPosition() : transform.position;
        Enemy enemy = registry.GetNearest(searchPosition);
        if (enemy == null)
            return null;

        if (!IsWithinTargetingRange(searchPosition, enemy.transform.position))
            return null;

        return enemy.transform;
    }

    protected bool IsAimAligned(float maxAngle)
    {
        return rig != null
            && currentTarget != null
            && rig.IsAligned(currentTarget.position, maxAngle, UsePitchAim);
    }

    protected Transform GetFirePoint(int shotIndex = 0)
    {
        return rig != null ? rig.GetEffectPoint() ?? rig.GetFirePoint(shotIndex) : null;
    }

    protected Vector3 GetAimDirection(Vector3 targetPosition)
    {
        if (rig != null)
            return rig.GetFireDirection(targetPosition, UsePitchAim);

        Vector3 fallbackDirection = targetPosition - transform.position;
        return fallbackDirection.sqrMagnitude > 0.001f ? fallbackDirection.normalized : transform.forward;
    }

    protected void TriggerCameraShake(float intensity)
    {
        CameraTrainFollow cameraFollow = TrainController.Instance != null ? TrainController.Instance.GetCamera() : null;
        if (cameraFollow != null)
            cameraFollow.PlayFireShake(intensity);
    }

    protected bool IsWithinTargetingRange(Vector3 origin, Vector3 targetPosition)
    {
        if (targetingRange <= 0f)
            return true;

        Vector3 flatOffset = targetPosition - origin;
        flatOffset.y = 0f;
        return flatOffset.sqrMagnitude <= targetingRange * targetingRange;
    }

    void ResolveRig()
    {
        if (rig == null)
            rig = GetComponent<TurretRig>();
    }

    protected abstract void OnFireUpdate(bool hasTarget);
}
