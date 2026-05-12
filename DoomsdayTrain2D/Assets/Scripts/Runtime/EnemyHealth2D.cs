using System;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class EnemyHealth2D : MonoBehaviour
    {
        [Min(1)] public int maxHealth = 100;
        [SerializeField] private EnemyRuntimeState2D runtimeState;
        [SerializeField] private EnemyDeathCoordinator2D deathCoordinator;

        private int currentHealth;
        private bool isDead;
        private bool deathHandled;
        private bool killedByRam;

        public int MaxHealth => maxHealth;
        public int CurrentHealth => currentHealth;
        public bool IsDead => isDead;
        public bool KilledByRam => killedByRam;
        public bool DeathHandled => deathHandled;
        public event Action<EnemyHealth2D> Died;
        public event Action<EnemyHealth2D, int, EnemyDamageSource2D> Damaged;

        private void Reset()
        {
            runtimeState = GetComponent<EnemyRuntimeState2D>();
            deathCoordinator = GetComponent<EnemyDeathCoordinator2D>();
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
            TakeDamage(damage, EnemyDamageSource2D.Unknown);
        }

        public void TakeDamage(int damage, EnemyDamageSource2D source)
        {
            if (isDead || damage <= 0)
            {
                return;
            }

            currentHealth = Mathf.Max(0, currentHealth - damage);
            runtimeState?.NotifyDamaged(damage, source);
            Damaged?.Invoke(this, damage, source);

            if (currentHealth > 0)
            {
                return;
            }

            CompleteDeath(source);
        }

        public void KillByRam()
        {
            if (isDead)
            {
                return;
            }

            killedByRam = true;
            currentHealth = 0;
            CompleteDeath(EnemyDamageSource2D.Ram);
        }

        public void Kill(EnemyDamageSource2D source = EnemyDamageSource2D.Scripted)
        {
            if (isDead)
            {
                return;
            }

            if (source == EnemyDamageSource2D.Ram)
            {
                killedByRam = true;
            }

            currentHealth = 0;
            CompleteDeath(source);
        }

        public void MarkDeathHandled()
        {
            deathHandled = true;
        }

        public void HandleUnhandledDeath()
        {
            if (deathHandled)
            {
                return;
            }

            deathHandled = true;
            Release();
        }

        private void ResolveDeath(EnemyDamageSource2D source)
        {
            runtimeState?.NotifyDeathPending();
            if (deathHandled)
            {
                return;
            }

            if (deathCoordinator != null && deathCoordinator.TryHandleDeath(source))
            {
                return;
            }

            HandleUnhandledDeath();
        }

        private void CompleteDeath(EnemyDamageSource2D source)
        {
            if (isDead)
            {
                return;
            }

            isDead = true;
            runtimeState?.SetDying(source);
            Died?.Invoke(this);
            if (deathHandled)
            {
                return;
            }

            ResolveDeath(source);
        }

        private void Release()
        {
            if (!RuntimeObjectPool2D.Release(gameObject))
            {
                Destroy(gameObject);
            }
        }

        private void ResolveReferences()
        {
            if (runtimeState == null)
            {
                runtimeState = GetComponent<EnemyRuntimeState2D>();
            }

            if (deathCoordinator == null)
            {
                deathCoordinator = GetComponent<EnemyDeathCoordinator2D>();
                if (deathCoordinator == null)
                {
                    deathCoordinator = gameObject.AddComponent<EnemyDeathCoordinator2D>();
                }
            }
        }
    }
}
