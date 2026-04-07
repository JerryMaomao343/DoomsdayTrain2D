using UnityEngine;

public class MachineGunTurret : TurretBase
{
    [Header("Machine Gun")]
    [SerializeField] private float fireInterval = 0.3f;
    [SerializeField] private float bulletSpeed = 50f;
    [SerializeField] private float damage = 10f;
    [SerializeField] private GameObject bulletPrefab;

    private GameObject muzzleVfx;
    private Vector3 vfxOriginalScale;
    private float nextFireTime;

    protected override void Awake()
    {
        base.Awake();
    }

    void Start()
    {
        GameObject vfxPrefab = Resources.Load<GameObject>("MinigunMuzzleStandard");
        if (vfxPrefab != null && effectPoint != null)
        {
            muzzleVfx = Instantiate(vfxPrefab, effectPoint.position, effectPoint.rotation);
            vfxOriginalScale = muzzleVfx.transform.localScale;
            muzzleVfx.SetActive(false);
        }
    }

    protected override void OnFireUpdate(bool hasTarget)
    {
        if (muzzleVfx != null)
        {
            muzzleVfx.SetActive(hasTarget);
            if (hasTarget)
            {
                muzzleVfx.transform.position = effectPoint.position;
                Vector3 dir = currentTarget.position - effectPoint.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f)
                    muzzleVfx.transform.rotation = Quaternion.LookRotation(dir);
                muzzleVfx.transform.localScale = vfxOriginalScale;
            }
        }

        if (!hasTarget)
        {
            nextFireTime = 0f;
            return;
        }

        if (Time.time < nextFireTime) return;
        nextFireTime = Time.time + fireInterval;

        Fire();
    }

    void Fire()
    {
        if (effectPoint == null || bulletPrefab == null) return;

        Vector3 dir = (currentTarget.position - body.position).normalized;
        TriggerCameraShake(0.3f);

        GameObject projectileObject = Instantiate(bulletPrefab, effectPoint.position, Quaternion.LookRotation(dir));
        Projectile projectile = projectileObject.GetComponent<Projectile>();
        if (projectile == null)
            projectile = projectileObject.AddComponent<Projectile>();

        projectile.Init(dir, bulletSpeed, damage, 0f, null);
    }
}
