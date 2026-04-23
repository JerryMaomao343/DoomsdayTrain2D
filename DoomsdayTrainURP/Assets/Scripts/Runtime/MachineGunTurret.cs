using UnityEngine;

public class MachineGunTurret : TurretBase
{
    [Header("Machine Gun")]
    [SerializeField] private float fireInterval = 0.3f;
    [SerializeField] private int magazineSize = 16;
    [SerializeField] private float reloadDurationOverride = -1f;
    [SerializeField] private float bulletSpeed = 50f;
    [SerializeField] private float damage = 10f;
    [SerializeField] private float projectileRange = 250f;
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private GameObject muzzleVfxPrefab;
    [SerializeField] private TurretAudioPlayer audioPlayer;
    [SerializeField] private int projectilePoolPrewarmCount = 24;

    private GameObject muzzleVfxInstance;
    private Vector3 muzzleVfxOriginalScale;
    private float nextFireTime;
    private float reloadFinishTime;
    private int shotsFiredInMagazine;
    private bool isReloading;

    protected override void Reset()
    {
        base.Reset();
        ResolveAudioPlayer();
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        ResolveAudioPlayer();
        magazineSize = Mathf.Max(1, magazineSize);
    }

    protected override void Awake()
    {
        base.Awake();
        ResolveAudioPlayer();
        shotsFiredInMagazine = 0;
        isReloading = false;

        if (bulletPrefab != null)
            CombatObjectPool.Prewarm(bulletPrefab, Mathf.Max(0, projectilePoolPrewarmCount));
    }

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
        if (isReloading && Time.time >= reloadFinishTime)
            FinishReload();

        UpdateMuzzleVfx(hasTarget && !isReloading);

        if (!hasTarget)
        {
            nextFireTime = 0f;
            audioPlayer?.StopFireBurst();
            return;
        }

        if (isReloading)
            return;

        MaintainFireBurstLoop();

        if (Time.time < nextFireTime)
            return;

        if (!Fire())
        {
            audioPlayer?.StopFireBurst();
            return;
        }

        if (shotsFiredInMagazine <= 0)
            audioPlayer?.PlayFireBurst();

        shotsFiredInMagazine++;
        nextFireTime = Time.time + fireInterval;

        if (shotsFiredInMagazine >= magazineSize)
            BeginReload();
    }

    void MaintainFireBurstLoop()
    {
        if (audioPlayer == null)
            return;

        if (shotsFiredInMagazine <= 0)
            return;

        if (!audioPlayer.IsFireBurstPlaying)
            audioPlayer.PlayFireBurst();
    }

    bool Fire()
    {
        Transform firePoint = GetFirePoint();
        if (firePoint == null || bulletPrefab == null || currentTarget == null)
            return false;

        Vector3 direction = GetAimDirection(currentTarget.position);
        GameObject projectileObject = CombatObjectPool.Spawn(bulletPrefab, firePoint.position, Quaternion.LookRotation(direction));
        Projectile projectile = projectileObject.GetComponent<Projectile>();
        if (projectile == null)
            projectile = projectileObject.AddComponent<Projectile>();

        projectile.Init(direction, bulletSpeed, damage, 0f, null, projectileRange, transform);
        return true;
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
        if (audioPlayer != null)
            audioPlayer.StopAll();

        if (muzzleVfxInstance != null)
            Destroy(muzzleVfxInstance);
    }

    void OnDisable()
    {
        if (audioPlayer != null)
            audioPlayer.StopAll();
    }

    void ResolveAudioPlayer()
    {
        if (audioPlayer == null)
            audioPlayer = GetComponent<TurretAudioPlayer>();
    }

    void BeginReload()
    {
        isReloading = true;
        reloadFinishTime = Time.time + GetReloadDuration();
        shotsFiredInMagazine = 0;
        audioPlayer?.StopFireBurst();
        audioPlayer?.PlayReload();
    }

    void FinishReload()
    {
        isReloading = false;
        reloadFinishTime = 0f;
    }

    float GetReloadDuration()
    {
        if (reloadDurationOverride > 0f)
            return reloadDurationOverride;

        if (audioPlayer != null && audioPlayer.ReloadDuration > 0f)
            return audioPlayer.ReloadDuration;

        return fireInterval;
    }
}
