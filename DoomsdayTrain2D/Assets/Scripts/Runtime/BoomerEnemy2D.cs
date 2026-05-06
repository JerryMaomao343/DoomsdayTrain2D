using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyMover2D))]
    public sealed class BoomerEnemy2D : MonoBehaviour
    {
        private const string ExplosionResourcePath = "VFX/ExplosionBoomer";

        [SerializeField] private EnemyMover2D enemyMover;
        [SerializeField, Min(0.01f)] private float explosionDistance = 0.8f;
        [SerializeField, Min(0)] private int explosionDamage = 15;
        [SerializeField, Min(0f)] private float explosionRadius = 1.5f;
        [SerializeField] private GameObject explosionPrefab;

        private bool dead;
        private EnemyHealth2D enemyHealth;

        public int ExplosionDamage => explosionDamage;
        public float ExplosionRadius => explosionRadius;
        public event System.Action<BoomerEnemy2D> ExplosionDamageRequested;

        private void Reset()
        {
            enemyMover = GetComponent<EnemyMover2D>();
            enemyHealth = GetComponent<EnemyHealth2D>();
        }

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            dead = false;
            ResolveReferences();
            if (enemyHealth != null)
            {
                enemyHealth.Died -= HandleEnemyDied;
                enemyHealth.Died += HandleEnemyDied;
            }
        }

        private void OnDisable()
        {
            if (enemyHealth != null)
            {
                enemyHealth.Died -= HandleEnemyDied;
            }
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

            dead = true;
            enemyHealth?.MarkDeathHandled();
            SpawnExplosionVfx();
            ApplyExplosionDamage();
            Destroy(gameObject);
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

            if (explosionPrefab == null)
            {
                explosionPrefab = Resources.Load<GameObject>(ExplosionResourcePath);
            }
        }

        private void HandleEnemyDied(EnemyHealth2D _)
        {
            if (enemyHealth != null && enemyHealth.KilledByRam)
            {
                Die(applyDamage: false);
                return;
            }

            Die();
        }

        private void Die(bool applyDamage)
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

            Destroy(gameObject);
        }

        private void SpawnExplosionVfx()
        {
            GameObject prefab = explosionPrefab != null
                ? explosionPrefab
                : Resources.Load<GameObject>(ExplosionResourcePath);

            if (prefab == null)
            {
                return;
            }

            GameObject explosion = Instantiate(prefab, transform.position, Quaternion.identity);
            if (explosion.GetComponent<GroundMotionFollower2D>() == null)
            {
                explosion.AddComponent<GroundMotionFollower2D>();
            }
        }
    }
}
