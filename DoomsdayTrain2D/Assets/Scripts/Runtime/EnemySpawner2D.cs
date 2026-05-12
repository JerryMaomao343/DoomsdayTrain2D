using System;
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
            ResolveReferences();
            SpawnInitialEnemies();
        }

        private void OnValidate()
        {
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
            if (!HasWeightedEnemyPrefab())
            {
                return;
            }

            for (int i = 0; i < initialCount; i++)
            {
                EnemyMover2D prefab = GetRandomWeightedEnemyPrefab();
                if (prefab == null)
                {
                    continue;
                }

                Vector3 spawnPosition = GetRandomPointInArea();
                EnemyMover2D enemy = RuntimeObjectPool2D.Get(prefab, spawnPosition, Quaternion.identity, transform);
                if (enemy == null)
                {
                    continue;
                }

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

        private void ResolveReferences()
        {
            RuntimeSceneRefs2D sceneRefs = RuntimeSceneRefs2D.Existing;
            if (autoResolveTrain && trainTarget == null)
            {
                TrainRuntimeController2D train = sceneRefs != null && sceneRefs.TrainController != null
                    ? sceneRefs.TrainController
                    : null;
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
                groundScroller = sceneRefs != null && sceneRefs.GroundScroller != null
                    ? sceneRefs.GroundScroller
                    : null;
            }
        }
    }
}
