using System;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class EnemyRuntimeState2D : MonoBehaviour, IPooledRuntimeObject2D
    {
        [SerializeField] private EnemyLifecycleState2D initialState = EnemyLifecycleState2D.Idle;

        private Transform currentTarget;

        public EnemyLifecycleState2D State { get; private set; } = EnemyLifecycleState2D.Inactive;
        public Transform CurrentTarget => currentTarget;
        public bool IsAlive => State < EnemyLifecycleState2D.Dying;
        public bool IsTargetable => State != EnemyLifecycleState2D.Inactive
            && State != EnemyLifecycleState2D.Pooled
            && State < EnemyLifecycleState2D.Dying;
        public bool IsThreateningTrain => State == EnemyLifecycleState2D.Boarding
            || State == EnemyLifecycleState2D.AttackingTrain;

        public event Action<EnemyRuntimeEvent2D> RuntimeEvent;
        public event Action<EnemyRuntimeState2D, EnemyLifecycleState2D, EnemyLifecycleState2D> StateChanged;

        private void Awake()
        {
            if (State == EnemyLifecycleState2D.Inactive)
            {
                SetState(initialState);
            }
        }

        private void OnEnable()
        {
            currentTarget = null;
            SetState(initialState);
            RaiseEvent(EnemyRuntimeEventType2D.Spawned, EnemyLifecycleState2D.Inactive, State);
        }

        public void OnBeforeReturnToPool()
        {
            EnemyLifecycleState2D previous = State;
            currentTarget = null;
            SetState(EnemyLifecycleState2D.Pooled);
            RaiseEvent(EnemyRuntimeEventType2D.Recycled, previous, State);
        }

        public void OnAfterTakeFromPool()
        {
            currentTarget = null;
            SetState(initialState);
            RaiseEvent(EnemyRuntimeEventType2D.Spawned, EnemyLifecycleState2D.Pooled, State);
        }

        public void SetIdle()
        {
            SetState(EnemyLifecycleState2D.Idle);
        }

        public void SetChasing(Transform target)
        {
            SetTarget(target);
            SetState(target != null ? EnemyLifecycleState2D.Chasing : EnemyLifecycleState2D.Idle);
        }

        public void SetBoarding(Transform target)
        {
            SetTarget(target);
            SetState(EnemyLifecycleState2D.Boarding);
        }

        public void SetAttackingTrain(Transform target)
        {
            SetTarget(target);
            SetState(EnemyLifecycleState2D.AttackingTrain);
        }

        public void SetDying(EnemyDamageSource2D source = EnemyDamageSource2D.Unknown)
        {
            if (State >= EnemyLifecycleState2D.Dying)
            {
                return;
            }

            EnemyLifecycleState2D previous = State;
            SetState(EnemyLifecycleState2D.Dying);
            RaiseEvent(EnemyRuntimeEventType2D.Died, previous, State, damageSource: source);
        }

        public void SetDead()
        {
            SetState(EnemyLifecycleState2D.Dead);
        }

        public void NotifyDamaged(int amount, EnemyDamageSource2D source)
        {
            RaiseEvent(EnemyRuntimeEventType2D.Damaged, State, State, amount, source);
        }

        public void NotifyDeathPending()
        {
            RaiseEvent(EnemyRuntimeEventType2D.DeathPending, State, State);
        }

        public void SetTarget(Transform target)
        {
            if (currentTarget == target)
            {
                return;
            }

            currentTarget = target;
            RaiseEvent(EnemyRuntimeEventType2D.TargetChanged, State, State, target: target);
        }

        private void SetState(EnemyLifecycleState2D nextState)
        {
            if (State == nextState)
            {
                return;
            }

            EnemyLifecycleState2D previous = State;
            State = nextState;
            StateChanged?.Invoke(this, previous, State);
            RaiseEvent(EnemyRuntimeEventType2D.StateChanged, previous, State);
        }

        private void RaiseEvent(
            EnemyRuntimeEventType2D type,
            EnemyLifecycleState2D previous,
            EnemyLifecycleState2D current,
            int amount = 0,
            EnemyDamageSource2D damageSource = EnemyDamageSource2D.Unknown,
            Transform target = null)
        {
            RuntimeEvent?.Invoke(new EnemyRuntimeEvent2D(
                type,
                this,
                previous,
                current,
                amount,
                damageSource,
                target != null ? target : currentTarget));
        }
    }
}
