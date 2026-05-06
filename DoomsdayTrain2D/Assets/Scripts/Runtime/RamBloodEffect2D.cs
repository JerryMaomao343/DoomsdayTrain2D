using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class RamBloodEffect2D : MonoBehaviour
    {
        [SerializeField] private RamHitbox2D ramHitbox;
        [SerializeField] private ProgressiveSpriteStack2D bloodEffect;
        [SerializeField, Min(1)] private int killsToFull = 6;
        [SerializeField, Min(0)] private int currentRamKills;

        private RamHitbox2D subscribedHitbox;

        private void Reset()
        {
            AutoBind();
            RefreshVisual();
        }

        private void Awake()
        {
            AutoBind();
            RefreshVisual();
        }

        private void OnEnable()
        {
            AutoBind();
            Subscribe();
            RefreshVisual();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnValidate()
        {
            killsToFull = Mathf.Max(1, killsToFull);
            currentRamKills = Mathf.Max(0, currentRamKills);
            AutoBind();
            if (!Application.isPlaying)
            {
                RefreshVisual();
            }
        }

        public void AddRamKill()
        {
            SetRamKillCount(currentRamKills + 1);
        }

        public void SetRamKillCount(int killCount)
        {
            currentRamKills = Mathf.Max(0, killCount);
            RefreshVisual();
        }

        public void Clear()
        {
            currentRamKills = 0;
            RefreshVisual();
        }

        private void AutoBind()
        {
            ramHitbox ??= GetComponentInParent<RamHitbox2D>();
            if (bloodEffect == null)
            {
                bloodEffect = GetComponent<ProgressiveSpriteStack2D>();
            }
        }

        private void Subscribe()
        {
            if (ramHitbox == null || subscribedHitbox == ramHitbox)
            {
                return;
            }

            Unsubscribe();
            ramHitbox.EnemyRamKilled += HandleEnemyRamKilled;
            subscribedHitbox = ramHitbox;
        }

        private void Unsubscribe()
        {
            if (subscribedHitbox == null)
            {
                return;
            }

            subscribedHitbox.EnemyRamKilled -= HandleEnemyRamKilled;
            subscribedHitbox = null;
        }

        private void HandleEnemyRamKilled(RamHitbox2D _)
        {
            AddRamKill();
        }

        private void RefreshVisual()
        {
            if (bloodEffect == null)
            {
                return;
            }

            float progress = killsToFull > 0 ? Mathf.Clamp01((float)currentRamKills / killsToFull) : 0f;
            bloodEffect.SetProgress01(progress);
        }
    }
}
