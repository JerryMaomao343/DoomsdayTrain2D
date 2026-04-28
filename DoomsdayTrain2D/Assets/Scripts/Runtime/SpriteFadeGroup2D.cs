using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class SpriteFadeGroup2D : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float fadeDuration = 0.2f;
        [SerializeField] private Ease fadeEase = Ease.OutCubic;

        private readonly Dictionary<SpriteRenderer, float> originalAlphaByRenderer = new();
        private readonly List<Tween> activeTweens = new();

        public void FadeOutTargets(IReadOnlyList<Transform> targets)
        {
            FadeTargets(targets, null, 0f, deactivateOnComplete: true);
        }

        public void FadeInTargets(IReadOnlyList<Transform> targets, IReadOnlyList<bool> activeStates)
        {
            FadeTargets(targets, activeStates, 1f, deactivateOnComplete: false);
        }

        private void FadeTargets(IReadOnlyList<Transform> targets, IReadOnlyList<bool> activeStates, float alphaFactor, bool deactivateOnComplete)
        {
            KillActiveTweens();
            if (targets == null)
            {
                return;
            }

            for (int i = 0; i < targets.Count; i++)
            {
                Transform target = targets[i];
                if (target == null)
                {
                    continue;
                }

                bool shouldBeActive = activeStates == null || i >= activeStates.Count || activeStates[i];
                if (!shouldBeActive && !deactivateOnComplete)
                {
                    target.gameObject.SetActive(false);
                    continue;
                }

                target.gameObject.SetActive(true);
                FadeTarget(target, alphaFactor, deactivateOnComplete);
            }
        }

        private void FadeTarget(Transform target, float alphaFactor, bool deactivateOnComplete)
        {
            List<SpriteRenderer> renderers = new();
            CacheTargetRenderers(target, renderers);
            if (renderers.Count == 0)
            {
                target.gameObject.SetActive(!deactivateOnComplete);
                return;
            }

            int pendingTweens = 0;
            for (int i = 0; i < renderers.Count; i++)
            {
                SpriteRenderer spriteRenderer = renderers[i];
                if (spriteRenderer == null)
                {
                    continue;
                }

                float originalAlpha = originalAlphaByRenderer.TryGetValue(spriteRenderer, out float cachedAlpha)
                    ? cachedAlpha
                    : spriteRenderer.color.a;

                if (alphaFactor >= 0.999f)
                {
                    Color hiddenColor = spriteRenderer.color;
                    hiddenColor.a = 0f;
                    spriteRenderer.color = hiddenColor;
                }

                pendingTweens++;
                Tween tween = DOTween
                    .To(
                        () => spriteRenderer.color.a,
                        value =>
                        {
                            Color color = spriteRenderer.color;
                            color.a = value;
                            spriteRenderer.color = color;
                        },
                        originalAlpha * alphaFactor,
                        fadeDuration)
                    .SetEase(fadeEase)
                    .OnComplete(() =>
                    {
                        pendingTweens--;
                        if (!deactivateOnComplete || pendingTweens > 0)
                        {
                            return;
                        }

                        target.gameObject.SetActive(false);
                    });

                activeTweens.Add(tween);
            }
        }

        private void CacheTargetRenderers(Transform target, List<SpriteRenderer> buffer)
        {
            buffer.Clear();
            SpriteRenderer[] renderers = target.GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer spriteRenderer = renderers[i];
                if (spriteRenderer == null)
                {
                    continue;
                }

                if (!originalAlphaByRenderer.ContainsKey(spriteRenderer))
                {
                    originalAlphaByRenderer.Add(spriteRenderer, spriteRenderer.color.a);
                }

                buffer.Add(spriteRenderer);
            }
        }

        private void KillActiveTweens()
        {
            for (int i = 0; i < activeTweens.Count; i++)
            {
                Tween tween = activeTweens[i];
                if (tween != null && tween.active)
                {
                    tween.Kill();
                }
            }

            activeTweens.Clear();
        }

        private void OnDestroy()
        {
            KillActiveTweens();
        }
    }
}
