using DG.Tweening;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public class UIView2D : MonoBehaviour
    {
        [SerializeField] private UILayer2D layer = UILayer2D.Screen;
        [SerializeField, Min(0f)] private float defaultFadeDuration = 0.18f;
        [SerializeField] private bool hideOnAwake;

        private CanvasGroup canvasGroup;
        private Tween visibilityTween;

        public UILayer2D Layer => layer;
        public bool IsVisible { get; private set; }
        public CanvasGroup CanvasGroup => ResolveCanvasGroup();

        protected virtual void Awake()
        {
            ResolveCanvasGroup();
            if (hideOnAwake)
            {
                HideInstant();
            }
        }

        protected virtual void OnDisable()
        {
            visibilityTween?.Kill();
            visibilityTween = null;
        }

        public virtual Tween Show(bool instant = false, float duration = -1f)
        {
            gameObject.SetActive(true);
            SetInteractable(true);
            return FadeTo(1f, true, instant, duration);
        }

        public virtual Tween Hide(bool instant = false, float duration = -1f)
        {
            SetInteractable(false);
            return FadeTo(0f, false, instant, duration);
        }

        public void ShowInstant()
        {
            Show(instant: true);
        }

        public void HideInstant()
        {
            Hide(instant: true);
        }

        public void SetInteractable(bool interactable)
        {
            CanvasGroup.interactable = interactable;
            CanvasGroup.blocksRaycasts = interactable;
        }

        public void MoveToLayer(UIRoot2D root = null)
        {
            root ??= UIRoot2D.GetOrCreate(GetComponentInParent<Canvas>());
            RectTransform targetLayer = root != null ? root.GetLayer(layer) : null;
            if (targetLayer != null)
            {
                transform.SetParent(targetLayer, false);
            }
        }

        private Tween FadeTo(float alpha, bool visible, bool instant, float duration)
        {
            visibilityTween?.Kill();
            CanvasGroup.alpha = instant ? alpha : CanvasGroup.alpha;
            IsVisible = visible;

            if (instant || !Application.isPlaying)
            {
                CanvasGroup.alpha = alpha;
                gameObject.SetActive(visible);
                return null;
            }

            float fadeDuration = duration >= 0f ? duration : defaultFadeDuration;
            visibilityTween = DOTween
                .To(() => CanvasGroup.alpha, value => CanvasGroup.alpha = value, alpha, fadeDuration)
                .SetEase(visible ? Ease.OutCubic : Ease.InCubic)
                .OnComplete(() =>
                {
                    if (!visible)
                    {
                        gameObject.SetActive(false);
                    }
                })
                .OnKill(() => visibilityTween = null);
            return visibilityTween;
        }

        private CanvasGroup ResolveCanvasGroup()
        {
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
                if (canvasGroup == null)
                {
                    canvasGroup = gameObject.AddComponent<CanvasGroup>();
                }
            }

            return canvasGroup;
        }
    }
}
