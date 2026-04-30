using System;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class TrainCarHealth2D : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maxHealth = 100;
        [SerializeField, Min(0)] private int currentHealth = 100;
        [SerializeField] private Collider2D[] damageColliders = Array.Empty<Collider2D>();

        public event Action<TrainCarHealth2D> HealthChanged;
        public event Action<TrainCarHealth2D, int> Damaged;
        public event Action<TrainCarHealth2D> Depleted;

        public int MaxHealth => maxHealth;
        public int CurrentHealth => currentHealth;
        public float Health01 => maxHealth > 0 ? Mathf.Clamp01((float)currentHealth / maxHealth) : 0f;
        public bool IsDepleted => currentHealth <= 0;

        private void Reset()
        {
            currentHealth = maxHealth;
            AutoBindDamageColliders();
        }

        private void Awake()
        {
            currentHealth = Mathf.Clamp(currentHealth <= 0 ? maxHealth : currentHealth, 0, maxHealth);
        }

        private void OnValidate()
        {
            maxHealth = Mathf.Max(1, maxHealth);
            currentHealth = Mathf.Clamp(currentHealth <= 0 ? maxHealth : currentHealth, 0, maxHealth);
            AutoBindDamageColliders();
        }

        public void SetMaxHealth(int value, bool refill = true)
        {
            int nextMaxHealth = Mathf.Max(1, value);
            if (maxHealth == nextMaxHealth && (!refill || currentHealth == nextMaxHealth))
            {
                return;
            }

            maxHealth = nextMaxHealth;
            currentHealth = refill ? maxHealth : Mathf.Clamp(currentHealth, 0, maxHealth);
            HealthChanged?.Invoke(this);
        }

        public void SetHealth(int value)
        {
            int previousHealth = currentHealth;
            currentHealth = Mathf.Clamp(value, 0, maxHealth);
            if (previousHealth == currentHealth)
            {
                return;
            }

            HealthChanged?.Invoke(this);
            if (currentHealth == 0 && previousHealth > 0)
            {
                Depleted?.Invoke(this);
            }
        }

        public void TakeDamage(int damage)
        {
            if (damage <= 0 || IsDepleted)
            {
                return;
            }

            int previousHealth = currentHealth;
            SetHealth(currentHealth - damage);
            int appliedDamage = previousHealth - currentHealth;
            if (appliedDamage > 0)
            {
                Damaged?.Invoke(this, appliedDamage);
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
            if (amount <= 0 || currentHealth >= maxHealth)
            {
                return;
            }

            SetHealth(currentHealth + amount);
        }

        public void Refill()
        {
            SetHealth(maxHealth);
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
