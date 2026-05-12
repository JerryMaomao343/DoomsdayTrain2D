using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyHealth2D))]
    public sealed class EnemyDeathCoordinator2D : MonoBehaviour
    {
        private EnemyHealth2D health;
        private BoomerEnemy2D boomer;
        private NormalZombieBoardingAttack2D boardingAttack;
        private EnemySpineVisual2D spineVisual;

        private void Reset()
        {
            ResolveReferences();
        }

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            ResolveReferences();
        }

        public bool TryHandleDeath(EnemyDamageSource2D source)
        {
            ResolveReferences();
            if (health == null || health.DeathHandled)
            {
                return true;
            }

            if (boomer != null)
            {
                boomer.ResolveDeathFromCoordinator(source);
                return true;
            }

            if (boardingAttack != null && boardingAttack.TryHandleDeathFromCoordinator(source))
            {
                return true;
            }

            if (spineVisual != null)
            {
                spineVisual.PlayDeathAndDestroy(lowerGroundDeathSorting: true);
                return true;
            }

            return false;
        }

        private void ResolveReferences()
        {
            health ??= GetComponent<EnemyHealth2D>();
            boomer ??= GetComponent<BoomerEnemy2D>();
            boardingAttack ??= GetComponent<NormalZombieBoardingAttack2D>();
            spineVisual ??= GetComponent<EnemySpineVisual2D>();
            if (spineVisual == null)
            {
                spineVisual = GetComponentInChildren<EnemySpineVisual2D>(true);
            }
        }
    }
}
