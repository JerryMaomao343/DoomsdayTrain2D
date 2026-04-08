using UnityEngine;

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
    private string explosionVfxName;
    private float maxRange;
    private Vector3 startPos;
    private Transform ownerRoot;
    private Collider[] ownerColliders;
    private Collider projectileCollider;
    private bool hasImpacted;

    public void Init(Vector3 dir, float spd, float dmg, float aoeRadius, string vfxName, float range = 250f, Transform owner = null)
    {
        direction = dir.normalized;
        speed = spd;
        damage = dmg;
        explosionRadius = aoeRadius;
        explosionVfxName = vfxName;
        maxRange = range;
        startPos = transform.position;
        ownerRoot = owner;
        projectileCollider = GetComponent<Collider>();
        ownerColliders = ownerRoot != null ? ownerRoot.GetComponentsInChildren<Collider>(true) : null;

        IgnoreOwnerCollisions();

        if (aoeRadius <= 0f)
            SetupTrail();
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

        Material mat = new Material(Shader.Find("Standard"));
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_Color", Color.black);
        mat.SetColor("_EmissionColor", trailColor);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        trail.material = mat;
        trail.startColor = Color.white;
        trail.endColor = new Color(1f, 1f, 1f, 0f);
    }

    void Update()
    {
        if (hasImpacted) return;

        float step = speed * Time.deltaTime;

        if (Physics.Raycast(transform.position, direction, out RaycastHit hit, step, ~0, QueryTriggerInteraction.Collide))
        {
            if (ShouldIgnoreCollider(hit.collider))
            {
                transform.position += direction * step;
            }
            else
            {
                transform.position = hit.point;
                HandleHit(hit.collider);
            }
            return;
        }

        transform.position += direction * step;
        if (Vector3.Distance(startPos, transform.position) >= maxRange)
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

    void HandleHit(Collider other)
    {
        if (hasImpacted || ShouldIgnoreCollider(other))
            return;

        hasImpacted = true;

        if (explosionRadius > 0f)
        {
            Explode();
        }
        else
        {
            DamageEnemy(other, damage);
        }

        Destroy(gameObject);
    }

    void Explode()
    {
        if (!string.IsNullOrEmpty(explosionVfxName))
        {
            GameObject vfxPrefab = Resources.Load<GameObject>(explosionVfxName);
            if (vfxPrefab != null)
            {
                GameObject vfx = Instantiate(vfxPrefab, transform.position, Quaternion.identity);
                Destroy(vfx, 3f);
            }
        }

        Collider[] hits = Physics.OverlapSphere(transform.position, explosionRadius, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < hits.Length; i++)
        {
            if (ShouldIgnoreCollider(hits[i]))
                continue;

            DamageEnemy(hits[i], damage);
        }
    }

    void DamageEnemy(Collider hitCollider, float amount)
    {
        Enemy enemy = hitCollider.GetComponent<Enemy>();
        if (enemy == null)
            enemy = hitCollider.GetComponentInParent<Enemy>();

        if (enemy != null)
            enemy.TakeDamage(amount);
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
}
