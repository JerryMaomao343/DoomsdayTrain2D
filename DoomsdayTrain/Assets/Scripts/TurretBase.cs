using UnityEngine;

public abstract class TurretBase : MonoBehaviour
{
    [Header("Turret")]
    [SerializeField] protected float rotateSpeed = 5f;
    [SerializeField] protected float modelYawOffset = 90f;

    protected Transform body;
    protected Transform effectPoint;
    protected Transform currentTarget;
    protected Quaternion restRotation;

    protected virtual void Awake()
    {
        body = transform.Find("Body");
        if (body == null)
            body = transform.Find("body");

        if (body != null)
        {
            effectPoint = body.GetComponentInChildren<Transform>().Find("barrel/EffectPoint")
                       ?? body.FindDeep("EffectPoint");
            restRotation = body.rotation;
        }
    }

    protected virtual void Update()
    {
        currentTarget = SelectTarget(FindTarget());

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
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        float closestSqrDistance = float.MaxValue;
        Transform best = null;

        for (int i = 0; i < enemies.Length; i++)
        {
            Transform candidate = enemies[i].transform;
            Vector3 toTarget = candidate.position - transform.position;
            toTarget.y = 0f;

            float sqrDistance = toTarget.sqrMagnitude;
            if (sqrDistance < 0.001f)
                continue;

            if (sqrDistance < closestSqrDistance)
            {
                closestSqrDistance = sqrDistance;
                best = candidate;
            }
        }

        return best;
    }

    void RotateToTarget()
    {
        if (body == null || currentTarget == null) return;

        Vector3 toTarget = currentTarget.position - body.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.001f) return;

        Quaternion targetRotation = Quaternion.LookRotation(toTarget) * Quaternion.Euler(0f, modelYawOffset, 0f);
        body.rotation = Quaternion.Slerp(body.rotation, targetRotation, Time.deltaTime * rotateSpeed * RotationSpeedMultiplier);
    }

    void RotateToRest()
    {
        if (body == null) return;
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

    protected abstract void OnFireUpdate(bool hasTarget);
}

public static class TransformExtensions
{
    public static Transform FindDeep(this Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name) return child;
            Transform found = child.FindDeep(name);
            if (found != null) return found;
        }
        return null;
    }
}
