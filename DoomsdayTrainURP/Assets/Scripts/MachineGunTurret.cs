using UnityEngine;

public class MachineGunTurret : TurretBase
{
    [Header("Machine Gun")]
    [SerializeField] private float fireInterval = 0.3f;
    [SerializeField] private float bulletSpeed = 50f;
    [SerializeField] private float damage = 10f;
    [SerializeField] private float projectileRange = 250f;
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private GameObject muzzleVfxPrefab;

    private GameObject muzzleVfxInstance;
    private Vector3 muzzleVfxOriginalScale;
    private float nextFireTime;

    void Start()
    {
        Transform firePoint = GetFirePoint();
        if (muzzleVfxPrefab == null || firePoint == null)
            return;

        muzzleVfxInstance = Instantiate(muzzleVfxPrefab, firePoint.position, firePoint.rotation);
        muzzleVfxOriginalScale = muzzleVfxInstance.transform.localScale;
        muzzleVfxInstance.SetActive(false);
    }

    protected override void OnFireUpdate(bool hasTarget)
    {
        UpdateMuzzleVfx(hasTarget);

        if (!hasTarget)
        {
            nextFireTime = 0f;
            return;
        }

        if (Time.time < nextFireTime)
            return;

        nextFireTime = Time.time + fireInterval;
        Fire();
    }

    void Fire()
    {
        Transform firePoint = GetFirePoint();
        if (firePoint == null || bulletPrefab == null || currentTarget == null)
            return;

        Vector3 direction = GetAimDirection(currentTarget.position);
        GameObject projectileObject = Instantiate(bulletPrefab, firePoint.position, Quaternion.LookRotation(direction));
        Projectile projectile = projectileObject.GetComponent<Projectile>();
        if (projectile == null)
            projectile = projectileObject.AddComponent<Projectile>();

        projectile.Init(direction, bulletSpeed, damage, 0f, null, projectileRange, transform);
    }

    void UpdateMuzzleVfx(bool hasTarget)
    {
        if (muzzleVfxInstance == null)
            return;

        muzzleVfxInstance.SetActive(hasTarget);
        if (!hasTarget || currentTarget == null)
            return;

        Transform firePoint = GetFirePoint();
        if (firePoint == null)
            return;

        muzzleVfxInstance.transform.position = firePoint.position;
        Vector3 direction = GetAimDirection(currentTarget.position);
        if (direction.sqrMagnitude > 0.001f)
            muzzleVfxInstance.transform.rotation = Quaternion.LookRotation(direction);

        muzzleVfxInstance.transform.localScale = muzzleVfxOriginalScale;
    }

    void OnDestroy()
    {
        if (muzzleVfxInstance != null)
            Destroy(muzzleVfxInstance);
    }
}
