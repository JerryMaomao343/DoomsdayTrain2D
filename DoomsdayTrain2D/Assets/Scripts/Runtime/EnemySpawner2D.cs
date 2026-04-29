using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class EnemySpawner2D : MonoBehaviour
    {
        // 2:1 isometric grid axis. This is intentionally independent from train or track rotation.
        private static readonly Vector3 DefaultSpawnLineAxis = new(2f, 1f, 0f);

        [SerializeField] private EnemyMover2D enemyPrefab;
        [SerializeField] private Transform trainTarget;
        [SerializeField] private GroundChunkScroller2D groundScroller;
        [SerializeField, Min(0.01f)] private float spawnInterval = 2f;
        [SerializeField, Min(1)] private int maxAlive = 20;
        [SerializeField, Min(0.01f)] private float sideOffset = 8f;
        [SerializeField, Min(0.01f)] private float lineLength = 24f;
        [SerializeField] private float lineForwardOffset;
        [SerializeField] private float positiveSideLineForwardOffset;
        [SerializeField] private float negativeSideLineForwardOffset;
        [SerializeField, Min(0.01f)] private float destroyDistance = 24f;
        [FormerlySerializedAs("trackAxis")]
        [FormerlySerializedAs("groundLineAxis")]
        [SerializeField] private Vector3 spawnLineAxis = new(2f, 1f, 0f);

        private readonly List<EnemyMover2D> aliveEnemies = new();
        private float nextSpawnTime;

        private void Awake()
        {
            ResolveTrainTargetIfNeeded();
        }

        private void OnEnable()
        {
            ResolveTrainTargetIfNeeded();
        }

        private void Update()
        {
            CleanupDeadEnemies();

            if (!CanSpawn())
            {
                return;
            }

            SpawnEnemy();
            nextSpawnTime = Time.time + spawnInterval;
        }

        private bool CanSpawn()
        {
            return enemyPrefab != null
                && trainTarget != null
                && aliveEnemies.Count < maxAlive
                && Time.time >= nextSpawnTime;
        }

        private void SpawnEnemy()
        {
            Vector3 position = GetRandomSpawnPosition();
            EnemyMover2D enemy = Instantiate(enemyPrefab, position, Quaternion.identity, transform);
            enemy.SetTarget(GetRandomCarriageTarget());
            enemy.SetGroundScroller(groundScroller);
            enemy.SetDestroyDistance(destroyDistance);
            aliveEnemies.Add(enemy);
        }

        private Vector3 GetRandomSpawnPosition()
        {
            GetSpawnLine(Random.value < 0.5f ? -1f : 1f, out Vector3 lineCenter, out Vector3 halfLine);
            Vector3 axis = GetSpawnLineAxis();
            float along = Random.Range(-lineLength * 0.5f, lineLength * 0.5f);
            Vector3 position = lineCenter + axis * along;
            position.z = transform.position.z;
            return position;
        }

        private void CleanupDeadEnemies()
        {
            for (int i = aliveEnemies.Count - 1; i >= 0; i--)
            {
                if (aliveEnemies[i] == null)
                {
                    aliveEnemies.RemoveAt(i);
                }
            }
        }

        private void ResolveTrainTargetIfNeeded()
        {
            if (trainTarget == null)
            {
                TrainRuntimeController2D train = ResolveTrainController();
                if (train != null)
                {
                    trainTarget = train.transform;
                }
            }

            groundScroller ??= ResolveGroundScroller();
        }

        private static GroundChunkScroller2D ResolveGroundScroller()
        {
            GroundChunkScroller2D[] scrollers = Resources.FindObjectsOfTypeAll<GroundChunkScroller2D>();
            for (int i = 0; i < scrollers.Length; i++)
            {
                GroundChunkScroller2D scroller = scrollers[i];
                if (scroller != null && scroller.gameObject.scene.IsValid())
                {
                    return scroller;
                }
            }

            return null;
        }

        private static TrainRuntimeController2D ResolveTrainController()
        {
            TrainRuntimeController2D[] trains = Resources.FindObjectsOfTypeAll<TrainRuntimeController2D>();
            for (int i = 0; i < trains.Length; i++)
            {
                TrainRuntimeController2D train = trains[i];
                if (train != null && train.gameObject.scene.IsValid())
                {
                    return train;
                }
            }

            return null;
        }

        private Vector3 GetSpawnLineAxis()
        {
            return spawnLineAxis.sqrMagnitude < 0.0001f ? DefaultSpawnLineAxis : spawnLineAxis.normalized;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.blue;
            GetSpawnLine(1f, out Vector3 positiveCenter, out Vector3 positiveHalfLine);
            GetSpawnLine(-1f, out Vector3 negativeCenter, out Vector3 negativeHalfLine);
            DrawSpawnLine(positiveCenter, positiveHalfLine);
            DrawSpawnLine(negativeCenter, negativeHalfLine);
        }

        private void GetSpawnLine(float side, out Vector3 lineCenter, out Vector3 halfLine)
        {
            Vector3 center = trainTarget != null ? trainTarget.position : transform.position;
            Vector3 lineAxis = GetSpawnLineAxis();
            Vector3 sideNormal = new Vector3(-lineAxis.y, lineAxis.x, 0f).normalized;
            float sideForwardOffset = side >= 0f ? positiveSideLineForwardOffset : negativeSideLineForwardOffset;

            lineCenter = center
                + lineAxis * (lineForwardOffset + sideForwardOffset)
                + sideNormal * (sideOffset * Mathf.Sign(side));
            lineCenter.z = transform.position.z;
            halfLine = lineAxis * (lineLength * 0.5f);
        }

        private static void DrawSpawnLine(Vector3 center, Vector3 halfLine)
        {
            Gizmos.DrawLine(center - halfLine, center + halfLine);
        }

        private Transform GetRandomCarriageTarget()
        {
            if (trainTarget == null)
            {
                return transform;
            }

            List<Transform> carriageTargets = new();
            AddShakeControllerCarriages(trainTarget, carriageTargets);
            CollectCarriageTargets(trainTarget, carriageTargets);
            if (carriageTargets.Count == 0)
            {
                return trainTarget;
            }

            return carriageTargets[Random.Range(0, carriageTargets.Count)];
        }

        private static void AddShakeControllerCarriages(Transform root, List<Transform> results)
        {
            TrainCarShakeController2D shakeController = root.GetComponentInParent<TrainCarShakeController2D>();
            shakeController ??= root.GetComponentInChildren<TrainCarShakeController2D>(true);
            if (shakeController == null)
            {
                return;
            }

            IReadOnlyList<Transform> carriageRoots = shakeController.CarriageRoots;
            for (int i = 0; i < carriageRoots.Count; i++)
            {
                Transform carriage = carriageRoots[i];
                if (carriage != null && !results.Contains(carriage))
                {
                    results.Add(carriage);
                }
            }
        }

        private static void CollectCarriageTargets(Transform root, List<Transform> results)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child == null)
                {
                    continue;
                }

                if (IsCarriageTarget(child))
                {
                    results.Add(child);
                    continue;
                }

                CollectCarriageTargets(child, results);
            }
        }

        private static bool IsCarriageTarget(Transform candidate)
        {
            if (candidate.GetComponentInChildren<Renderer>(true) == null || candidate.GetComponentInParent<GroundChunkScroller2D>() != null)
            {
                return false;
            }

            string objectName = candidate.name;
            if (objectName.IndexOf("Base", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            return objectName.IndexOf("TrainCarriage", System.StringComparison.OrdinalIgnoreCase) >= 0
                || objectName.IndexOf("Carriage", System.StringComparison.OrdinalIgnoreCase) >= 0
                || objectName.IndexOf("TrainHead", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
