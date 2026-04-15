using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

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
    [SerializeField] private AudioClip explosionSfxClip;
    [SerializeField] private TurretAudioPlayer audioPlayer;
    [SerializeField] private int projectilePoolPrewarmCount = 6;
    [SerializeField] private int muzzleVfxPoolPrewarmCount = 4;
    [SerializeField] private int explosionVfxPoolPrewarmCount = 6;

    private float chargeTimer;
    private Transform lockedTarget;
    private bool hasLockedThisCycle;
    private CannonCyclePhase cyclePhase = CannonCyclePhase.Charging;

    protected override bool ShouldTrackTarget => cyclePhase == CannonCyclePhase.Aiming && currentTarget != null;
    protected override float RotationSpeedMultiplier => 0.5f;

    protected override void Reset()
    {
        base.Reset();
        ResolveAudioPlayer();
        AssignDefaultExplosionSfxIfMissing();
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        ResolveAudioPlayer();
        AssignDefaultExplosionSfxIfMissing();
    }

    protected override void Awake()
    {
        base.Awake();
        ResolveAudioPlayer();
        PrewarmCombatPools();
    }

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
        Transform firePoint = GetFirePoint();
        if (firePoint == null || cannonballPrefab == null || currentTarget == null)
            return;

        Vector3 direction = GetAimDirection(currentTarget.position);
        TriggerCameraShake(1f);
        audioPlayer?.PlayFire();

        if (muzzleVfxPrefab != null)
        {
            GameObject muzzleVfx = CombatObjectPool.Spawn(muzzleVfxPrefab, firePoint.position, Quaternion.LookRotation(direction));
            CombatPoolAutoReturn autoReturn = muzzleVfx.GetComponent<CombatPoolAutoReturn>();
            if (autoReturn == null)
                autoReturn = muzzleVfx.AddComponent<CombatPoolAutoReturn>();

            autoReturn.Schedule(3f);
        }

        GameObject projectileObject = CombatObjectPool.Spawn(cannonballPrefab, firePoint.position, Quaternion.LookRotation(direction));
        Projectile projectile = projectileObject.GetComponent<Projectile>();
        if (projectile == null)
            projectile = projectileObject.AddComponent<Projectile>();

        projectile.Init(direction, cannonballSpeed, damage, explosionRadius, explosionVfxPrefab, projectileRange, transform, explosionSfxClip);
    }

    void BeginCharging()
    {
        chargeTimer = 0f;
        lockedTarget = null;
        hasLockedThisCycle = false;
        currentTarget = null;
        cyclePhase = CannonCyclePhase.Charging;
    }

    void OnDisable()
    {
        if (audioPlayer != null)
            audioPlayer.StopAll();
    }

    void OnDestroy()
    {
        if (audioPlayer != null)
            audioPlayer.StopAll();
    }

    void ResolveAudioPlayer()
    {
        if (audioPlayer == null)
            audioPlayer = GetComponent<TurretAudioPlayer>();
    }

    void PrewarmCombatPools()
    {
        if (cannonballPrefab != null)
            CombatObjectPool.Prewarm(cannonballPrefab, Mathf.Max(0, projectilePoolPrewarmCount));

        if (muzzleVfxPrefab != null)
            CombatObjectPool.Prewarm(muzzleVfxPrefab, Mathf.Max(0, muzzleVfxPoolPrewarmCount));

        if (explosionVfxPrefab != null)
            CombatObjectPool.Prewarm(explosionVfxPrefab, Mathf.Max(0, explosionVfxPoolPrewarmCount));
    }

    void AssignDefaultExplosionSfxIfMissing()
    {
#if UNITY_EDITOR
        if (explosionSfxClip == null)
        {
            string[] guids = AssetDatabase.FindAssets("poly_explosion_fireball3 t:AudioClip");
            if (guids != null && guids.Length > 0)
            {
                string clipPath = AssetDatabase.GUIDToAssetPath(guids[0]);
                explosionSfxClip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
            }
        }
#endif
    }
}
