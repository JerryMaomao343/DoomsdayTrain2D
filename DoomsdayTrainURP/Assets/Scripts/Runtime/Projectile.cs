using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Rendering;

public class Projectile : MonoBehaviour, ICombatPoolCallbacks
{
    private const float ImpactAudioObservedVolumeMultiplier = 0.1f;
    private const float ImpactAudioObservedLowPassCutoff = 900f;
    private const float ImpactAudioMinDistance = 3f;
    private const float ImpactAudioMaxDistance = 60f;
    private const int ImpactAudioEmitterPrewarmCount = 8;

    [Header("Trail")]
    [ColorUsage(true, true)]
    [SerializeField] private Color trailColor = new Color(3f, 2.4f, 0.6f, 1f);
    [SerializeField] private float trailWidth = 0.15f;
    [SerializeField] private float trailTime = 0.15f;
    [SerializeField] private bool autoCreateTrailIfMissing = true;
    [SerializeField] private Material defaultTrailMaterial;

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
    private AudioClip impactSfxClip;
    private bool hasImpacted;
    private Material runtimeTrailMaterial;
    private readonly RaycastHit[] raycastHits = new RaycastHit[8];
    private readonly HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();
    private static bool impactAudioPoolPrewarmed;

    private void Awake()
    {
        EnsureImpactAudioPoolPrewarmed();
        projectileCollider = GetComponent<Collider>();
    }

    public void Init(Vector3 projectileDirection, float projectileSpeed, float projectileDamage, float aoeRadius, GameObject impactVfx, float range = 250f, Transform owner = null, AudioClip impactSfx = null)
    {
        ResetIgnoredOwnerCollisions();
        direction = projectileDirection.normalized;
        speed = projectileSpeed;
        damage = projectileDamage;
        explosionRadius = aoeRadius;
        impactVfxPrefab = impactVfx;
        impactSfxClip = impactSfx;
        maxRange = range;
        startPosition = transform.position;
        ownerRoot = owner;
        ownerColliders = ownerRoot != null ? ownerRoot.root.GetComponentsInChildren<Collider>(true) : null;
        hasImpacted = false;
        damagedTargets.Clear();
        ResetTrailState();

        IgnoreOwnerCollisions();

        if (aoeRadius <= 0f)
            SetupTrail();
    }

    public void OnSpawnedFromPool()
    {
        hasImpacted = false;
        damagedTargets.Clear();
        ResetTrailState();
    }

    public void OnReturnedToPool()
    {
        ResetIgnoredOwnerCollisions();
        hasImpacted = false;
        direction = Vector3.zero;
        speed = 0f;
        damage = 0f;
        explosionRadius = 0f;
        maxRange = 0f;
        ownerRoot = null;
        ownerColliders = null;
        impactVfxPrefab = null;
        impactSfxClip = null;
        damagedTargets.Clear();
        ResetTrailState();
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
            ReleaseToPool();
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
        ResetIgnoredOwnerCollisions();

        if (runtimeTrailMaterial != null)
            Destroy(runtimeTrailMaterial);
    }

