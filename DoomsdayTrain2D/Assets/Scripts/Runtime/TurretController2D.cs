using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class TurretController2D : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float range = 8f;
        [SerializeField, Min(0.01f)] private float fireInterval = 1f;
        public Projectile2D bulletPrefab;
        [SerializeField] private Transform firePoint;
        [SerializeField] private SpriteRenderer turretRenderer;
        [SerializeField] private TurretMuzzleProfile2D muzzleProfile;
        [SerializeField] private LayerMask enemyLayerMask = ~0;
        [SerializeField, Min(0.01f)] private float turnStepInterval = 0.08f;
        [SerializeField, Min(0f)] private float targetSwitchMinInterval = 0.35f;
        [SerializeField, Min(0f)] private float targetSwitchScoreAdvantage = 1.5f;
        [SerializeField, Min(0f)] private float turnCostPerStep = 0.35f;
        [SerializeField, Min(0f)] private float currentTargetStickiness = 0.75f;
        [SerializeField, Min(1)] private int fireWhileTurningStepThreshold = 5;
        [SerializeField] private bool usePredictiveAim = true;
        [SerializeField, Min(0f)] private float maxAimLeadTime = 2f;
        [SerializeField, Min(1)] private int maxTargetHits = 32;
        [SerializeField] private GameObject muzzleVfxPrefab;
        [SerializeField, Min(0.01f)] private float muzzleVfxLifetime = 1f;
        [SerializeField] private Vector3 muzzleVfxBaseEulerAngles = new Vector3(-150f, 90f, 0f);
        [SerializeField] private float muzzleVfxBaseDirectionAngle = 150f;

        private float nextFireTime;
        private float nextTurnStepTime;
        private int currentDirectionIndex;
        private int targetDirectionIndex;
        private float nextTargetSwitchTime;
        private EnemyMover2D currentTarget;
        private Collider2D[] targetHits;
        private bool machineGunAudioActive;

        private void Reset()
        {
            turretRenderer = GetComponentInChildren<SpriteRenderer>();
            firePoint = transform;
        }

        private void Awake()
        {
            if (turretRenderer == null)
            {
                turretRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (firePoint == null)
            {
                firePoint = transform;
            }

            EnsureTargetBuffer();
            ApplyDirectionSprite();
            SetMachineGunAudioActive(false);
        }

        private void OnDisable()
        {
            SetMachineGunAudioActive(false);
        }

        private void OnValidate()
        {
            currentDirectionIndex = Mathf.Clamp(currentDirectionIndex, 0, Mathf.Max(0, GetDirectionCount() - 1));
            targetDirectionIndex = Mathf.Clamp(targetDirectionIndex, 0, Mathf.Max(0, GetDirectionCount() - 1));
            maxTargetHits = Mathf.Max(1, maxTargetHits);
        }

        private void Update()
        {
            currentTarget = FindBestTarget();
            if (currentTarget == null)
            {
                SetMachineGunAudioActive(false);
                return;
            }

            Vector2 aimPoint = GetAimPoint(currentTarget, GetMuzzlePosition(currentDirectionIndex));
            Vector2 toTarget = aimPoint - (Vector2)transform.position;
            targetDirectionIndex = GetDirectionIndex(toTarget);
            StepTowardTargetDirection();

            bool canFire = CanFireAtTargetDirection();
            SetMachineGunAudioActive(canFire);

            if (canFire && Time.time >= nextFireTime)
            {
                Fire(currentTarget);
                nextFireTime = Time.time + fireInterval;
            }
        }

        private EnemyMover2D FindBestTarget()
        {
            EnsureTargetBuffer();
            int hitCount = Physics2D.OverlapCircleNonAlloc(transform.position, range, targetHits, enemyLayerMask);
            EnemyMover2D bestTarget = null;
            float bestScore = float.PositiveInfinity;
            float currentTargetScore = float.PositiveInfinity;
            bool currentTargetStillValid = false;

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hit = targetHits[i];
                if (hit == null)
                {
                    continue;
                }

                EnemyMover2D enemy = hit.GetComponentInParent<EnemyMover2D>();
                if (enemy == null || !enemy.isActiveAndEnabled)
                {
                    continue;
                }

                float score = GetTargetScore(enemy);
                if (enemy == currentTarget)
                {
                    currentTargetStillValid = true;
                    currentTargetScore = score - currentTargetStickiness;
                }

                if (score < bestScore)
                {
                    bestTarget = enemy;
                    bestScore = score;
                }
            }

            if (currentTargetStillValid && currentTargetScore <= bestScore + targetSwitchScoreAdvantage)
            {
                return currentTarget;
            }

            if (currentTargetStillValid && Time.time < nextTargetSwitchTime)
            {
                return currentTarget;
            }

            if (bestTarget != currentTarget)
            {
                nextTargetSwitchTime = Time.time + targetSwitchMinInterval;
            }

            return bestTarget;
        }

        private float GetTargetScore(EnemyMover2D enemy)
        {
            Vector2 turretPosition = transform.position;
            Vector2 targetPoint = GetTargetPoint(enemy);
            float distance = Vector2.Distance(turretPosition, targetPoint);
            int directionIndex = GetDirectionIndex(targetPoint - turretPosition);
            int turnSteps = GetTurnStepDistance(currentDirectionIndex, directionIndex, GetDirectionCount());

            return distance + turnSteps * turnCostPerStep;
        }

        private void EnsureTargetBuffer()
        {
            int requiredSize = Mathf.Max(1, maxTargetHits);
            if (targetHits == null || targetHits.Length != requiredSize)
            {
                targetHits = new Collider2D[requiredSize];
            }
        }

        private void Fire(EnemyMover2D target)
        {
            if (bulletPrefab == null || target == null)
            {
                return;
            }

            Vector2 spawnPosition = GetMuzzlePosition(currentDirectionIndex);
            Vector2 targetPosition = GetAimPoint(target, spawnPosition);
            Vector2 fireDirection = targetPosition - spawnPosition;
            if (fireDirection.sqrMagnitude < 0.0001f)
            {
                fireDirection = GetDirectionVector(currentDirectionIndex);
            }

            Projectile2D projectile = Instantiate(bulletPrefab, spawnPosition, Quaternion.identity);
            projectile.Initialize(fireDirection);
            SpawnMuzzleVfx();
        }

        private void StepTowardTargetDirection()
        {
            int directionCount = GetDirectionCount();
            if (directionCount == 0)
            {
                return;
            }

            if (currentDirectionIndex == targetDirectionIndex || Time.time < nextTurnStepTime)
            {
                ApplyDirectionSprite();
                return;
            }

            currentDirectionIndex = GetNextDirectionIndex(currentDirectionIndex, targetDirectionIndex, directionCount);
            nextTurnStepTime = Time.time + turnStepInterval;
            ApplyDirectionSprite();
        }

        private bool CanFireAtTargetDirection()
        {
            int directionCount = GetDirectionCount();
            if (directionCount <= 0)
            {
                return false;
            }

            int turnSteps = GetTurnStepDistance(currentDirectionIndex, targetDirectionIndex, directionCount);
            return turnSteps < fireWhileTurningStepThreshold;
        }

        private void ApplyDirectionSprite()
        {
            if (turretRenderer != null && muzzleProfile != null && muzzleProfile.FrameCount > 0)
            {
                TurretMuzzleProfile2D.Frame frame = muzzleProfile.GetFrame(currentDirectionIndex);
                if (frame.sprite != null)
                {
                    turretRenderer.sprite = frame.sprite;
                }
            }

            UpdateFirePoint();
        }

        private int GetDirectionIndex(Vector2 direction)
        {
            if (muzzleProfile != null && muzzleProfile.FrameCount > 0)
            {
                return muzzleProfile.GetNearestFrameIndex(direction);
            }

            return 0;
        }

        private int GetDirectionCount()
        {
            if (muzzleProfile != null && muzzleProfile.FrameCount > 0)
            {
                return muzzleProfile.FrameCount;
            }

            return 1;
        }

        private float GetDirectionAngle(int directionIndex)
        {
            if (muzzleProfile != null && muzzleProfile.FrameCount > 0)
            {
                return muzzleProfile.GetFrame(directionIndex).angle;
            }

            return transform.eulerAngles.z;
        }

        private Vector2 GetDirectionVector(int directionIndex)
        {
            if (muzzleProfile != null && muzzleProfile.FrameCount > 0)
            {
                return muzzleProfile.GetFireDirection(directionIndex);
            }

            float radians = GetDirectionAngle(directionIndex) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)).normalized;
        }

        private Vector2 GetMuzzlePosition(int directionIndex)
        {
            return firePoint != null ? firePoint.position : transform.position;
        }

        private Vector2 GetStoredMuzzlePosition(int directionIndex)
        {
            if (muzzleProfile != null && muzzleProfile.FrameCount > 0)
            {
                return transform.TransformPoint(muzzleProfile.GetFrame(directionIndex).muzzleLocalPosition);
            }

            return firePoint != null ? firePoint.position : transform.position;
        }

        private static Vector2 GetTargetPoint(EnemyMover2D target)
        {
            Collider2D targetCollider = target.GetComponentInChildren<Collider2D>();
            if (targetCollider != null)
            {
                return targetCollider.bounds.center;
            }

            return target.transform.position;
        }

        private Vector2 GetAimPoint(EnemyMover2D target, Vector2 projectileOrigin)
        {
            Vector2 targetPosition = GetTargetPoint(target);
            if (!usePredictiveAim || target == null || bulletPrefab == null)
            {
                return targetPosition;
            }

            float bulletSpeed = bulletPrefab.Speed;
            if (bulletSpeed <= 0.001f)
            {
                return targetPosition;
            }

            float leadTime = Mathf.Min(Vector2.Distance(projectileOrigin, targetPosition) / bulletSpeed, maxAimLeadTime);
            return targetPosition + target.CurrentVelocity * leadTime;
        }

        private void UpdateFirePoint()
        {
            if (firePoint == null)
            {
                return;
            }

            firePoint.position = GetStoredMuzzlePosition(currentDirectionIndex);
            firePoint.rotation = Quaternion.Euler(0f, 0f, GetFireAngle(currentDirectionIndex));
        }

        private void EnsureMuzzleVfxPrefab()
        {
            if (muzzleVfxPrefab == null)
            {
                muzzleVfxPrefab = Resources.Load<GameObject>("VFX/MinigunMuzzleStandard");
            }
        }

        private void SetMachineGunAudioActive(bool active)
        {
            if (machineGunAudioActive != active)
            {
                RuntimeAudioSystem2D.SetMachineGunFiring(active);
                machineGunAudioActive = active;
            }
        }

        private void SpawnMuzzleVfx()
        {
            EnsureMuzzleVfxPrefab();
            if (muzzleVfxPrefab == null || firePoint == null)
            {
                return;
            }

            GameObject vfxInstance = Instantiate(muzzleVfxPrefab, firePoint.position, Quaternion.identity);
            vfxInstance.name = muzzleVfxPrefab.name;
            ApplyMuzzleVfxTransform(vfxInstance.transform);
            Destroy(vfxInstance, muzzleVfxLifetime);
        }

        private void ApplyMuzzleVfxTransform(Transform vfxTransform)
        {
            float directionDelta = Mathf.DeltaAngle(muzzleVfxBaseDirectionAngle, GetFireAngle(currentDirectionIndex));
            Quaternion screenPlaneRotation = Quaternion.Euler(0f, 0f, directionDelta);
            Quaternion baseRotation = Quaternion.Euler(muzzleVfxBaseEulerAngles);

            vfxTransform.SetPositionAndRotation(firePoint.position, screenPlaneRotation * baseRotation);
            vfxTransform.localScale = Vector3.one;
        }

        private static int GetNextDirectionIndex(int current, int target, int directionCount)
        {
            directionCount = Mathf.Max(1, directionCount);
            int clockwiseDistance = (target - current + directionCount) % directionCount;
            int counterClockwiseDistance = (current - target + directionCount) % directionCount;
            if (clockwiseDistance <= counterClockwiseDistance)
            {
                return (current + 1) % directionCount;
            }

            return (current - 1 + directionCount) % directionCount;
        }

        private static int GetTurnStepDistance(int current, int target, int directionCount)
        {
            directionCount = Mathf.Max(1, directionCount);
            int clockwiseDistance = (target - current + directionCount) % directionCount;
            int counterClockwiseDistance = (current - target + directionCount) % directionCount;
            return Mathf.Min(clockwiseDistance, counterClockwiseDistance);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.92f, 0f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, range);
            DrawMuzzlePathGizmo();

            Vector2 muzzlePosition = GetMuzzlePosition(currentDirectionIndex);
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(muzzlePosition, muzzlePosition + GetDirectionVector(currentDirectionIndex) * 0.8f);
        }

        private void DrawMuzzlePathGizmo()
        {
            if (muzzleProfile != null && muzzleProfile.FrameCount > 0)
            {
                Gizmos.color = Color.yellow;
                Vector3 previousMuzzleGizmoPoint = GetStoredMuzzlePosition(0);
                for (int i = 0; i < muzzleProfile.FrameCount; i++)
                {
                    Vector3 point = GetStoredMuzzlePosition(i);
                    Gizmos.DrawWireSphere(point, 0.06f);
                    if (i > 0)
                    {
                        Gizmos.DrawLine(previousMuzzleGizmoPoint, point);
                    }

                    previousMuzzleGizmoPoint = point;
                }

                if (muzzleProfile.FrameCount > 1)
                {
                    Gizmos.DrawLine(GetStoredMuzzlePosition(muzzleProfile.FrameCount - 1), GetStoredMuzzlePosition(0));
                }

                return;
            }
        }

        private float GetFireAngle(int directionIndex)
        {
            if (muzzleProfile != null && muzzleProfile.FrameCount > 0)
            {
                return muzzleProfile.GetFrame(directionIndex).fireAngle;
            }

            return GetDirectionAngle(directionIndex);
        }
    }
}
