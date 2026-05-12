using DG.Tweening;
using TMPro;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UIInformationBanner2D : MonoBehaviour
    {
        [SerializeField] private TMP_Text messageText;
        [SerializeField, Min(0.01f)] private float openDuration = 0.22f;
        [SerializeField, Min(0.01f)] private float closeDuration = 0.18f;
        [SerializeField, Min(0f)] private float defaultVisibleDuration = 2f;
        [SerializeField] private Ease openEase = Ease.OutCubic;
        [SerializeField] private Ease closeEase = Ease.InCubic;

        private RectTransform rectTransform;
        private Sequence sequence;

        private void Reset()
        {
            AutoBind();
            CollapseInstant();
        }

        private void Awake()
        {
            AutoBind();
            CollapseInstant();
        }

        private void OnValidate()
        {
            AutoBind();
        }

        private void OnDestroy()
        {
            sequence?.Kill();
        }

        public void ShowMessage(string message, float visibleDuration = -1f)
        {
            AutoBind();
            if (messageText != null)
            {
                messageText.text = message;
            }

            sequence?.Kill();
            gameObject.SetActive(true);
            SetScaleY(0f);

            float waitDuration = visibleDuration >= 0f ? visibleDuration : defaultVisibleDuration;
            sequence = DOTween.Sequence()
                .Append(DOTween.To(GetScaleY, SetScaleY, 1f, openDuration).SetEase(openEase))
                .AppendInterval(waitDuration)
                .Append(DOTween.To(GetScaleY, SetScaleY, 0f, closeDuration).SetEase(closeEase))
                .OnComplete(() => gameObject.SetActive(false))
                .OnKill(() => sequence = null);
        }

        private void AutoBind()
        {
            rectTransform ??= transform as RectTransform;
            messageText ??= GetComponentInChildren<TMP_Text>(true);
            if (rectTransform != null)
            {
                rectTransform.pivot = new Vector2(rectTransform.pivot.x, 0.5f);
            }
        }

        private void CollapseInstant()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            SetScaleY(0f);
            gameObject.SetActive(false);
        }

        private float GetScaleY()
        {
            return rectTransform != null ? rectTransform.localScale.y : 0f;
        }

        private void SetScaleY(float value)
        {
            if (rectTransform == null)
            {
                return;
            }

            Vector3 scale = rectTransform.localScale;
            scale.y = value;
            rectTransform.localScale = scale;
        }
    }
}
