using UnityEngine;

public class CannonTurret : TurretBase
{
    [Header("加农炮")]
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

        // 枪口特效 — 朝向目标，不继承父缩放
        if (muzzleVfxPrefab != null)
        {
            GameObject vfx = Instantiate(muzzleVfxPrefab, effectPoint.position, Quaternion.LookRotation(dir));
            Destroy(vfx, 3f);
        }

        // 炮弹
        GameObject go = Instantiate(cannonballPrefab, effectPoint.position, Quaternion.LookRotation(dir));
        Projectile proj = go.GetComponent<Projectile>();
        if (proj == null) proj = go.AddComponent<Projectile>();
        proj.Init(dir, cannonballSpeed, damage, explosionRadius, "FireballExplosionYellow");
    }
}
