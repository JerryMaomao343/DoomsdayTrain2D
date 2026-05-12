using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UIStationBtn2D : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Button button;
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text labelText;
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("Labels")]
        [SerializeField] private string openLabel = "驻地";
        [SerializeField] private string closeLabel = "退出";
        [SerializeField] private Sprite homeIcon;
        [SerializeField] private Sprite closeIcon;

        [Header("Animation")]
        [SerializeField, Min(0.01f)] private float showDuration = 0.22f;
        [SerializeField, Min(0.01f)] private float hideDuration = 0.16f;
        [SerializeField, Min(0f)] private float hiddenYOffset = 72f;
        [SerializeField] private Ease showEase = Ease.OutCubic;
        [SerializeField] private Ease hideEase = Ease.InCubic;
        [SerializeField, Min(1f)] private float clickBounceScale = 1.08f;
        [SerializeField, Min(0.01f)] private float clickBounceUpDuration = 0.08f;
        [SerializeField, Min(0.01f)] private float clickBounceDownDuration = 0.12f;

        private RectTransform rectTransform;
        private Tween tween;
        private Tween clickTween;
        private UnityAction clickAction;
        private Vector2 openAnchoredPosition;
        private Vector2 hiddenAnchoredPosition;
        private bool positionCached;
        private Sprite defaultIcon;

        private void Reset()
        {
            AutoBind();
            CachePositions();
            CollapseInstant();
        }

        private void Awake()
        {
            AutoBind();
            CachePositions();
            CollapseInstant();
        }

        private void OnValidate()
        {
            AutoBind();
        }

        private void OnDestroy()
        {
            tween?.Kill();
            clickTween?.Kill();
            UnbindClick();
        }

        public void Configure(string openLabelText, string closeLabelText, Sprite closeSprite)
        {
            openLabel = openLabelText;
            closeLabel = closeLabelText;
            if (closeSprite != null)
            {
                closeIcon = closeSprite;
            }

            SetOpenState(false);
        }

        public void SetClickAction(UnityAction action)
        {
            UnbindClick();
            clickAction = action;
            if (button != null)
            {
                button.onClick.AddListener(HandleButtonClicked);
            }
        }

        public void SetOpenState(bool open)
        {
            AutoBind();
            if (iconImage != null)
            {
                Sprite sprite = open && closeIcon != null ? closeIcon : homeIcon != null ? homeIcon : defaultIcon;
                if (sprite != null)
                {
                    iconImage.sprite = sprite;
                }
            }

            if (labelText != null)
            {
                labelText.text = open ? closeLabel : openLabel;
            }
        }

        public void Show(bool instant)
        {
            AutoBind();
            CachePositions();
            tween?.Kill();
            gameObject.SetActive(true);
            if (button != null)
            {
                button.interactable = true;
            }

            if (canvasGroup != null)
            {
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }

            if (rectTransform != null)
            {
                rectTransform.anchoredPosition = hiddenAnchoredPosition;
            }

            if (instant)
            {
                SetShownState();
                return;
            }

            tween = DOTween.Sequence()
                .Join(DOTween.To(GetAlpha, SetAlpha, 1f, showDuration))
                .Join(DOTween.To(GetPosition, SetPosition, openAnchoredPosition, showDuration).SetEase(showEase))
                .OnComplete(SetShownState)
                .OnKill(() => tween = null);
        }

        public void Hide(bool instant)
        {
            AutoBind();
            CachePositions();
            tween?.Kill();
            if (instant)
            {
                SetHiddenState();
                return;
            }

            tween = DOTween.Sequence()
                .Join(DOTween.To(GetAlpha, SetAlpha, 0f, hideDuration))
                .Join(DOTween.To(GetPosition, SetPosition, hiddenAnchoredPosition, hideDuration).SetEase(hideEase))
                .OnComplete(SetHiddenState)
                .OnKill(() => tween = null);
        }

        private float GetAlpha()
        {
            return canvasGroup != null ? canvasGroup.alpha : 1f;
        }

        private void SetAlpha(float value)
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = value;
            }
        }

        private Vector2 GetPosition()
        {
            return rectTransform != null ? rectTransform.anchoredPosition : openAnchoredPosition;
        }

        private void SetPosition(Vector2 value)
        {
            if (rectTransform != null)
            {
                rectTransform.anchoredPosition = value;
            }
        }

        private void SetShownState()
        {
            SetAlpha(1f);
            if (canvasGroup != null)
            {
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }

            if (button != null)
            {
                button.interactable = true;
            }

            SetPosition(openAnchoredPosition);
        }

        private void SetHiddenState()
        {
            SetAlpha(0f);
            if (canvasGroup != null)
            {
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }

            if (button != null)
            {
                button.interactable = false;
            }

            SetPosition(hiddenAnchoredPosition);
            gameObject.SetActive(false);
        }

        private void CollapseInstant()
        {
            if (Application.isPlaying)
            {
                SetHiddenState();
            }
        }

        private void CachePositions()
        {
            if (positionCached || rectTransform == null)
            {
                return;
            }

            openAnchoredPosition = rectTransform.anchoredPosition;
            hiddenAnchoredPosition = openAnchoredPosition + Vector2.down * hiddenYOffset;
            positionCached = true;
        }

        private void AutoBind()
        {
            rectTransform ??= transform as RectTransform;
            button ??= GetComponent<Button>() ?? GetComponentInChildren<Button>(true);
            iconImage ??= transform.Find("Icon")?.GetComponent<Image>();
            labelText ??= transform.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            canvasGroup ??= GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            if (iconImage != null && defaultIcon == null)
            {
                defaultIcon = iconImage.sprite;
            }

            if (homeIcon == null)
            {
                homeIcon = defaultIcon;
            }
        }

        private void UnbindClick()
        {
            if (button != null)
            {
                button.onClick.RemoveListener(HandleButtonClicked);
            }

            clickAction = null;
        }

        private void HandleButtonClicked()
        {
            if (rectTransform == null)
            {
                clickAction?.Invoke();
                return;
            }

            clickTween?.Kill();
            rectTransform.localScale = Vector3.one;
            clickTween = DOTween.Sequence()
                .Append(rectTransform.DOScale(clickBounceScale, clickBounceUpDuration).SetEase(Ease.OutBack))
                .Append(rectTransform.DOScale(1f, clickBounceDownDuration).SetEase(Ease.OutCubic))
                .OnComplete(() => clickAction?.Invoke())
                .OnKill(() => clickTween = null);
        }
    }
}
