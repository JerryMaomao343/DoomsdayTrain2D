using System;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class EnemyHealth2D : MonoBehaviour
    {
        [Min(1)] public int maxHealth = 100;
        [SerializeField] private EnemySpineVisual2D spineVisual;

        private int currentHealth;
        private bool isDead;
        private bool deathHandled;
        private bool killedByRam;

        public int MaxHealth => maxHealth;
        public int CurrentHealth => currentHealth;
        public bool IsDead => isDead;
        public bool KilledByRam => killedByRam;
        public event Action<EnemyHealth2D> Died;

        private void Reset()
        {
            spineVisual = GetComponent<EnemySpineVisual2D>();
            if (spineVisual == null)
            {
                spineVisual = GetComponentInChildren<EnemySpineVisual2D>(true);
            }
        }

        private void Awake()
        {
            ResolveReferences();
            currentHealth = maxHealth;
        }

        private void OnEnable()
        {
            ResolveReferences();
            currentHealth = maxHealth;
            isDead = false;
            deathHandled = false;
            killedByRam = false;
        }

        public void TakeDamage(int damage)
        {
            if (isDead || damage <= 0)
            {
                return;
            }

            currentHealth = Mathf.Max(0, currentHealth - damage);
            spineVisual?.PlayHitFlash();

            if (currentHealth > 0)
            {
                return;
            }

            isDead = true;
            Died?.Invoke(this);
            if (deathHandled)
            {
                return;
            }

            if (spineVisual != null)
            {
                spineVisual.PlayDeathAndDestroy();
            }
            else
            {
                Destroy(gameObject);
            }
        }

        public void KillByRam()
        {
            if (isDead)
            {
                return;
            }

            killedByRam = true;
            currentHealth = 0;
            isDead = true;
            Died?.Invoke(this);
            if (deathHandled)
            {
                return;
            }

            if (spineVisual != null)
            {
                spineVisual.PlayDeathAndDestroy();
            }
            else
            {
                Destroy(gameObject);
            }
        }

        public void MarkDeathHandled()
        {
            deathHandled = true;
        }

        private void ResolveReferences()
        {
            if (spineVisual == null)
            {
                spineVisual = GetComponent<EnemySpineVisual2D>();
            }

            if (spineVisual == null)
            {
                spineVisual = GetComponentInChildren<EnemySpineVisual2D>(true);
            }
        }
    }
}
