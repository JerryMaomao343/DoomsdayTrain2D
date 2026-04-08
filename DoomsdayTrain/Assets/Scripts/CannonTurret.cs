using UnityEngine;

public class CannonTurret : TurretBase
{
    [Header("Cannon")]
    [SerializeField] private float chargeTime = 15f;
    [SerializeField] private float aimTolerance = 4f;
    [SerializeField] private float cannonballSpeed = 30f;
    [SerializeField] private float damage = 80f;
    [SerializeField] private float explosionRadius = 5f;
    [SerializeField] private GameObject cannonballPrefab;

    private GameObject muzzleVfxPrefab;
    private float chargeTimer;
    private bool isCharged;
    private Transform lockedTarget;

    protected override bool ShouldTrackTarget => isCharged && currentTarget != null;
    protected override bool ShouldReturnToRest => false;
    protected override float RotationSpeedMultiplier => 0.5f;

    protected override void Awake()
    {
        base.Awake();
        muzzleVfxPrefab = Resources.Load<GameObject>("FireballMuzzleRed");
    }

    protected override Transform SelectTarget(Transform detectedTarget)
    {
        if (!isCharged)
        {
            lockedTarget = null;
            return null;
        }

        if (lockedTarget == null)
            lockedTarget = detectedTarget;

        return lockedTarget;
    }

    protected override void OnFireUpdate(bool hasTarget)
    {
        if (!isCharged)
        {
            chargeTimer += Time.deltaTime;
            if (chargeTimer >= chargeTime)
            {
                chargeTimer = chargeTime;
                isCharged = true;
            }
            return;
        }

        if (!hasTarget)
            return;

        if (!IsAimAligned(aimTolerance))
            return;

        Fire();
        chargeTimer = 0f;
        isCharged = false;
        lockedTarget = null;
    }

    void Fire()
    {
        if (effectPoint == null || cannonballPrefab == null || currentTarget == null) return;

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

        projectile.Init(dir, cannonballSpeed, damage, explosionRadius, "FireballExplosionYellow", 250f, transform);
    }
}
