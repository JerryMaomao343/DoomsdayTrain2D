using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    public static class UITransitionUtility2D
    {
        public static void SetCanvasGroupVisible(CanvasGroup canvasGroup, bool visible)
        {
            if (canvasGroup == null)
            {
                return;
            }

            canvasGroup.alpha = visible ? 1f : 0f;
            canvasGroup.interactable = visible;
            canvasGroup.blocksRaycasts = visible;
        }

        public static Tween FadeCanvasGroup(CanvasGroup canvasGroup, bool visible, float duration, Ease ease)
        {
            if (canvasGroup == null)
            {
                return null;
            }

            canvasGroup.gameObject.SetActive(true);
            canvasGroup.interactable = visible;
            canvasGroup.blocksRaycasts = visible;
            return DOTween
                .To(() => canvasGroup.alpha, value => canvasGroup.alpha = value, visible ? 1f : 0f, Mathf.Max(0f, duration))
                .SetEase(ease)
                .OnComplete(() =>
                {
                    if (!visible && canvasGroup != null)
                    {
                        canvasGroup.gameObject.SetActive(false);
                    }
                });
        }

        public static Tween FadeGraphic(Graphic graphic, float alpha, float duration, Ease ease)
        {
            if (graphic == null)
            {
                return null;
            }

            return DOTween
                .To(() => graphic.color.a, value => SetGraphicAlpha(graphic, value), alpha, Mathf.Max(0f, duration))
                .SetEase(ease);
        }

        public static Tween FadeSlide(
            CanvasGroup canvasGroup,
            RectTransform rectTransform,
            Vector2 from,
            Vector2 to,
            bool visible,
            float duration,
            Ease ease)
        {
            if (canvasGroup == null)
            {
                return null;
            }

            canvasGroup.gameObject.SetActive(true);
            canvasGroup.interactable = visible;
            canvasGroup.blocksRaycasts = visible;
            canvasGroup.alpha = visible ? 0f : 1f;
            if (rectTransform != null)
            {
                rectTransform.anchoredPosition = from;
            }

            Sequence sequence = DOTween.Sequence()
                .Append(DOTween.To(() => canvasGroup.alpha, value => canvasGroup.alpha = value, visible ? 1f : 0f, duration))
                .Join(DOTween.To(
                    () => rectTransform != null ? rectTransform.anchoredPosition : to,
                    value =>
                    {
                        if (rectTransform != null)
                        {
                            rectTransform.anchoredPosition = value;
                        }
                    },
                    to,
                    duration))
                .SetEase(ease);

            if (!visible)
            {
                sequence.OnComplete(() =>
                {
                    if (canvasGroup != null)
                    {
                        canvasGroup.gameObject.SetActive(false);
                    }
                });
            }

            return sequence;
        }

        public static void SetGraphicAlpha(Graphic graphic, float alpha)
        {
            if (graphic == null)
            {
                return;
            }

            Color color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }

        public static Tween PopOpen(CanvasGroup canvasGroup, RectTransform rect, float duration)
        {
            if (canvasGroup == null) return null;

            canvasGroup.gameObject.SetActive(true);
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
            canvasGroup.alpha = 0f;
            if (rect != null) rect.localScale = Vector3.one * 0.6f;

            float d = Mathf.Max(0.0001f, duration);
            Sequence seq = DOTween.Sequence();
            seq.Append(DOTween.To(() => canvasGroup.alpha, v => canvasGroup.alpha = v, 1f, d * 0.55f).SetEase(Ease.OutQuad));
            if (rect != null)
            {
                seq.Join(rect.DOScale(1.06f, d * 0.7f).SetEase(Ease.OutBack, 2.2f));
                seq.Append(rect.DOScale(1f, d * 0.3f).SetEase(Ease.OutQuad));
            }
            return seq;
        }

        public static Tween PopClose(CanvasGroup canvasGroup, RectTransform rect, float duration, System.Action onComplete = null)
        {
            if (canvasGroup == null)
            {
                onComplete?.Invoke();
                return null;
            }

            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
            float d = Mathf.Max(0.0001f, duration);
            Sequence seq = DOTween.Sequence();
            seq.Append(DOTween.To(() => canvasGroup.alpha, v => canvasGroup.alpha = v, 0f, d).SetEase(Ease.InQuad));
            if (rect != null)
            {
                seq.Join(rect.DOScale(0.7f, d).SetEase(Ease.InBack, 1.6f));
            }
            seq.OnComplete(() =>
            {
                if (canvasGroup != null) canvasGroup.gameObject.SetActive(false);
                if (rect != null) rect.localScale = Vector3.one;
                onComplete?.Invoke();
            });
            return seq;
        }
    }
}
