using UnityEngine;

public class CannonTurret : TurretBase
{
    private enum CannonCyclePhase
    {
        Charging,
        ReadyToLock,
        Aiming,
        Fired
    }

    [Header("Cannon")]
    [SerializeField] private float chargeTime = 15f;
    [SerializeField] private float aimTolerance = 4f;
    [SerializeField] private float cannonballSpeed = 30f;
    [SerializeField] private float damage = 80f;
    [SerializeField] private float explosionRadius = 5f;
    [SerializeField] private float projectileRange = 250f;
    [SerializeField] private GameObject cannonballPrefab;
    [SerializeField] private GameObject muzzleVfxPrefab;
    [SerializeField] private GameObject explosionVfxPrefab;

    private float chargeTimer;
    private Transform lockedTarget;
    private bool hasLockedThisCycle;
    private CannonCyclePhase cyclePhase = CannonCyclePhase.Charging;

    protected override bool ShouldTrackTarget => cyclePhase == CannonCyclePhase.Aiming && currentTarget != null;
    protected override bool ShouldReturnToRest => false;
    protected override float RotationSpeedMultiplier => 0.5f;

    protected override Transform SelectTarget(Transform detectedTarget)
    {
        if (cyclePhase != CannonCyclePhase.ReadyToLock && cyclePhase != CannonCyclePhase.Aiming)
            return null;

        if (!hasLockedThisCycle && detectedTarget != null)
        {
            lockedTarget = detectedTarget;
            hasLockedThisCycle = true;
        }

        return lockedTarget;
    }

    protected override void OnFireUpdate(bool hasTarget)
    {
        if (cyclePhase == CannonCyclePhase.Charging)
        {
            chargeTimer += Time.deltaTime;
            if (chargeTimer >= chargeTime)
            {
                chargeTimer = chargeTime;
                cyclePhase = CannonCyclePhase.ReadyToLock;
                hasLockedThisCycle = false;
                lockedTarget = null;
            }
            return;
        }

        if (!hasLockedThisCycle)
            return;

        if (!hasTarget)
        {
            if (lockedTarget == null)
                BeginCharging();
            return;
        }

        cyclePhase = CannonCyclePhase.Aiming;
        if (!IsAimAligned(aimTolerance))
            return;

        Fire();
        cyclePhase = CannonCyclePhase.Fired;
        BeginCharging();
    }

    void Fire()
    {
        if (effectPoint == null || cannonballPrefab == null || currentTarget == null)
            return;

        Vector3 direction = (currentTarget.position - body.position).normalized;
        TriggerCameraShake(1f);

        if (muzzleVfxPrefab != null)
        {
            GameObject muzzleVfx = Instantiate(muzzleVfxPrefab, effectPoint.position, Quaternion.LookRotation(direction));
            Destroy(muzzleVfx, 3f);
        }

        GameObject projectileObject = Instantiate(cannonballPrefab, effectPoint.position, Quaternion.LookRotation(direction));
        Projectile projectile = projectileObject.GetComponent<Projectile>();
        if (projectile == null)
            projectile = projectileObject.AddComponent<Projectile>();

        projectile.Init(direction, cannonballSpeed, damage, explosionRadius, explosionVfxPrefab, projectileRange, transform);
    }

    void BeginCharging()
    {
        chargeTimer = 0f;
        lockedTarget = null;
        hasLockedThisCycle = false;
        currentTarget = null;
        cyclePhase = CannonCyclePhase.Charging;
    }
}
