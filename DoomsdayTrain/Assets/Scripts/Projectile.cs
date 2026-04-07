using UnityEngine;

public class Projectile : MonoBehaviour
{
    [Header("拖尾")]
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

    public void Init(Vector3 dir, float spd, float dmg, float aoeRadius, string vfxName, float range = 250f)
    {
        direction = dir.normalized;
        speed = spd;
        damage = dmg;
        explosionRadius = aoeRadius;
        explosionVfxName = vfxName;
        maxRange = range;
        startPos = transform.position;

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
        float step = speed * Time.deltaTime;

        // Raycast 防穿透
        RaycastHit hit;
        if (Physics.Raycast(transform.position, direction, out hit, step))
        {
            transform.position = hit.point;
            HandleHit(hit.collider);
            return;
        }

        transform.position += direction * step;
        if (Vector3.Distance(startPos, transform.position) >= maxRange)
            Destroy(gameObject);
    }

    void HandleHit(Collider other)
    {
        if (other.CompareTag("Enemy"))
        {
            if (explosionRadius > 0f)
                Explode();
            else
            {
                Enemy enemy = other.GetComponent<Enemy>();
                if (enemy != null)
                    enemy.TakeDamage(damage);
            }
            Destroy(gameObject);
        }
        else if (explosionRadius > 0f)
        {
            Explode();
            Destroy(gameObject);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        HandleHit(other);
    }

    void Explode()
    {
        // 爆炸特效
        if (!string.IsNullOrEmpty(explosionVfxName))
        {
            GameObject vfxPrefab = Resources.Load<GameObject>(explosionVfxName);
            if (vfxPrefab != null)
            {
                GameObject vfx = Instantiate(vfxPrefab, transform.position, Quaternion.identity);
                Destroy(vfx, 3f);
            }
        }

        // AOE 伤害
        Collider[] hits = Physics.OverlapSphere(transform.position, explosionRadius);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].CompareTag("Enemy"))
            {
                Enemy enemy = hits[i].GetComponent<Enemy>();
                if (enemy != null)
                    enemy.TakeDamage(damage);
            }
        }
    }
}
