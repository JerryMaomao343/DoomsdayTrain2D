using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    public enum EnemyLifecycleState2D
    {
        Inactive = 0,
        Idle = 10,
        Chasing = 20,
        Boarding = 30,
        AttackingTrain = 40,
        Dying = 50,
        Dead = 60,
        Pooled = 70
    }

    public enum EnemyDamageSource2D
    {
        Unknown = 0,
        Projectile = 10,
        Ram = 20,
        Explosion = 30,
        Scripted = 40
    }

    public enum EnemyRuntimeEventType2D
    {
        Spawned = 0,
        Recycled = 10,
        StateChanged = 20,
        TargetChanged = 30,
        Damaged = 40,
        Died = 50,
        DeathPending = 60
    }

    public readonly struct EnemyRuntimeEvent2D
    {
        public EnemyRuntimeEvent2D(
            EnemyRuntimeEventType2D type,
            EnemyRuntimeState2D enemy,
            EnemyLifecycleState2D previousState,
            EnemyLifecycleState2D currentState,
            int amount = 0,
            EnemyDamageSource2D damageSource = EnemyDamageSource2D.Unknown,
            Transform target = null)
        {
            Type = type;
            Enemy = enemy;
            PreviousState = previousState;
            CurrentState = currentState;
            Amount = amount;
            DamageSource = damageSource;
            Target = target;
        }

        public EnemyRuntimeEventType2D Type { get; }
        public EnemyRuntimeState2D Enemy { get; }
        public EnemyLifecycleState2D PreviousState { get; }
        public EnemyLifecycleState2D CurrentState { get; }
        public int Amount { get; }
        public EnemyDamageSource2D DamageSource { get; }
        public Transform Target { get; }
    }
}
