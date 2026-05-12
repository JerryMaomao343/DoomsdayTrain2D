using System.Collections;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    public sealed class TimedPoolRelease2D : MonoBehaviour, IPooledRuntimeObject2D
    {
        private Coroutine releaseRoutine;

        public static void ReleaseAfter(GameObject target, float delay)
        {
            if (target == null)
            {
                return;
            }

            TimedPoolRelease2D releaser = target.GetComponent<TimedPoolRelease2D>();
            if (releaser == null)
            {
                releaser = target.AddComponent<TimedPoolRelease2D>();
            }

            releaser.Schedule(delay);
        }

        public void OnBeforeReturnToPool()
        {
            StopReleaseRoutine();
        }

        public void OnAfterTakeFromPool()
        {
            StopReleaseRoutine();
        }

        private void Schedule(float delay)
        {
            StopReleaseRoutine();
            releaseRoutine = StartCoroutine(ReleaseRoutine(Mathf.Max(0f, delay)));
        }

        private IEnumerator ReleaseRoutine(float delay)
        {
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            releaseRoutine = null;
            if (!RuntimeObjectPool2D.Release(gameObject))
            {
                Destroy(gameObject);
            }
        }

        private void StopReleaseRoutine()
        {
            if (releaseRoutine != null)
            {
                StopCoroutine(releaseRoutine);
                releaseRoutine = null;
            }
        }
    }
}
