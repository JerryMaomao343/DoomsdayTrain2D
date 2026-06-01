using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class TrainHealth2D : MonoBehaviour
    {
        [SerializeField] private bool autoCollectCarriages = true;
        [SerializeField, Min(1)] private int defaultCarHealth = 100;
        [SerializeField] private TrainCarHealth2D[] carHealthItems = Array.Empty<TrainCarHealth2D>();

        private readonly List<TrainCarHealth2D> runtimeCars = new();
        private int currentHealth;
        private int maxHealth;

        public event Action<IReadOnlyList<TrainCarHealth2D>> CarriageListChanged;
        public event Action<TrainCarHealth2D> CarriageHealthChanged;
        public event Action<TrainCarHealth2D, int> CarriageDamaged;

        // Train-wide pool. All damage flows here; per-car events still fire for
        // local listeners (flash, sfx) but no longer represent independent HP.
        public event Action<TrainHealth2D> HealthChanged;
        public event Action<TrainHealth2D, int> Damaged;
        public event Action<TrainHealth2D> Depleted;

        public IReadOnlyList<TrainCarHealth2D> CarHealthItems => runtimeCars;
        public int CurrentHealth => currentHealth;
        public int MaxHealth => maxHealth;
        public float Health01 => maxHealth > 0 ? Mathf.Clamp01((float)currentHealth / maxHealth) : 0f;
        public bool IsDepleted => maxHealth > 0 && currentHealth <= 0;

        private void Reset()
        {
            RefreshCarriages();
        }

        private void Awake()
        {
            RuntimeSceneRefs2D.Register(this);
            RefreshCarriages();
        }

        private void OnEnable()
        {
            RefreshCarriages();
        }

        private void OnTransformChildrenChanged()
        {
            if (autoCollectCarriages)
            {
                RefreshCarriages();
            }
        }

        private void OnValidate()
        {
            defaultCarHealth = Mathf.Max(1, defaultCarHealth);
            if (!Application.isPlaying)
            {
                CollectConfiguredCarriages(createMissingHealth: false);
            }
        }

        public void RefreshCarriages()
        {
            TrainCarHealth2D[] previousItems = runtimeCars.ToArray();
            for (int i = 0; i < previousItems.Length; i++)
            {
                Unsubscribe(previousItems[i]);
            }

            runtimeCars.Clear();
            if (autoCollectCarriages)
            {
                CollectConfiguredCarriages(createMissingHealth: true);
            }

            for (int i = 0; i < carHealthItems.Length; i++)
            {
                TrainCarHealth2D carHealth = carHealthItems[i];
                if (carHealth == null || runtimeCars.Contains(carHealth))
                {
                    continue;
                }

                runtimeCars.Add(carHealth);
                Subscribe(carHealth);
                SceneYSortBootstrap2D.ConfigureTrainCar(carHealth);
            }

            CarriageListChanged?.Invoke(runtimeCars);
            RecomputePool();
        }

        public TrainCarHealth2D GetClosestCarriage(Vector3 worldPosition)
        {
            RefreshIfNeeded();
            TrainCarHealth2D closest = null;
            float closestSqrDistance = float.PositiveInfinity;
            for (int i = 0; i < runtimeCars.Count; i++)
            {
                TrainCarHealth2D carHealth = runtimeCars[i];
                if (carHealth == null)
                {
                    continue;
                }

                float sqrDistance = (carHealth.transform.position - worldPosition).sqrMagnitude;
                if (sqrDistance < closestSqrDistance)
                {
                    closestSqrDistance = sqrDistance;
                    closest = carHealth;
                }
            }

            return closest;
        }

        public void DamageClosestCarriage(Vector3 worldPosition, int damage)
        {
            // Closest car is still used so visual flash + audio originates from the
            // hit location; HP itself goes through the pool via TrainCarHealth2D.TakeDamage.
            GetClosestCarriage(worldPosition)?.TakeDamage(damage);
        }

        public int DamageCarriagesInCircle(Vector3 center, float radius, int damage)
        {
            if (damage <= 0)
            {
                return 0;
            }

            RefreshIfNeeded();
            int hitCount = 0;
            for (int i = 0; i < runtimeCars.Count; i++)
            {
                TrainCarHealth2D carHealth = runtimeCars[i];
                if (carHealth == null || !carHealth.OverlapsDamageCircle(center, radius))
                {
                    continue;
                }

                carHealth.TakeDamage(damage);
                hitCount++;
            }

            return hitCount;
        }

        public void ApplyDamage(int damage)
        {
            if (damage <= 0 || IsDepleted)
            {
                return;
            }

            int previous = currentHealth;
            currentHealth = Mathf.Max(0, currentHealth - damage);
            int applied = previous - currentHealth;
            if (applied <= 0)
            {
                return;
            }

            HealthChanged?.Invoke(this);
            Damaged?.Invoke(this, applied);
            if (currentHealth == 0 && previous > 0)
            {
                Depleted?.Invoke(this);
            }
        }

        public void Heal(int amount)
        {
            if (amount <= 0 || currentHealth >= maxHealth)
            {
                return;
            }

            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
            HealthChanged?.Invoke(this);
        }

        public void Refill()
        {
            if (currentHealth == maxHealth)
            {
                return;
            }

            currentHealth = maxHealth;
            HealthChanged?.Invoke(this);
        }

        private void RecomputePool()
        {
            int total = 0;
            for (int i = 0; i < runtimeCars.Count; i++)
            {
                if (runtimeCars[i] != null)
                {
                    total += runtimeCars[i].MaxHealth;
                }
            }

            int previousMax = maxHealth;
            maxHealth = Mathf.Max(0, total);
            // First-time init or roster change: refill to new max so the bar starts full.
            currentHealth = previousMax == 0 ? maxHealth : Mathf.Clamp(currentHealth, 0, maxHealth);
            HealthChanged?.Invoke(this);
        }

        private void RefreshIfNeeded()
        {
            if (!autoCollectCarriages)
            {
                return;
            }

            for (int i = 0; i < runtimeCars.Count; i++)
            {
                if (runtimeCars[i] == null)
                {
                    RefreshCarriages();
                    return;
                }
            }

            if (runtimeCars.Count == 0)
            {
                RefreshCarriages();
            }
        }

        private void CollectConfiguredCarriages(bool createMissingHealth)
        {
            List<TrainCarHealth2D> collected = new();

            TrainCarShakeController2D shakeController = GetComponent<TrainCarShakeController2D>();
            if (shakeController != null)
            {
                IReadOnlyList<Transform> carriageRoots = shakeController.CarriageRoots;
                for (int i = 0; i < carriageRoots.Count; i++)
                {
                    AddCarriageHealth(carriageRoots[i], collected, createMissingHealth);
                }
            }

            CollectCarriagesRecursive(transform, collected, createMissingHealth);
            carHealthItems = collected.ToArray();
        }

        private void CollectCarriagesRecursive(Transform root, List<TrainCarHealth2D> results, bool createMissingHealth)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child == null)
                {
                    continue;
                }

                if (IsCarriageRoot(child))
                {
                    AddCarriageHealth(child, results, createMissingHealth);
                    continue;
                }

                CollectCarriagesRecursive(child, results, createMissingHealth);
            }
        }

        private void AddCarriageHealth(Transform carriageRoot, List<TrainCarHealth2D> results, bool createMissingHealth)
        {
            if (carriageRoot == null || !IsCarriageRoot(carriageRoot))
            {
                return;
            }

            TrainCarHealth2D carHealth = carriageRoot.GetComponent<TrainCarHealth2D>();
            if (carHealth == null && createMissingHealth)
            {
                carHealth = carriageRoot.gameObject.AddComponent<TrainCarHealth2D>();
                carHealth.SetMaxHealth(defaultCarHealth);
            }

            if (carHealth == null)
            {
                return;
            }

            if (!results.Contains(carHealth))
            {
                results.Add(carHealth);
            }
        }

        private static bool IsCarriageRoot(Transform candidate)
        {
            if (candidate == null
                || candidate.GetComponentInChildren<Renderer>(true) == null
                || candidate.GetComponentInParent<GroundChunkScroller2D>() != null)
            {
                return false;
            }

            string objectName = candidate.name;
            return objectName.IndexOf("TrainHead", StringComparison.OrdinalIgnoreCase) >= 0
                || objectName.IndexOf("TrainCarriage", StringComparison.OrdinalIgnoreCase) >= 0
                || objectName.IndexOf("Carriage", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void Subscribe(TrainCarHealth2D carHealth)
        {
            if (carHealth == null)
            {
                return;
            }

            carHealth.HealthChanged -= HandleCarriageHealthChanged;
            carHealth.HealthChanged += HandleCarriageHealthChanged;
            carHealth.Damaged -= HandleCarriageDamaged;
            carHealth.Damaged += HandleCarriageDamaged;
        }

        private void Unsubscribe(TrainCarHealth2D carHealth)
        {
            if (carHealth != null)
            {
                carHealth.HealthChanged -= HandleCarriageHealthChanged;
                carHealth.Damaged -= HandleCarriageDamaged;
            }
        }

        private void HandleCarriageHealthChanged(TrainCarHealth2D carHealth)
        {
            CarriageHealthChanged?.Invoke(carHealth);
        }

        private void HandleCarriageDamaged(TrainCarHealth2D carHealth, int damage)
        {
            // Per-car TakeDamage already applied to the pool; just re-broadcast
            // so listeners (flash, sfx) keyed on the carriage still fire.
            CarriageDamaged?.Invoke(carHealth, damage);
        }
    }
}
