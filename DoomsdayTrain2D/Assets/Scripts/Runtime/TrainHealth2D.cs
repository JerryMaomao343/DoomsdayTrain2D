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

        public event Action<IReadOnlyList<TrainCarHealth2D>> CarriageListChanged;
        public event Action<TrainCarHealth2D> CarriageHealthChanged;
        public event Action<TrainCarHealth2D, int> CarriageDamaged;

        public IReadOnlyList<TrainCarHealth2D> CarHealthItems => runtimeCars;

        private void Reset()
        {
            RefreshCarriages();
        }

        private void Awake()
        {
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
            }

            CarriageListChanged?.Invoke(runtimeCars);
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
            CarriageDamaged?.Invoke(carHealth, damage);

            UIHealthBar2D healthBar = FindObjectOfType<UIHealthBar2D>(true);
            healthBar?.RevealTemporarily();
        }
    }
}
