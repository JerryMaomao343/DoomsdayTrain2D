using UnityEngine;

public class CannonTurret : TurretBase
{
    [Header("Cannon")]
    [SerializeField] private float chargeTime = 15f;
    [SerializeField] private float cannonballSpeed = 30f;
    [SerializeField] private float damage = 80f;
    [SerializeField] private float explosionRadius = 5f;
    [SerializeField] private GameObject cannonballPrefab;

    private GameObject muzzleVfxPrefab;
    private float chargeTimer;

    protected override void Awake()
    {
        base.Awake();
        muzzleVfxPrefab = Resources.Load<GameObject>("FireballMuzzleRed");
    }

    protected override void OnFireUpdate(bool hasTarget)
    {
        if (!hasTarget)
        {
            chargeTimer = 0f;
            return;
        }

        chargeTimer += Time.deltaTime;
        if (chargeTimer >= chargeTime)
        {
            Fire();
            chargeTimer = 0f;
        }
    }

    void Fire()
    {
        if (effectPoint == null || cannonballPrefab == null) return;

        Vector3 dir = (currentTarget.position - body.position).normalized;
        TriggerCameraShake(1f);

        if (muzzleVfxPrefab != null)
        {
            GameObject vfx = Instantiate(muzzleVfxPrefab, effectPoint.position, Quaternion.LookRotation(dir));
            Destroy(vfx, 3f);
        }

        GameObject projectileObject = Instantiate(cannonballPrefab, effectPoint.position, Quaternion.LookRotation(dir));
        Projectile projectile = projectileObject.GetComponent<Projectile>();
        if (projectile == null)
            projectile = projectileObject.AddComponent<Projectile>();

        projectile.Init(dir, cannonballSpeed, damage, explosionRadius, "FireballExplosionYellow");
    }
}
