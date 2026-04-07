using UnityEngine;

public abstract class TurretBase : MonoBehaviour
{
    [Header("炮塔基础")]
    [SerializeField] protected float detectionRange = 30f;
    [SerializeField] protected float rotateSpeed = 5f;

    protected Transform body;
    protected Transform effectPoint;
    protected Transform currentTarget;

    protected virtual void Awake()
    {
        // 兼容 Body / body
        body = transform.Find("Body");
        if (body == null) body = transform.Find("body");

        if (body != null)
            effectPoint = body.GetComponentInChildren<Transform>().Find("barrel/EffectPoint")
                          ?? body.FindDeep("EffectPoint");
    }

    protected virtual void Update()
    {
        FindTarget();
        if (currentTarget != null)
            RotateToTarget();
        OnFireUpdate(currentTarget != null);
    }

    void FindTarget()
    {
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        float closest = float.MaxValue;
        Transform best = null;

        for (int i = 0; i < enemies.Length; i++)
        {
            float dist = Vector3.Distance(transform.position, enemies[i].transform.position);
            if (dist < closest)
            {
                closest = dist;
                best = enemies[i].transform;
            }
        }
        currentTarget = best;
    }

    void RotateToTarget()
    {
        if (body == null) return;

        Vector3 dir = currentTarget.position - body.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;

        Quaternion targetRot = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 90f, 0f);
        body.rotation = Quaternion.Slerp(body.rotation, targetRot, Time.deltaTime * rotateSpeed);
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
