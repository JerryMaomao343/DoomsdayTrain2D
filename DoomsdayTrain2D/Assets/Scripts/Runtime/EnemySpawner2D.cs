using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class EnemySpawner2D : MonoBehaviour
    {
        private static readonly Vector3 DefaultIsoAxisA = new(2f, 1f, 0f);
        private static readonly Vector3 DefaultIsoAxisB = new(-2f, 1f, 0f);

        [Serializable]
        private sealed class EnemySpawnOption
        {
            public EnemyMover2D prefab;
            [Min(0f)] public float ratio = 1f;
        }

        [SerializeField] private EnemySpawnOption[] enemyTypes = Array.Empty<EnemySpawnOption>();
        [HideInInspector, SerializeField] private EnemyMover2D enemyPrefab;
        [HideInInspector, SerializeField] private EnemyMover2D[] enemyPrefabs = Array.Empty<EnemyMover2D>();
        [FormerlySerializedAs("maxAlive")]
        [SerializeField, Min(0)] private int initialCount = 12;
        [FormerlySerializedAs("lineLength")]
        [SerializeField, Min(0.01f)] private float length = 24f;
        [FormerlySerializedAs("sideOffset")]
        [SerializeField, Min(0.01f)] private float width = 12f;
        [SerializeField] private Vector3 isoAxisA = new(2f, 1f, 0f);
        [SerializeField] private Vector3 isoAxisB = new(-2f, 1f, 0f);
        [Header("Runtime Auto Resolve")]
        [SerializeField] private bool autoResolveTrain = true;
        [SerializeField] private bool autoResolveGroundScroller = true;
        [SerializeField] private Transform trainTarget;
        [SerializeField] private GroundChunkScroller2D groundScroller;
        [SerializeField] private bool useParentGroundMotion = true;
        [SerializeField, Min(0.01f)] private float destroyDistance = 36f;

        private void Start()
        {
            MigrateLegacyEnemyPrefabs();
            ResolveReferences();
            SpawnInitialEnemies();
        }

        private void OnValidate()
        {
            MigrateLegacyEnemyPrefabs();
            initialCount = Mathf.Max(0, initialCount);
            length = Mathf.Max(0.01f, length);
            width = Mathf.Max(0.01f, width);
            destroyDistance = Mathf.Max(0.01f, destroyDistance);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.blue;
            GetCorners(out Vector3 a, out Vector3 b, out Vector3 c, out Vector3 d);
            Gizmos.DrawLine(a, b);
            Gizmos.DrawLine(b, c);
            Gizmos.DrawLine(c, d);
            Gizmos.DrawLine(d, a);
        }

        private void SpawnInitialEnemies()
        {
            ResolveReferences();
            if (!HasEnemyPrefab())
            {
                return;
            }

            for (int i = 0; i < initialCount; i++)
            {
                EnemyMover2D prefab = GetRandomEnemyPrefab();
                if (prefab == null)
                {
                    continue;
                }

                EnemyMover2D enemy = Instantiate(prefab, transform);
                enemy.transform.position = GetRandomPointInArea();
                enemy.SetTrainRoot(trainTarget);
                enemy.SetGroundScroller(groundScroller);
                enemy.SetUseParentGroundMotion(useParentGroundMotion);
                enemy.SetDestroyDistance(destroyDistance);
                enemy.ClearTarget();
            }
        }

        private Vector3 GetRandomPointInArea()
        {
            Vector3 axisA = GetAxisA();
            Vector3 axisB = GetAxisB();
            Vector3 position = transform.position
                + axisA * UnityEngine.Random.Range(-length * 0.5f, length * 0.5f)
                + axisB * UnityEngine.Random.Range(-width * 0.5f, width * 0.5f);
            position.z = transform.position.z;
            return position;
        }

        private void GetCorners(out Vector3 a, out Vector3 b, out Vector3 c, out Vector3 d)
        {
            Vector3 halfA = GetAxisA() * (length * 0.5f);
            Vector3 halfB = GetAxisB() * (width * 0.5f);
            Vector3 center = transform.position;
            a = center - halfA - halfB;
            b = center + halfA - halfB;
            c = center + halfA + halfB;
            d = center - halfA + halfB;
        }

        private Vector3 GetAxisA()
        {
            return isoAxisA.sqrMagnitude < 0.0001f ? DefaultIsoAxisA.normalized : isoAxisA.normalized;
        }

        private Vector3 GetAxisB()
        {
            return isoAxisB.sqrMagnitude < 0.0001f ? DefaultIsoAxisB.normalized : isoAxisB.normalized;
        }

        private bool HasEnemyPrefab()
        {
            return HasWeightedEnemyPrefab();
        }

        private EnemyMover2D GetRandomEnemyPrefab()
        {
            return GetRandomWeightedEnemyPrefab();
        }

        private bool HasWeightedEnemyPrefab()
        {
            if (enemyTypes == null)
            {
                return false;
            }

            for (int i = 0; i < enemyTypes.Length; i++)
            {
                EnemySpawnOption option = enemyTypes[i];
                if (option != null && option.prefab != null && option.ratio > 0f)
                {
                    return true;
                }
            }

            return false;
        }

        private EnemyMover2D GetRandomWeightedEnemyPrefab()
        {
            if (enemyTypes == null || enemyTypes.Length == 0)
            {
                return null;
            }

            float totalRatio = 0f;
            for (int i = 0; i < enemyTypes.Length; i++)
            {
                EnemySpawnOption option = enemyTypes[i];
                if (option != null && option.prefab != null && option.ratio > 0f)
                {
                    totalRatio += option.ratio;
                }
            }

            if (totalRatio <= 0f)
            {
                return null;
            }

            float pick = UnityEngine.Random.Range(0f, totalRatio);
            for (int i = 0; i < enemyTypes.Length; i++)
            {
                EnemySpawnOption option = enemyTypes[i];
                if (option == null || option.prefab == null || option.ratio <= 0f)
                {
                    continue;
                }

                if (pick <= option.ratio)
                {
                    return option.prefab;
                }

                pick -= option.ratio;
            }

            return null;
        }

        private void MigrateLegacyEnemyPrefabs()
        {
            if (HasWeightedEnemyPrefab())
            {
                return;
            }

            List<EnemySpawnOption> migratedOptions = new();
            if (enemyPrefab != null)
            {
                migratedOptions.Add(new EnemySpawnOption
                {
                    prefab = enemyPrefab,
                    ratio = 1f
                });
            }

            if (enemyPrefabs != null)
            {
                for (int i = 0; i < enemyPrefabs.Length; i++)
                {
                    EnemyMover2D prefab = enemyPrefabs[i];
                    if (prefab == null || ContainsPrefab(migratedOptions, prefab))
                    {
                        continue;
                    }

                    migratedOptions.Add(new EnemySpawnOption
                    {
                        prefab = prefab,
                        ratio = 1f
                    });
                }
            }

            if (migratedOptions.Count > 0)
            {
                enemyTypes = migratedOptions.ToArray();
            }
        }

        private static bool ContainsPrefab(List<EnemySpawnOption> options, EnemyMover2D prefab)
        {
            for (int i = 0; i < options.Count; i++)
            {
                if (options[i] != null && options[i].prefab == prefab)
                {
                    return true;
                }
            }

            return false;
        }

        private void ResolveReferences()
        {
            if (autoResolveTrain && trainTarget == null)
            {
                TrainRuntimeController2D train = FindObjectOfType<TrainRuntimeController2D>(true);
                if (train != null)
                {
                    trainTarget = train.transform;
                }
            }

            if (autoResolveGroundScroller && groundScroller == null)
            {
                groundScroller = GetComponentInParent<GroundChunkScroller2D>();
            }

            if (autoResolveGroundScroller && groundScroller == null)
            {
                groundScroller = FindObjectOfType<GroundChunkScroller2D>(true);
            }
        }
    }
}
