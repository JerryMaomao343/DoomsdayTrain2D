using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class RamHitbox2D : MonoBehaviour
    {
        [SerializeField] private LayerMask enemyLayerMask = ~0;
        [SerializeField, Min(1)] private int maxHitsPerCheck = 16;
        [SerializeField] private bool drawGizmo = true;
        [SerializeField] private Color gizmoColor = new(1f, 0.15f, 0.05f, 0.35f);

        private Collider2D ramCollider2D;
        private Collider ramCollider3D;
        private Collider2D[] overlapHits;

        public event System.Action<RamHitbox2D> EnemyRamKilled;

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            ResolveReferences();
        }

        private void OnValidate()
        {
            maxHitsPerCheck = Mathf.Max(1, maxHitsPerCheck);
            ResolveReferences();
        }

        private void FixedUpdate()
        {
            ResolveReferences();

            int hitCount = 0;
            if (ramCollider2D != null && ramCollider2D.enabled)
            {
                ContactFilter2D filter = new()
                {
                    useLayerMask = true,
                    layerMask = enemyLayerMask,
                    useTriggers = true
                };
                hitCount = ramCollider2D.OverlapCollider(filter, overlapHits);
            }
            else if (ramCollider3D != null && ramCollider3D.enabled)
            {
                Bounds bounds = ramCollider3D.bounds;
                hitCount = Physics2D.OverlapBoxNonAlloc(bounds.center, bounds.size, 0f, overlapHits, enemyLayerMask);
            }

            for (int i = 0; i < hitCount; i++)
            {
                KillEnemy(overlapHits[i]);
                overlapHits[i] = null;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            KillEnemy(other);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            KillEnemy(collision.collider);
        }

        private void KillEnemy(Collider2D enemyCollider)
        {
            if (enemyCollider == null)
            {
                return;
            }

            EnemyMover2D enemy = enemyCollider.GetComponentInParent<EnemyMover2D>();
            if (enemy == null)
            {
                return;
            }

            EnemyHealth2D health = EnemyRuntimeUtility2D.FindEnemyHealth(enemy);
            if (health != null)
            {
                if (health.IsDead)
                {
                    return;
                }

                health.KillByRam();
                EnemyRamKilled?.Invoke(this);
                return;
            }

            if (!RuntimeObjectPool2D.Release(enemy.gameObject))
            {
                Destroy(enemy.gameObject);
            }

            EnemyRamKilled?.Invoke(this);
        }

        private void ResolveReferences()
        {
            ramCollider2D ??= GetComponent<Collider2D>();
            ramCollider3D ??= GetComponent<Collider>();

            if (overlapHits == null || overlapHits.Length != maxHitsPerCheck)
            {
                overlapHits = new Collider2D[maxHitsPerCheck];
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawGizmo)
            {
                return;
            }

            ResolveReferences();
            Color previousColor = Gizmos.color;
            Gizmos.color = gizmoColor;

            if (ramCollider2D != null)
            {
                Bounds bounds = ramCollider2D.bounds;
                Gizmos.DrawCube(bounds.center, bounds.size);
                Gizmos.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, 1f);
                Gizmos.DrawWireCube(bounds.center, bounds.size);
            }
            else if (ramCollider3D != null)
            {
                Bounds bounds = ramCollider3D.bounds;
                Gizmos.DrawCube(bounds.center, bounds.size);
                Gizmos.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, 1f);
                Gizmos.DrawWireCube(bounds.center, bounds.size);
            }

            Gizmos.color = previousColor;
        }
    }
}
