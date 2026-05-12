using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class TurretController2D : MonoBehaviour
    {
        [Header("Weapon")]
        [SerializeField] private TurretWeaponProfile2D weaponProfile;
        [SerializeField, Min(0.01f)] private float range = 8f;
        [SerializeField, Min(0.01f)] private float fireInterval = 1f;
        public Projectile2D bulletPrefab;
        [SerializeField] private Transform firePoint;
        [SerializeField] private SpriteRenderer turretRenderer;
        [SerializeField] private TurretMuzzleProfile2D muzzleProfile;
        [SerializeField] private LayerMask enemyLayerMask = ~0;
        [SerializeField, Min(1)] private int magazineSize = 50;
        [SerializeField, Min(0f)] private float reloadDuration = 1f;
        [SerializeField] private UIReloadBubble2D reloadBubblePrefab;
        [SerializeField, Min(0.01f)] private float turnStepInterval = 0.08f;
        [SerializeField, Min(0f)] private float targetSwitchMinInterval = 0.35f;
        [SerializeField, Min(0f)] private float targetSwitchScoreAdvantage = 1.5f;
        [SerializeField, Min(0f)] private float turnCostPerStep = 0.35f;
        [SerializeField, Min(0f)] private float currentTargetStickiness = 0.75f;
        [SerializeField] private bool prioritizeEliteTargets;
        [SerializeField, Min(0f)] private float eliteTargetScoreBonus = 10000f;
        [SerializeField, Min(0f)] private float trainThreatScoreBonus = 20000f;
        [SerializeField, Min(1)] private int fireWhileTurningStepThreshold = 5;
        [SerializeField] private bool usePredictiveAim = true;
        [SerializeField, Min(0f)] private float maxAimLeadTime = 2f;
        [SerializeField, Min(1)] private int maxTargetHits = 32;
        [SerializeField] private GameObject muzzleVfxPrefab;
        [SerializeField, Min(0.01f)] private float muzzleVfxLifetime = 1f;
        [SerializeField] private Vector3 muzzleVfxBaseEulerAngles = new Vector3(-150f, 90f, 0f);
        [SerializeField] private float muzzleVfxBaseDirectionAngle = 150f;
        [SerializeField] private TurretWeaponProfile2D.FireLoopAudioType fireLoopAudioType = TurretWeaponProfile2D.FireLoopAudioType.MachineGun;

        private float nextFireTime;
        private float reloadEndTime;
        private float nextTurnStepTime;
        private int currentDirectionIndex;
        private int targetDirectionIndex;
        private int ammoInMagazine;
        private float nextTargetSwitchTime;
        private EnemyMover2D currentTarget;
        private Collider2D[] targetHits;
        private bool fireLoopAudioActive;
        private bool isReloading;
        private UIReloadBubble2D activeReloadBubble;

        public int MagazineSize => ActiveMagazineSize;
        public int AmmoInMagazine => ammoInMagazine;
        public bool IsReloading => isReloading;
        private Projectile2D ActiveBulletPrefab => weaponProfile != null && weaponProfile.bulletPrefab != null ? weaponProfile.bulletPrefab : bulletPrefab;
        private float ActiveFireInterval => weaponProfile != null ? Mathf.Max(0.01f, weaponProfile.fireInterval) : Mathf.Max(0.01f, fireInterval);
        private int ActiveMagazineSize => weaponProfile != null ? Mathf.Max(1, weaponProfile.magazineSize) : Mathf.Max(1, magazineSize);
        private float ActiveReloadDuration => weaponProfile != null ? Mathf.Max(0f, weaponProfile.reloadDuration) : Mathf.Max(0f, reloadDuration);
        private bool ActivePrioritizeEliteTargets => weaponProfile != null ? weaponProfile.prioritizeEliteTargets : prioritizeEliteTargets;
        private float ActiveEliteTargetScoreBonus => weaponProfile != null ? Mathf.Max(0f, weaponProfile.eliteTargetScoreBonus) : eliteTargetScoreBonus;
        private float ActiveTrainThreatScoreBonus => weaponProfile != null ? Mathf.Max(0f, weaponProfile.trainThreatScoreBonus) : trainThreatScoreBonus;
        private TurretWeaponProfile2D.FireLoopAudioType ActiveFireLoopAudioType => weaponProfile != null ? weaponProfile.fireLoopAudioType : fireLoopAudioType;
        private UIReloadBubble2D ActiveReloadBubblePrefab => weaponProfile != null && weaponProfile.reloadBubblePrefab != null ? weaponProfile.reloadBubblePrefab : reloadBubblePrefab;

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
            FillMagazine();
            ApplyDirectionSprite();
            SetFireLoopAudioActive(false);
        }

        private void OnDisable()
        {
            SetFireLoopAudioActive(false);
        }

        private void OnValidate()
        {
            currentDirectionIndex = Mathf.Clamp(currentDirectionIndex, 0, Mathf.Max(0, GetDirectionCount() - 1));
            targetDirectionIndex = Mathf.Clamp(targetDirectionIndex, 0, Mathf.Max(0, GetDirectionCount() - 1));
            magazineSize = Mathf.Max(1, magazineSize);
            reloadDuration = Mathf.Max(0f, reloadDuration);
            maxTargetHits = Mathf.Max(1, maxTargetHits);
        }

        private void Update()
        {
            UpdateReloadState();
            if (isReloading)
            {
                SetFireLoopAudioActive(false);
                return;
            }

            currentTarget = FindBestTarget();
            if (currentTarget == null)
            {
                SetFireLoopAudioActive(false);
                return;
            }

            Vector2 muzzlePosition = GetMuzzlePosition(currentDirectionIndex);
            Vector2 aimPoint = GetAimPoint(currentTarget, muzzlePosition);
            Vector2 toTarget = aimPoint - muzzlePosition;
            targetDirectionIndex = GetDirectionIndex(toTarget);
            StepTowardTargetDirection();

            bool canAimFire = CanFireAtTargetDirection();
            if (canAimFire && !isReloading && ammoInMagazine <= 0)
            {
                BeginReload();
            }

            bool canFire = canAimFire && !isReloading && ammoInMagazine > 0;
            SetFireLoopAudioActive(canFire);

            if (canFire && Time.time >= nextFireTime)
            {
                if (Fire(currentTarget))
                {
                    ammoInMagazine = Mathf.Max(0, ammoInMagazine - 1);
                    nextFireTime = Time.time + ActiveFireInterval;

                    if (ammoInMagazine <= 0)
                    {
                        BeginReload();
                    }
                }
            }
        }

        private EnemyMover2D FindBestTarget()
        {
            EnsureTargetBuffer();
            int hitCount = Physics2D.OverlapCircleNonAlloc(transform.position, range, targetHits, enemyLayerMask);
            EnemyMover2D bestTarget = null;
            float bestScore = float.PositiveInfinity;
            float currentTargetScore = float.PositiveInfinity;
            float bestTargetPriorityDistance = float.PositiveInfinity;
            float currentTargetPriorityDistance = float.PositiveInfinity;
            bool currentTargetStillValid = false;
            bool bestTargetIsElite = false;
            bool currentTargetIsElite = currentTarget != null && TurretTargetUtility2D.IsEliteTarget(currentTarget);

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hit = targetHits[i];
                if (hit == null)
                {
                    continue;
                }

                EnemyMover2D enemy = hit.GetComponentInParent<EnemyMover2D>();
                if (enemy == null || !enemy.IsWeaponTargetable)
                {
                    continue;
                }

            float score = GetTargetScore(enemy, out float priorityDistance);
                if (enemy == currentTarget)
                {
                    currentTargetStillValid = true;
                    currentTargetScore = score - currentTargetStickiness;
                    currentTargetPriorityDistance = priorityDistance;
                }

                if (score < bestScore)
                {
                    bestTarget = enemy;
                    bestScore = score;
                    bestTargetPriorityDistance = priorityDistance;
                    bestTargetIsElite = TurretTargetUtility2D.IsEliteTarget(enemy);
                }
            }

            bool eliteShouldOverrideCurrent = ActivePrioritizeEliteTargets && bestTargetIsElite && !currentTargetIsElite;
            bool bestHasCloserThreatDistance = bestTarget != null
                && bestTargetPriorityDistance + 0.001f < currentTargetPriorityDistance;
            if (currentTargetStillValid
                && !eliteShouldOverrideCurrent
                && !bestHasCloserThreatDistance
                && currentTargetScore <= bestScore + targetSwitchScoreAdvantage)
            {
                return currentTarget;
            }

            if (currentTargetStillValid
                && Time.time < nextTargetSwitchTime
                && !eliteShouldOverrideCurrent
                && !bestHasCloserThreatDistance)
            {
                return currentTarget;
            }

            if (bestTarget != currentTarget)
            {
                nextTargetSwitchTime = Time.time + targetSwitchMinInterval;
            }

            return bestTarget;
        }

        private float GetTargetScore(EnemyMover2D enemy, out float priorityDistance)
        {
            Vector2 turretPosition = transform.position;
            Vector2 targetPoint = GetTargetPoint(enemy);
            priorityDistance = TurretTargetUtility2D.ResolvePriorityDistance(enemy, turretPosition, targetPoint);
            int directionIndex = GetDirectionIndex(targetPoint - turretPosition);
            int turnSteps = TurretMath2D.GetTurnStepDistance(currentDirectionIndex, directionIndex, GetDirectionCount());
            float eliteBonus = ActivePrioritizeEliteTargets && TurretTargetUtility2D.IsEliteTarget(enemy) ? ActiveEliteTargetScoreBonus : 0f;
            float trainThreatBonus = TurretTargetUtility2D.IsTrainThreat(enemy) ? ActiveTrainThreatScoreBonus : 0f;

            return priorityDistance + turnSteps * turnCostPerStep - eliteBonus - trainThreatBonus;
        }

        private void EnsureTargetBuffer()
        {
            int requiredSize = Mathf.Max(1, maxTargetHits);
            if (targetHits == null || targetHits.Length != requiredSize)
            {
                targetHits = new Collider2D[requiredSize];
            }
        }

        private bool Fire(EnemyMover2D target)
        {
            Projectile2D projectilePrefab = ActiveBulletPrefab;
            if (projectilePrefab == null || target == null)
            {
                return false;
            }

            Vector2 spawnPosition = GetMuzzlePosition(currentDirectionIndex);
            Vector2 targetPosition = GetAimPoint(target, spawnPosition);
            Vector2 fireDirection = targetPosition - spawnPosition;
            if (fireDirection.sqrMagnitude < 0.0001f)
            {
                fireDirection = GetDirectionVector(currentDirectionIndex);
            }

            Projectile2D projectile = RuntimeObjectPool2D.Get(projectilePrefab, spawnPosition, Quaternion.identity);
            if (projectile == null)
            {
                return false;
            }

            projectile.Initialize(fireDirection);
            SpawnMuzzleVfx();
            return true;
        }

        private void BeginReload()
        {
            if (isReloading)
            {
                return;
            }

            isReloading = true;
            reloadEndTime = Time.time + ActiveReloadDuration;
            SetFireLoopAudioActive(false);
            PlayReloadAudio();
            SpawnReloadBubble();
        }

        private void UpdateReloadState()
        {
            if (!isReloading)
            {
                return;
            }

            if (Time.time >= reloadEndTime)
            {
                FillMagazine();
            }
        }

        private void FillMagazine()
        {
            ammoInMagazine = ActiveMagazineSize;
            isReloading = false;
            activeReloadBubble = null;
        }

        private void SpawnReloadBubble()
        {
            UIReloadBubble2D bubblePrefab = ActiveReloadBubblePrefab;
            if (bubblePrefab == null)
            {
                return;
            }

            if (activeReloadBubble != null)
            {
                RuntimeObjectPool2D.Release(activeReloadBubble);
                activeReloadBubble = null;
            }

            RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
            UIRoot2D uiRoot = refs != null ? refs.UIRoot : UIRoot2D.Instance;
            Canvas ownerCanvas = uiRoot != null ? uiRoot.GetComponentInParent<Canvas>() : null;
            Transform parent = uiRoot != null ? uiRoot.WorldHudLayer : ownerCanvas != null ? ownerCanvas.transform : null;
            activeReloadBubble = RuntimeObjectPool2D.SpawnUI(bubblePrefab, parent);
            activeReloadBubble.name = bubblePrefab.name;
            activeReloadBubble.transform.SetAsFirstSibling();
            activeReloadBubble.Initialize(transform.position, ActiveReloadDuration, ownerCanvas, refs != null ? refs.MainCamera : null);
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

            currentDirectionIndex = TurretMath2D.GetNextDirectionIndex(currentDirectionIndex, targetDirectionIndex, directionCount);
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

            int turnSteps = TurretMath2D.GetTurnStepDistance(currentDirectionIndex, targetDirectionIndex, directionCount);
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
            Projectile2D projectilePrefab = ActiveBulletPrefab;
            if (!usePredictiveAim || target == null || projectilePrefab == null)
            {
                return targetPosition;
            }

            float bulletSpeed = projectilePrefab.Speed;
            if (bulletSpeed <= 0.001f)
            {
                return targetPosition;
            }

            Vector2 targetVelocity = target.WorldVelocity;
            float leadTime = TurretMath2D.CalculateInterceptTime(projectileOrigin, targetPosition, targetVelocity, bulletSpeed, maxAimLeadTime);
            return targetPosition + targetVelocity * leadTime;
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

        private void SetFireLoopAudioActive(bool active)
        {
            if (fireLoopAudioActive == active)
            {
                return;
            }

            TurretAudioUtility2D.SetFireLoop(ActiveFireLoopAudioType, active);
            fireLoopAudioActive = active;
        }

        private void PlayReloadAudio()
        {
            TurretAudioUtility2D.PlayReload(ActiveFireLoopAudioType);
        }

        private void SpawnMuzzleVfx()
        {
            EnsureMuzzleVfxPrefab();
            if (muzzleVfxPrefab == null || firePoint == null)
            {
                return;
            }

            GameObject vfxInstance = RuntimeObjectPool2D.Get(muzzleVfxPrefab, firePoint.position, Quaternion.identity);
            vfxInstance.name = muzzleVfxPrefab.name;
            ApplyMuzzleVfxTransform(vfxInstance.transform);
            TimedPoolRelease2D.ReleaseAfter(vfxInstance, muzzleVfxLifetime);
        }

        private void ApplyMuzzleVfxTransform(Transform vfxTransform)
        {
            float directionDelta = Mathf.DeltaAngle(muzzleVfxBaseDirectionAngle, GetFireAngle(currentDirectionIndex));
            Quaternion screenPlaneRotation = Quaternion.Euler(0f, 0f, directionDelta);
            Quaternion baseRotation = Quaternion.Euler(muzzleVfxBaseEulerAngles);

            vfxTransform.SetPositionAndRotation(firePoint.position, screenPlaneRotation * baseRotation);
            vfxTransform.localScale = Vector3.one;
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
