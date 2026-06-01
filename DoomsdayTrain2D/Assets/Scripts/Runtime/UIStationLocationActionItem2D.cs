using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UIStationLocationActionItem2D : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Button button;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image accentImage;
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text subtitleText;

        [Header("Animation")]
        [SerializeField, Min(1f)] private float clickScale = 1.04f;
        [SerializeField, Min(0.01f)] private float clickDuration = 0.16f;
        [SerializeField, Min(0f)] private float introOffsetY = 18f;

        private RectTransform rectTransform;
        private Tween clickTween;
        private Vector2 shownPosition;
        private bool positionCached;

        public string ActionId { get; private set; } = string.Empty;
        public RectTransform RectTransform => rectTransform != null ? rectTransform : rectTransform = transform as RectTransform;
        public CanvasGroup CanvasGroup => canvasGroup;

        private void Reset()
        {
            AutoBind();
        }

        private void Awake()
        {
            AutoBind();
            CachePosition();
        }

        private void OnValidate()
        {
            AutoBind();
        }

        private void OnDestroy()
        {
            clickTween?.Kill();
            if (button != null)
            {
                button.onClick.RemoveAllListeners();
            }
        }

        public void Apply(
            StationLocationPanelDefinition2D.ActionDefinition definition,
            Color primaryColor,
            Color secondaryColor,
            UnityAction onClick)
        {
            AutoBind();
            CachePosition();

            ActionId = definition.ActionId;
            if (titleText != null)
            {
                titleText.text = definition.Title;
                titleText.color = primaryColor;
            }

            if (subtitleText != null)
            {
                bool hasSubtitle = !string.IsNullOrWhiteSpace(definition.Subtitle);
                subtitleText.text = definition.Subtitle;
                subtitleText.color = secondaryColor;
                subtitleText.gameObject.SetActive(hasSubtitle);
            }

            if (iconImage != null)
            {
                iconImage.sprite = definition.Icon;
                iconImage.enabled = definition.Icon != null;
                iconImage.color = primaryColor;
            }

            if (accentImage != null)
            {
                accentImage.color = primaryColor;
            }

            if (backgroundImage != null)
            {
                backgroundImage.color = Color.white;
            }

            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                if (onClick != null)
                {
                    button.onClick.AddListener(onClick);
                }
            }
        }

        public Tween PlayIntro(float delay, float duration)
        {
            AutoBind();
            CachePosition();

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }

            if (RectTransform != null)
            {
                RectTransform.anchoredPosition = shownPosition + Vector2.down * introOffsetY;
                RectTransform.localScale = Vector3.one * 0.96f;
            }

            Sequence sequence = DOTween.Sequence();
            if (delay > 0f)
            {
                sequence.AppendInterval(delay);
            }

            if (canvasGroup != null)
            {
                sequence.Join(DOTween.To(() => canvasGroup.alpha, value => canvasGroup.alpha = value, 1f, duration));
            }

            if (RectTransform != null)
            {
                sequence.Join(DOTween.To(
                        () => RectTransform.anchoredPosition,
                        value => RectTransform.anchoredPosition = value,
                        shownPosition,
                        duration)
                    .SetEase(Ease.OutCubic));
                sequence.Join(RectTransform.DOScale(1f, duration).SetEase(Ease.OutBack));
            }

            return sequence;
        }

        public void PlayClick(UnityAction onComplete)
        {
            AutoBind();
            if (RectTransform == null)
            {
                onComplete?.Invoke();
                return;
            }

            clickTween?.Kill();
            clickTween = DOTween.Sequence()
                .Append(RectTransform.DOScale(clickScale, clickDuration * 0.45f).SetEase(Ease.OutBack))
                .Append(RectTransform.DOScale(1f, clickDuration * 0.55f).SetEase(Ease.OutCubic))
                .OnComplete(() => onComplete?.Invoke())
                .OnKill(() => clickTween = null);
        }

        public void ResetVisualState()
        {
            AutoBind();
            CachePosition();

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }

            if (RectTransform != null)
            {
                RectTransform.anchoredPosition = shownPosition;
                RectTransform.localScale = Vector3.one;
            }
        }

        private void AutoBind()
        {
            rectTransform ??= transform as RectTransform;
            button ??= GetComponent<Button>() ?? GetComponentInChildren<Button>(true);
            canvasGroup ??= GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            backgroundImage ??= GetComponent<Image>();
            accentImage ??= transform.Find("Accent")?.GetComponent<Image>();
            iconImage ??= transform.Find("Icon")?.GetComponent<Image>();
            titleText ??= transform.Find("Title")?.GetComponent<TMP_Text>();
            subtitleText ??= transform.Find("Subtitle")?.GetComponent<TMP_Text>();
        }

        private void CachePosition()
        {
            if (positionCached || RectTransform == null)
            {
                return;
            }

            shownPosition = RectTransform.anchoredPosition;
            positionCached = true;
        }
    }
}
