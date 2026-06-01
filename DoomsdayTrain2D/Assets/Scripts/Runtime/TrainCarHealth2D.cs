using System;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class TrainCarHealth2D : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maxHealth = 100;
        [SerializeField] private Collider2D[] damageColliders = Array.Empty<Collider2D>();

        public event Action<TrainCarHealth2D> HealthChanged;
        public event Action<TrainCarHealth2D, int> Damaged;
        public event Action<TrainCarHealth2D> Depleted;

        // HP is owned by the parent TrainHealth2D pool now. The per-car values
        // reported here mirror the pool so existing listeners keep working —
        // a single car never depletes on its own; only the pool can.
        private TrainHealth2D resolvedPool;

        public int MaxHealth => maxHealth;
        public int CurrentHealth => resolvedPool != null ? resolvedPool.CurrentHealth : maxHealth;
        public float Health01 => resolvedPool != null ? resolvedPool.Health01 : 1f;
        public bool IsDepleted => resolvedPool != null && resolvedPool.IsDepleted;

        private void Reset()
        {
            AutoBindDamageColliders();
        }

        private void Awake()
        {
            ResolvePool();
        }

        private void OnValidate()
        {
            maxHealth = Mathf.Max(1, maxHealth);
            AutoBindDamageColliders();
        }

        public void SetMaxHealth(int value, bool refill = true)
        {
            int next = Mathf.Max(1, value);
            if (maxHealth == next) return;
            maxHealth = next;
            HealthChanged?.Invoke(this);
            // The pool re-totals on RefreshCarriages; if the host pool changes
            // maxHealth at runtime they should call that themselves.
        }

        public void SetHealth(int value)
        {
            // Compatibility shim: clients calling SetHealth pre-refactor used it
            // to fix-up state. Convert to a delta against the pool.
            ResolvePool();
            if (resolvedPool == null) return;
            int target = Mathf.Clamp(value, 0, maxHealth);
            int delta = resolvedPool.CurrentHealth - target;
            if (delta > 0) resolvedPool.ApplyDamage(delta);
            else if (delta < 0) resolvedPool.Heal(-delta);
        }

        public void TakeDamage(int damage)
        {
            if (damage <= 0) return;
            ResolvePool();
            int previousPool = resolvedPool != null ? resolvedPool.CurrentHealth : 0;
            resolvedPool?.ApplyDamage(damage);
            int applied = resolvedPool != null
                ? previousPool - resolvedPool.CurrentHealth
                : damage;
            if (applied <= 0) return;

            HealthChanged?.Invoke(this);
            Damaged?.Invoke(this, applied);
            if (resolvedPool != null && resolvedPool.IsDepleted)
            {
                Depleted?.Invoke(this);
            }
        }

        public bool IsInsideDamageArea(Vector3 worldPosition)
        {
            Vector2 queryPoint = worldPosition;
            if (damageColliders != null)
            {
                for (int i = 0; i < damageColliders.Length; i++)
                {
                    Collider2D damageCollider = damageColliders[i];
                    if (damageCollider == null || !damageCollider.enabled)
                    {
                        continue;
                    }

                    Vector2 closestPoint = damageCollider.ClosestPoint(queryPoint);
                    if ((closestPoint - queryPoint).sqrMagnitude <= 0.0001f)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public bool OverlapsDamageCircle(Vector3 center, float radius)
        {
            if (radius < 0f || damageColliders == null)
            {
                return false;
            }

            Vector2 queryPoint = center;
            float radiusSqr = radius * radius;
            for (int i = 0; i < damageColliders.Length; i++)
            {
                Collider2D damageCollider = damageColliders[i];
                if (damageCollider == null || !damageCollider.enabled)
                {
                    continue;
                }

                Vector2 closestPoint = damageCollider.ClosestPoint(queryPoint);
                if ((closestPoint - queryPoint).sqrMagnitude <= radiusSqr)
                {
                    return true;
                }
            }

            return false;
        }

        public bool TryGetClosestDamagePoint(Vector3 worldPosition, out Vector3 closestPoint)
        {
            closestPoint = transform.position;
            if (damageColliders == null)
            {
                return false;
            }

            Vector2 queryPoint = worldPosition;
            float closestSqrDistance = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < damageColliders.Length; i++)
            {
                Collider2D damageCollider = damageColliders[i];
                if (damageCollider == null || !damageCollider.enabled)
                {
                    continue;
                }

                Vector2 candidate = damageCollider.ClosestPoint(queryPoint);
                float sqrDistance = (candidate - queryPoint).sqrMagnitude;
                if (sqrDistance < closestSqrDistance)
                {
                    closestSqrDistance = sqrDistance;
                    closestPoint = candidate;
                    found = true;
                }
            }

            return found;
        }

        public void Heal(int amount)
        {
            if (amount <= 0) return;
            ResolvePool();
            resolvedPool?.Heal(amount);
        }

        public void Refill()
        {
            ResolvePool();
            resolvedPool?.Refill();
        }

        private void ResolvePool()
        {
            if (resolvedPool != null) return;
            resolvedPool = GetComponentInParent<TrainHealth2D>();
        }

        private void AutoBindDamageColliders()
        {
            if (damageColliders != null && damageColliders.Length > 0)
            {
                return;
            }

            damageColliders = GetComponentsInChildren<Collider2D>(true);
        }
    }
}
