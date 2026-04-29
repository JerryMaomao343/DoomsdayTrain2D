using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider2D))]
    public sealed class Projectile2D : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float speed = 12f;
        [SerializeField, Min(0.01f)] private float maxLifetime = 4f;
        [SerializeField, Min(0.01f)] private float maxTravelDistance = 32f;
        [Min(1)] public int damage = 34;

        private Vector2 direction = Vector2.right;
        private Vector3 startPosition;
        private float spawnTime;
        private bool initialized;

        public float Speed => speed;
        public Vector2 Direction => direction;
        public int Damage => damage;

        private void Awake()
        {
            if (!initialized)
            {
                Initialize(transform.right);
            }
        }

        private void Update()
        {
            transform.position += (Vector3)(direction * (speed * Time.deltaTime));

            if (Time.time - spawnTime >= maxLifetime
                || Vector3.Distance(startPosition, transform.position) >= maxTravelDistance)
            {
                Destroy(gameObject);
            }
        }

        public void Initialize(Vector2 fireDirection)
        {
            direction = fireDirection.sqrMagnitude < 0.0001f ? Vector2.right : fireDirection.normalized;
            startPosition = transform.position;
            spawnTime = Time.time;
            initialized = true;

            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            EnemyMover2D enemy = other.GetComponentInParent<EnemyMover2D>();
            if (enemy == null)
            {
                return;
            }

            EnemyHealth2D health = enemy.GetComponent<EnemyHealth2D>();
            if (health != null)
            {
                health.TakeDamage(damage);
            }
            else
            {
                Destroy(enemy.gameObject);
            }

            Destroy(gameObject);
        }
    }
}
