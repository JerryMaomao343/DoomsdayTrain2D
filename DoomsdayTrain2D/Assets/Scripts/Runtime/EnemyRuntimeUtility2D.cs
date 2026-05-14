using UnityEngine;
using UnityEngine.Rendering;

namespace DoomsdayTrain2D.Runtime
{
    public static class EnemyRuntimeUtility2D
    {
        public static bool TryResolveCoreComponents(
            Component source,
            out EnemyMover2D mover,
            out EnemyHealth2D health,
            out EnemySpineVisual2D spineVisual)
        {
            mover = FindEnemyMover(source);
            health = FindEnemyHealth(source);
            spineVisual = FindEnemySpineVisual(source);
            return mover != null || health != null || spineVisual != null;
        }

        public static EnemyRuntimeState2D FindRuntimeState(Component source)
        {
            if (source == null)
            {
                return null;
            }

            return source.GetComponent<EnemyRuntimeState2D>()
                ?? source.GetComponentInParent<EnemyRuntimeState2D>()
                ?? source.GetComponentInChildren<EnemyRuntimeState2D>(true);
        }

        public static EnemyMover2D FindEnemyMover(Component source)
        {
            if (source == null)
            {
                return null;
            }

            return source.GetComponent<EnemyMover2D>()
                ?? source.GetComponentInParent<EnemyMover2D>();
        }

        public static EnemyHealth2D FindEnemyHealth(Component source)
        {
            if (source == null)
            {
                return null;
            }

            return source.GetComponent<EnemyHealth2D>()
                ?? source.GetComponentInParent<EnemyHealth2D>();
        }

        public static EnemySpineVisual2D FindEnemySpineVisual(Component source)
        {
            if (source == null)
            {
                return null;
            }

            return source.GetComponent<EnemySpineVisual2D>()
                ?? source.GetComponentInParent<EnemySpineVisual2D>()
                ?? source.GetComponentInChildren<EnemySpineVisual2D>(true);
        }

        public static ITrainThreatState2D FindTrainThreatState(Component source)
        {
            if (source == null)
            {
                return null;
            }

            MonoBehaviour[] behaviours = source.GetComponents<MonoBehaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] is ITrainThreatState2D threatState)
                {
                    return threatState;
                }
            }

            EnemyMover2D mover = FindEnemyMover(source);
            if (mover != null && mover != source)
            {
                behaviours = mover.GetComponents<MonoBehaviour>();
                for (int i = 0; i < behaviours.Length; i++)
                {
                    if (behaviours[i] is ITrainThreatState2D threatState)
                    {
                        return threatState;
                    }
                }
            }

            return null;
        }

        public static bool IsChildOfTrainCar(Transform transform)
        {
            return transform != null
                && transform.parent != null
                && transform.parent.GetComponentInParent<TrainCarHealth2D>() != null;
        }

        public static void ClearRigidbodyVelocity(Rigidbody2D body)
        {
            if (body == null)
            {
                return;
            }

            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
        }

        public static void KeepRigidbodyTargetable(Rigidbody2D body)
        {
            if (body == null)
            {
                return;
            }

            ClearRigidbodyVelocity(body);
            body.bodyType = RigidbodyType2D.Kinematic;
            body.simulated = true;
        }

        public static void DisableRigidbodySimulation(Rigidbody2D body)
        {
            if (body == null)
            {
                return;
            }

            ClearRigidbodyVelocity(body);
            body.simulated = false;
        }

        public static void DisableColliders(Component root)
        {
            if (root == null)
            {
                return;
            }

            Collider2D[] colliders = root.GetComponentsInChildren<Collider2D>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                {
                    colliders[i].enabled = false;
                }
            }
        }

        public static void ApplyGroundDeathSorting(Component root, string sortingLayerName, int sortingOrder)
        {
            if (root == null || IsChildOfTrainCar(root.transform))
            {
                return;
            }

            YSort2D ySort = root.GetComponent<YSort2D>();
            if (ySort != null)
            {
                ySort.enabled = false;
            }

            SortingGroup sortingGroup = root.GetComponent<SortingGroup>();
            if (sortingGroup != null)
            {
                if (!string.IsNullOrWhiteSpace(sortingLayerName))
                {
                    sortingGroup.sortingLayerName = sortingLayerName;
                }

                sortingGroup.sortingOrder = sortingOrder;
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(sortingLayerName))
                {
                    renderer.sortingLayerName = sortingLayerName;
                }

                renderer.sortingOrder = sortingOrder;
            }
        }
    }
}