    bool TryHitAlongPath(float step)
    {
        int hitCount = Physics.RaycastNonAlloc(transform.position, direction, raycastHits, step, ~0, QueryTriggerInteraction.Ignore);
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

        ReleaseToPool();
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
        if (impactVfxPrefab == null && impactSfxClip == null)
            return;

        float releaseDelay = impactSfxClip != null
            ? Mathf.Max(3f, impactSfxClip.length + 0.1f)
            : 3f;

        if (impactVfxPrefab != null)
        {
            GameObject impactVfx = CombatObjectPool.Spawn(impactVfxPrefab, transform.position, Quaternion.identity);
            CombatPoolAutoReturn autoReturn = impactVfx.GetComponent<CombatPoolAutoReturn>();
            if (autoReturn == null)
                autoReturn = impactVfx.AddComponent<CombatPoolAutoReturn>();

            autoReturn.Schedule(releaseDelay);
        }

        if (impactSfxClip != null)
        {
            PooledOneShotAudioEmitter.PlayClipAtPosition(
                transform.position,
                impactSfxClip,
                1f,
                1f,
                ImpactAudioMinDistance,
                ImpactAudioMaxDistance,
                true,
                ImpactAudioObservedVolumeMultiplier,
                ImpactAudioObservedLowPassCutoff);
        }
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

        if (ownerRoot != null)
        {
            Transform ownerHierarchyRoot = ownerRoot.root;
            if (other.transform == ownerHierarchyRoot || other.transform.IsChildOf(ownerHierarchyRoot))
                return true;
        }

        if (other.isTrigger && FindDamageable(other) == null)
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

    void ResetIgnoredOwnerCollisions()
    {
        if (projectileCollider == null || ownerColliders == null)
            return;

        for (int i = 0; i < ownerColliders.Length; i++)
        {
            if (ownerColliders[i] != null)
                Physics.IgnoreCollision(projectileCollider, ownerColliders[i], false);
        }
    }

    void SetupTrail()
    {
        TrailRenderer trail = GetComponent<TrailRenderer>();
        bool createdTrail = false;

        if (trail == null)
        {
            if (!autoCreateTrailIfMissing)
                return;

            trail = gameObject.AddComponent<TrailRenderer>();
            createdTrail = true;
        }

        if (createdTrail)
        {
            trail.time = trailTime;
            trail.startWidth = trailWidth;
            trail.endWidth = 0f;
            trail.numCornerVertices = 2;
            trail.startColor = Color.white;
            trail.endColor = new Color(1f, 1f, 1f, 0f);
        }

        EnsureTrailMaterial(trail);
        trail.Clear();
    }

    void ResetTrailState()
    {
        TrailRenderer trail = GetComponent<TrailRenderer>();
        if (trail != null)
            trail.Clear();
    }

    void ReleaseToPool()
    {
        ResetIgnoredOwnerCollisions();
        CombatObjectPool.Release(gameObject);
    }

    void EnsureImpactAudioPoolPrewarmed()
    {
        if (impactAudioPoolPrewarmed)
            return;

        impactAudioPoolPrewarmed = true;
        PooledOneShotAudioEmitter.Prewarm(ImpactAudioEmitterPrewarmCount);
    }

    void EnsureTrailMaterial(TrailRenderer trail)
    {
        if (trail == null || trail.sharedMaterial != null)
            return;

        if (defaultTrailMaterial != null)
        {
            trail.sharedMaterial = defaultTrailMaterial;
            return;
        }

        Shader trailShader = FindTrailShader();
        if (trailShader == null)
            return;

        runtimeTrailMaterial = new Material(trailShader);
        ConfigureTrailMaterial(runtimeTrailMaterial);
        trail.material = runtimeTrailMaterial;
    }

    Shader FindTrailShader()
    {
        string[] shaderNames =
        {
            "Universal Render Pipeline/Particles/Unlit",
            "Universal Render Pipeline/Unlit",
            "Particles/Standard Unlit",
            "Sprites/Default"
        };

        for (int i = 0; i < shaderNames.Length; i++)
        {
            Shader shader = Shader.Find(shaderNames[i]);
            if (shader != null)
                return shader;
        }

        Debug.LogWarning("No compatible trail shader found for Projectile.", this);
        return null;
    }

    void ConfigureTrailMaterial(Material material)
    {
        if (material == null)
            return;

        if (material.HasProperty("_Surface"))
            material.SetFloat("_Surface", 1f);

        if (material.HasProperty("_Blend"))
            material.SetFloat("_Blend", 2f);

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", trailColor);

        if (material.HasProperty("_Color"))
            material.SetColor("_Color", trailColor);

        if (material.HasProperty("_EmissionColor"))
            material.SetColor("_EmissionColor", trailColor);

        if (material.HasProperty("_SrcBlend"))
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);

        if (material.HasProperty("_DstBlend"))
            material.SetInt("_DstBlend", (int)BlendMode.One);

        if (material.HasProperty("_ZWrite"))
            material.SetInt("_ZWrite", 0);

        material.renderQueue = (int)RenderQueue.Transparent;
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
    }

    private sealed class RaycastHitDistanceComparer : IComparer<RaycastHit>
    {
        public static readonly RaycastHitDistanceComparer Instance = new RaycastHitDistanceComparer();

        public int Compare(RaycastHit x, RaycastHit y)
        {
            return x.distance.CompareTo(y.distance);
        }
    }

    public static void ResetStaticState()
    {
        impactAudioPoolPrewarmed = false;
    }
}
