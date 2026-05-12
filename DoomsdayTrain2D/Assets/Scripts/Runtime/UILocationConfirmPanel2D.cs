using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UILocationConfirmPanel2D : MonoBehaviour
    {
        [SerializeField] private TMP_Text fromText;
        [SerializeField] private TMP_Text toText;
        [SerializeField] private TMP_Text timeText;
        [SerializeField] private Button confirmBtn;
        [SerializeField] private Button cancelBtn;
        [SerializeField, Min(1f)] private float buttonBounceScale = 1.08f;
        [SerializeField, Min(0.01f)] private float buttonBounceUpDuration = 0.08f;
        [SerializeField, Min(0.01f)] private float buttonBounceDownDuration = 0.12f;

        private UnityAction confirmAction;
        private Tween confirmTween;
        private Tween cancelTween;

        private void Reset()
        {
            AutoBind();
        }

        private void Awake()
        {
            AutoBind();
            gameObject.SetActive(false);
        }

        private void OnValidate()
        {
            AutoBind();
        }

        private void OnDestroy()
        {
            confirmTween?.Kill();
            cancelTween?.Kill();
            UnbindButtons();
        }

        public void Show(string fromName, string toName, string timeLabel, UnityAction onConfirm)
        {
            AutoBind();
            confirmAction = onConfirm;

            if (fromText != null)
            {
                fromText.text = fromName;
            }

            if (toText != null)
            {
                toText.text = toName;
            }

            if (timeText != null)
            {
                timeText.text = timeLabel;
            }

            BindButtons();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        public void Hide()
        {
            UnbindButtons();
            confirmAction = null;
            gameObject.SetActive(false);
        }

        private void BindButtons()
        {
            if (confirmBtn != null)
            {
                confirmBtn.onClick.RemoveListener(HandleConfirmClicked);
                confirmBtn.onClick.AddListener(HandleConfirmClicked);
            }

            if (cancelBtn != null)
            {
                cancelBtn.onClick.RemoveListener(HandleCancelClicked);
                cancelBtn.onClick.AddListener(HandleCancelClicked);
            }
        }

        private void UnbindButtons()
        {
            if (confirmBtn != null)
            {
                confirmBtn.onClick.RemoveListener(HandleConfirmClicked);
            }

            if (cancelBtn != null)
            {
                cancelBtn.onClick.RemoveListener(HandleCancelClicked);
            }
        }

        private void HandleConfirmClicked()
        {
            confirmTween = PlayButtonBounce(confirmBtn, confirmTween, () =>
            {
                UnityAction callback = confirmAction;
                Hide();
                callback?.Invoke();
            });
        }

        private void HandleCancelClicked()
        {
            cancelTween = PlayButtonBounce(cancelBtn, cancelTween, Hide);
        }

        private void AutoBind()
        {
            fromText ??= transform.Find("FromText")?.GetComponent<TMP_Text>();
            toText ??= transform.Find("ToText")?.GetComponent<TMP_Text>();
            timeText ??= transform.Find("TimeText")?.GetComponent<TMP_Text>();
            confirmBtn ??= transform.Find("ConfirmBtn")?.GetComponent<Button>();
            cancelBtn ??= transform.Find("CancelBtn")?.GetComponent<Button>();
        }

        private Tween PlayButtonBounce(Button button, Tween tween, UnityAction onComplete)
        {
            if (button == null)
            {
                onComplete?.Invoke();
                return null;
            }

            RectTransform buttonRect = button.transform as RectTransform;
            if (buttonRect == null)
            {
                onComplete?.Invoke();
                return null;
            }

            tween?.Kill();
            buttonRect.localScale = Vector3.one;
            return DOTween.Sequence()
                .Append(buttonRect.DOScale(buttonBounceScale, buttonBounceUpDuration).SetEase(Ease.OutBack))
                .Append(buttonRect.DOScale(1f, buttonBounceDownDuration).SetEase(Ease.OutCubic))
                .OnComplete(() => onComplete?.Invoke());
        }
    }
}
