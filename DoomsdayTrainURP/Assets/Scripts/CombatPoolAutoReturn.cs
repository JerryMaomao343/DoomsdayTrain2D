using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CombatPoolAutoReturn : MonoBehaviour
{
    private Coroutine autoReturnCoroutine;
    private ParticleSystem[] particleSystems = new ParticleSystem[0];
    private TrailRenderer[] trailRenderers = new TrailRenderer[0];

    private void Awake()
    {
        CacheVisuals();
    }

    public void Schedule(float duration)
    {
        CacheVisuals();
        CancelScheduledReturn();
        RestartVisuals();

        if (duration <= 0f)
        {
            CombatObjectPool.Release(gameObject);
            return;
        }

        autoReturnCoroutine = StartCoroutine(ReturnAfterDelay(duration));
    }

    private IEnumerator ReturnAfterDelay(float duration)
    {
        yield return new WaitForSeconds(duration);
        autoReturnCoroutine = null;
        CombatObjectPool.Release(gameObject);
    }

    private void OnDisable()
    {
        CancelScheduledReturn();
        StopVisuals();
    }

    private void CacheVisuals()
    {
        particleSystems = GetComponentsInChildren<ParticleSystem>(true);
        trailRenderers = GetComponentsInChildren<TrailRenderer>(true);
    }

    private void RestartVisuals()
    {
        for (int i = 0; i < trailRenderers.Length; i++)
        {
            if (trailRenderers[i] != null)
                trailRenderers[i].Clear();
        }

        for (int i = 0; i < particleSystems.Length; i++)
        {
            if (particleSystems[i] == null)
                continue;

            particleSystems[i].Clear(true);
            particleSystems[i].Play(true);
        }
    }

    private void StopVisuals()
    {
        for (int i = 0; i < particleSystems.Length; i++)
        {
            if (particleSystems[i] != null)
                particleSystems[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        for (int i = 0; i < trailRenderers.Length; i++)
        {
            if (trailRenderers[i] != null)
                trailRenderers[i].Clear();
        }
    }

    private void CancelScheduledReturn()
    {
        if (autoReturnCoroutine == null)
            return;

        StopCoroutine(autoReturnCoroutine);
        autoReturnCoroutine = null;
    }
}
