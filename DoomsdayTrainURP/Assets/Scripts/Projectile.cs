using UnityEngine;
using System.Collections.Generic;

public class Projectile : MonoBehaviour
{
    [Header("Trail")]
    [ColorUsage(true, true)]
    [SerializeField] private Color trailColor = new Color(3f, 2.4f, 0.6f, 1f);
    [SerializeField] private float trailWidth = 0.15f;
    [SerializeField] private float trailTime = 0.15f;

    private Vector3 direction;
    private float speed;
    private float damage;
    private float explosionRadius;
    private float maxRange;
    private Vector3 startPosition;
    private Transform ownerRoot;
    private Collider[] ownerColliders;
    private Collider projectileCollider;
    private GameObject impactVfxPrefab;
    private bool hasImpacted;
    private Material runtimeTrailMaterial;
    private readonly RaycastHit[] raycastHits = new RaycastHit[8];
    private readonly HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();

    public void Init(Vector3 projectileDirection, float projectileSpeed, float projectileDamage, float aoeRadius, GameObject impactVfx, float range = 250f, Transform owner = null)
    {
        direction = projectileDirection.normalized;
        speed = projectileSpeed;
        damage = projectileDamage;
        explosionRadius = aoeRadius;
        impactVfxPrefab = impactVfx;
        maxRange = range;
        startPosition = transform.position;
        ownerRoot = owner;
        projectileCollider = GetComponent<Collider>();
        ownerColliders = ownerRoot != null ? ownerRoot.GetComponentsInChildren<Collider>(true) : null;

        IgnoreOwnerCollisions();

        if (aoeRadius <= 0f)
            SetupTrail();
    }

    void Update()
    {
        if (hasImpacted)
            return;

        float step = speed * Time.deltaTime;
        if (step <= 0f)
            return;

        if (TryHitAlongPath(step))
            return;

        transform.position += direction * step;
        if ((transform.position - startPosition).sqrMagnitude >= maxRange * maxRange)
            Destroy(gameObject);
    }

    void OnTriggerEnter(Collider other)
    {
        HandleHit(other);
    }

    void OnCollisionEnter(Collision collision)
    {
        if (collision.contactCount > 0)
            transform.position = collision.GetContact(0).point;

        HandleHit(collision.collider);
    }

    void OnDestroy()
    {
        if (runtimeTrailMaterial != null)
            Destroy(runtimeTrailMaterial);
    }

    bool TryHitAlongPath(float step)
    {
        int hitCount = Physics.RaycastNonAlloc(transform.position, direction, raycastHits, step, ~0, QueryTriggerInteraction.Collide);
        if (hitCount <= 0)
            return false;

        System.Array.Sort(raycastHits, 0, hitCount, RaycastHitDistanceComparer.Instance);

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = raycastHits[i];
            if (ShouldIgnoreCollider(hit.collider))
                continue;

            transform.position = hit.point;
            HandleHit(hit.collider);
            return true;
        }

        transform.position += direction * step;
        return true;
    }

    void HandleHit(Collider other)
    {
        if (hasImpacted || ShouldIgnoreCollider(other))
            return;

        hasImpacted = true;

        if (explosionRadius > 0f)
            Explode();
        else
            ApplyDamage(other, damage);

        Destroy(gameObject);
    }

    void Explode()
    {
        SpawnImpactVfx();
        damagedTargets.Clear();

        Collider[] hits = Physics.OverlapSphere(transform.position, explosionRadius, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < hits.Length; i++)
        {
            if (ShouldIgnoreCollider(hits[i]))
                continue;

            ApplyDamage(hits[i], damage);
        }
    }

    void SpawnImpactVfx()
    {
        if (impactVfxPrefab == null)
            return;

        GameObject impactVfx = Instantiate(impactVfxPrefab, transform.position, Quaternion.identity);
        Destroy(impactVfx, 3f);
    }

    void ApplyDamage(Collider hitCollider, float amount)
    {
        IDamageable damageable = FindDamageable(hitCollider);
        if (damageable == null)
            return;

        if (explosionRadius > 0f && !damagedTargets.Add(damageable))
            return;

        damageable.TakeDamage(amount);
    }

    IDamageable FindDamageable(Component source)
    {
        if (source == null)
            return null;

        MonoBehaviour[] behaviours = source.GetComponentsInParent<MonoBehaviour>(true);
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IDamageable damageable)
                return damageable;
        }

        return null;
    }

    bool ShouldIgnoreCollider(Collider other)
    {
        if (other == null)
            return true;

        if (other.transform == transform || other.transform.IsChildOf(transform))
            return true;

        if (ownerRoot != null && other.transform.IsChildOf(ownerRoot))
            return true;

        return false;
    }

    void IgnoreOwnerCollisions()
    {
        if (projectileCollider == null || ownerColliders == null)
            return;

        for (int i = 0; i < ownerColliders.Length; i++)
        {
            if (ownerColliders[i] != null)
                Physics.IgnoreCollision(projectileCollider, ownerColliders[i], true);
        }
    }

    void SetupTrail()
    {
        TrailRenderer trail = GetComponent<TrailRenderer>();
        if (trail == null)
            trail = gameObject.AddComponent<TrailRenderer>();

        trail.time = trailTime;
        trail.startWidth = trailWidth;
        trail.endWidth = 0f;
        trail.numCornerVertices = 2;

        if (trail.sharedMaterial == null)
        {
            runtimeTrailMaterial = new Material(Shader.Find("Standard"));
            runtimeTrailMaterial.EnableKeyword("_EMISSION");
            runtimeTrailMaterial.SetColor("_Color", Color.black);
            runtimeTrailMaterial.SetColor("_EmissionColor", trailColor);
            runtimeTrailMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            trail.material = runtimeTrailMaterial;
        }

        trail.startColor = Color.white;
        trail.endColor = new Color(1f, 1f, 1f, 0f);
    }

    private sealed class RaycastHitDistanceComparer : IComparer<RaycastHit>
    {
        public static readonly RaycastHitDistanceComparer Instance = new RaycastHitDistanceComparer();

        public int Compare(RaycastHit x, RaycastHit y)
        {
            return x.distance.CompareTo(y.distance);
        }
    }
}
