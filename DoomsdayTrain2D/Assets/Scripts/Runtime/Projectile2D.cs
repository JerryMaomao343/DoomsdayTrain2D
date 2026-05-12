using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider2D))]
    public sealed class Projectile2D : MonoBehaviour, IPooledRuntimeObject2D
    {
        [SerializeField, Min(0.01f)] private float speed = 12f;
        [SerializeField, Min(0.01f)] private float maxLifetime = 4f;
        [SerializeField, Min(0.01f)] private float maxTravelDistance = 32f;
        [Header("Rendering")]
        [SerializeField] private string sortingLayerName = "TrainExterior";
        [SerializeField] private int sortingOrder = 30000;
        [Header("Hit Scan")]
        [SerializeField] private LayerMask hitLayerMask = ~0;
        [SerializeField, Min(0.01f)] private float sweepRadius = 0.18f;
        [Min(1)] public int damage = 34;

        private Vector2 direction = Vector2.right;
        private Vector3 startPosition;
        private float spawnTime;
        private bool initialized;
        private bool hasHit;
        private Collider2D ownCollider;
        private RaycastHit2D[] sweepHits;
        private TrailRenderer[] trailRenderers;
        private ParticleSystem[] particleSystems;

        public float Speed => speed;
        public Vector2 Direction => direction;
        public int Damage => damage;

        private void Awake()
        {
            ResolveReferences();
            ApplyRenderSorting();
            if (!initialized)
            {
                Initialize(transform.right);
            }
        }

        private void OnEnable()
        {
            ApplyRenderSorting();
            ClearTrailsAndParticles();
        }

        private void OnValidate()
        {
            ResolveReferences();
            ApplyRenderSorting();
        }

        private void Update()
        {
            if (hasHit)
            {
                return;
            }

            Vector2 previousPosition = transform.position;
            Vector2 nextPosition = previousPosition + direction * (speed * Time.deltaTime);
            if (TryHitEnemy(previousPosition, nextPosition))
            {
                Release();
                return;
            }

            transform.position = nextPosition;

            if (Time.time - spawnTime >= maxLifetime
                || Vector3.Distance(startPosition, transform.position) >= maxTravelDistance)
            {
                Release();
            }
        }

        public void Initialize(Vector2 fireDirection)
        {
            direction = fireDirection.sqrMagnitude < 0.0001f ? Vector2.right : fireDirection.normalized;
            startPosition = transform.position;
            spawnTime = Time.time;
            initialized = true;
            hasHit = false;

            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);

            if (ownCollider is CircleCollider2D circleCollider)
            {
                sweepRadius = Mathf.Max(0.01f, circleCollider.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.y));
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (hasHit)
            {
                return;
            }

            EnemyMover2D enemy = other.GetComponentInParent<EnemyMover2D>();
            if (enemy == null)
            {
                return;
            }

            DamageEnemy(enemy);
            Release();
        }

        private bool TryHitEnemy(Vector2 previousPosition, Vector2 nextPosition)
        {
            ResolveReferences();
            Vector2 delta = nextPosition - previousPosition;
            float distance = delta.magnitude;
            int hitCount;

            if (distance <= 0.0001f)
            {
                hitCount = Physics2D.CircleCastNonAlloc(previousPosition, sweepRadius, direction, sweepHits, 0f, GetEffectiveHitLayerMask());
            }
            else
            {
                hitCount = Physics2D.CircleCastNonAlloc(previousPosition, sweepRadius, delta / distance, sweepHits, distance, GetEffectiveHitLayerMask());
            }

            RaycastHit2D bestHit = default;
            EnemyMover2D bestEnemy = null;
            float bestFraction = float.PositiveInfinity;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit2D hit = sweepHits[i];
                if (hit.collider == null || hit.collider == ownCollider)
                {
                    continue;
                }

                EnemyMover2D enemy = hit.collider.GetComponentInParent<EnemyMover2D>();
                if (enemy == null)
                {
                    continue;
                }

                float fraction = hit.fraction;
                if (fraction < bestFraction)
                {
                    bestFraction = fraction;
                    bestHit = hit;
                    bestEnemy = enemy;
                }
            }

            if (bestEnemy == null)
            {
                return false;
            }

            hasHit = true;
            transform.position = bestHit.point;
            DamageEnemy(bestEnemy);
            return true;
        }

        private void DamageEnemy(EnemyMover2D enemy)
        {
            if (enemy == null)
            {
                return;
            }

            hasHit = true;
            EnemyHealth2D health = EnemyRuntimeUtility2D.FindEnemyHealth(enemy);
            if (health != null)
            {
                health.TakeDamage(damage, EnemyDamageSource2D.Projectile);
            }
            else
            {
                if (!RuntimeObjectPool2D.Release(enemy.gameObject))
                {
                    Destroy(enemy.gameObject);
                }
            }
        }

        public void OnBeforeReturnToPool()
        {
            hasHit = true;
            ClearTrailsAndParticles();
        }

        public void OnAfterTakeFromPool()
        {
            ResolveReferences();
            initialized = false;
            hasHit = false;
            startPosition = transform.position;
            spawnTime = Time.time;
            ClearTrailsAndParticles();
        }

        private void Release()
        {
            if (!RuntimeObjectPool2D.Release(this))
            {
                Destroy(gameObject);
            }
        }

        private void ApplyRenderSorting()
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(sortingLayerName))
                {
                    renderer.sortingLayerName = sortingLayerName;
                }

                renderer.sortingOrder = sortingOrder;
            }
        }

        private void ResolveReferences()
        {
            if (ownCollider == null)
            {
                ownCollider = GetComponent<Collider2D>();
            }

            if (sweepHits == null || sweepHits.Length != 8)
            {
                sweepHits = new RaycastHit2D[8];
            }

            if (trailRenderers == null)
            {
                trailRenderers = GetComponentsInChildren<TrailRenderer>(true);
            }

            if (particleSystems == null)
            {
                particleSystems = GetComponentsInChildren<ParticleSystem>(true);
            }
        }

        private int GetEffectiveHitLayerMask()
        {
            return hitLayerMask.value != 0 ? hitLayerMask.value : Physics2D.AllLayers;
        }

        private void ClearTrailsAndParticles()
        {
            ResolveReferences();
            if (trailRenderers != null)
            {
                for (int i = 0; i < trailRenderers.Length; i++)
                {
                    TrailRenderer trail = trailRenderers[i];
                    if (trail == null)
                    {
                        continue;
                    }

                    trail.Clear();
                }
            }

            if (particleSystems != null)
            {
                for (int i = 0; i < particleSystems.Length; i++)
                {
                    ParticleSystem particleSystem = particleSystems[i];
                    if (particleSystem == null)
                    {
                        continue;
                    }

                    particleSystem.Clear(withChildren: true);
                    particleSystem.Play(withChildren: true);
                }
            }
        }
    }
}
