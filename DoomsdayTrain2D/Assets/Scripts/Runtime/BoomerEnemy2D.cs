using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyMover2D))]
    public sealed class BoomerEnemy2D : MonoBehaviour
    {
        private const string ExplosionResourcePath = "VFX/ExplosionBoomer";
        private static GameObject cachedExplosionPrefab;

        [SerializeField] private EnemyMover2D enemyMover;
        [SerializeField, Min(0.01f)] private float explosionDistance = 0.8f;
        [SerializeField, Min(0)] private int explosionDamage = 15;
        [SerializeField, Min(0f)] private float explosionRadius = 1.5f;
        [SerializeField] private GameObject explosionPrefab;

        private bool dead;
        private EnemyHealth2D enemyHealth;
        private EnemyRuntimeState2D runtimeState;

        public int ExplosionDamage => explosionDamage;
        public float ExplosionRadius => explosionRadius;
        public event System.Action<BoomerEnemy2D> ExplosionDamageRequested;

        private void Reset()
        {
            enemyMover = GetComponent<EnemyMover2D>();
            enemyHealth = GetComponent<EnemyHealth2D>();
            runtimeState = GetComponent<EnemyRuntimeState2D>();
        }

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            dead = false;
            ResolveReferences();
        }

        private void OnDisable()
        {
        }

        private void LateUpdate()
        {
            if (dead || enemyMover == null || enemyMover.TargetTrain == null)
            {
                return;
            }

            if (enemyMover.HasReachedTarget || enemyMover.CurrentTargetDistance <= explosionDistance)
            {
                Die();
            }
        }

        public void Explode()
        {
            Die();
        }

        public void Die()
        {
            if (dead)
            {
                return;
            }

            if (enemyHealth != null)
            {
                enemyHealth.Kill(EnemyDamageSource2D.Explosion);
            }
            else
            {
                runtimeState?.SetDying(EnemyDamageSource2D.Explosion);
                ResolveDeathFromCoordinator(EnemyDamageSource2D.Explosion);
            }
        }

        public void ResolveDeathFromCoordinator(EnemyDamageSource2D source)
        {
            bool applyDamage = source != EnemyDamageSource2D.Ram
                && !(enemyHealth != null && enemyHealth.KilledByRam);
            ExecuteDeath(applyDamage);
        }

        public void ApplyExplosionDamage()
        {
            if (explosionDamage > 0 && enemyMover != null && enemyMover.TargetTrain != null)
            {
                TrainHealth2D trainHealth = enemyMover.TargetTrain.GetComponentInParent<TrainHealth2D>();
                trainHealth ??= enemyMover.TargetTrain.GetComponentInChildren<TrainHealth2D>(true);
                trainHealth?.DamageCarriagesInCircle(transform.position, explosionRadius, explosionDamage);
            }

            ExplosionDamageRequested?.Invoke(this);
        }

        private void ResolveReferences()
        {
            if (enemyMover == null)
            {
                enemyMover = GetComponent<EnemyMover2D>();
            }

            if (enemyHealth == null)
            {
                enemyHealth = GetComponent<EnemyHealth2D>();
            }

            if (runtimeState == null)
            {
                runtimeState = GetComponent<EnemyRuntimeState2D>();
            }

            if (explosionPrefab == null)
            {
                cachedExplosionPrefab ??= Resources.Load<GameObject>(ExplosionResourcePath);
                explosionPrefab = cachedExplosionPrefab;
            }
        }

        private void ExecuteDeath(bool applyDamage)
        {
            if (dead)
            {
                return;
            }

            dead = true;
            enemyHealth?.MarkDeathHandled();
            SpawnExplosionVfx();
            if (applyDamage)
            {
                ApplyExplosionDamage();
            }

            Release();
        }

        private void SpawnExplosionVfx()
        {
            if (explosionPrefab == null)
            {
                return;
            }

            GameObject explosion = RuntimeObjectPool2D.Get(explosionPrefab, transform.position, Quaternion.identity);
            if (explosion.GetComponent<GroundMotionFollower2D>() == null)
            {
                explosion.AddComponent<GroundMotionFollower2D>();
            }

            TimedPoolRelease2D.ReleaseAfter(explosion, 2f);
        }

        private void Release()
        {
            if (!RuntimeObjectPool2D.Release(gameObject))
            {
                Destroy(gameObject);
            }
        }
    }
}
