using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UIStationDockController2D : MonoBehaviour
    {
        [Header("Prefabs")]
        [SerializeField] private GameObject stationButtonPrefab;
        [SerializeField] private GameObject stationPanelPrefab;
        [SerializeField] private Sprite stationCloseIcon;
        [SerializeField] private string stationOpenLabel = "驻地";
        [SerializeField] private string stationCloseLabel = "退出";

        [Header("Panel Animation")]
        [SerializeField, Min(0.01f)] private float panelOpenDuration = 0.24f;
        [SerializeField, Min(0.01f)] private float panelCloseDuration = 0.2f;
        [SerializeField, Min(0f)] private float panelClosedYOffset = 540f;
        [SerializeField] private Ease panelOpenEase = Ease.OutCubic;
        [SerializeField] private Ease panelCloseEase = Ease.InCubic;

        private RectTransform host;
        private GameObject stationButtonObject;
        private GameObject stationPanelObject;
        private UIStationBtn2D stationButton;
        private Button fallbackButton;
        private RectTransform stationPanelRect;
        private CanvasGroup stationPanelCanvasGroup;
        private Tween panelTween;
        private Vector2 panelOpenPosition;
        private Vector2 panelClosedPosition;
        private UnityAction openChanged;

        public bool IsAvailable { get; private set; }
        public bool IsOpen { get; private set; }

        private void OnDestroy()
        {
            panelTween?.Kill();
            if (fallbackButton != null)
            {
                fallbackButton.onClick.RemoveListener(HandleStationButtonClicked);
            }
        }

        public void Configure(
            GameObject buttonPrefab,
            GameObject panelPrefab,
            Sprite closeIcon,
            string openLabel,
            string closeLabel,
            RectTransform parent,
            UnityAction onOpenChanged)
        {
            stationButtonPrefab = buttonPrefab;
            stationPanelPrefab = panelPrefab;
            stationCloseIcon = closeIcon;
            stationOpenLabel = openLabel;
            stationCloseLabel = closeLabel;
            host = parent;
            openChanged = onOpenChanged;
        }

        public void ShowButton(bool instant)
        {
            IsAvailable = true;
            EnsureButton();
            if (stationButton != null)
            {
                stationButton.SetOpenState(false);
                stationButton.Show(instant);
            }
            else if (fallbackButton != null)
            {
                fallbackButton.gameObject.SetActive(true);
                fallbackButton.interactable = true;
            }
        }

        public void HideAll(bool instant, bool destroyInstances)
        {
            ClosePanel(instant);
            IsAvailable = false;

            if (stationButton != null)
            {
                stationButton.Hide(instant);
            }
            else if (fallbackButton != null)
            {
                fallbackButton.interactable = false;
                fallbackButton.gameObject.SetActive(false);
            }

            if (destroyInstances)
            {
                DestroyInstances();
            }

            openChanged?.Invoke();
        }

        public void SetRootVisible(bool visible)
        {
            CanvasGroup buttonGroup = stationButton != null ? stationButton.GetComponent<CanvasGroup>() : null;
            if (buttonGroup != null)
            {
                UITransitionUtility2D.SetCanvasGroupVisible(buttonGroup, visible && IsAvailable);
            }
            else if (fallbackButton != null)
            {
                fallbackButton.gameObject.SetActive(visible && IsAvailable);
                fallbackButton.interactable = visible && IsAvailable;
            }
        }

        public void ClosePanel(bool instant)
        {
            if (stationPanelRect == null)
            {
                IsOpen = false;
                SetButtonOpenState(false);
                openChanged?.Invoke();
                return;
            }

            panelTween?.Kill();
            if (instant)
            {
                SetPanelClosedState();
            }
            else
            {
                panelTween = DOTween.Sequence()
                    .Join(DOTween.To(
                            () => stationPanelRect.anchoredPosition,
                            value => stationPanelRect.anchoredPosition = value,
                            panelClosedPosition,
                            panelCloseDuration)
                        .SetEase(panelCloseEase))
                    .Join(DOTween.To(GetPanelAlpha, SetPanelAlpha, 0f, panelCloseDuration))
                    .OnComplete(SetPanelClosedState)
                    .OnKill(() => panelTween = null);
            }

            IsOpen = false;
            SetButtonOpenState(false);
            openChanged?.Invoke();
        }

        private void TogglePanel()
        {
            if (!IsAvailable)
            {
                return;
            }

            if (IsOpen)
            {
                ClosePanel(instant: false);
            }
            else
            {
                OpenPanel();
            }
        }

        private void OpenPanel()
        {
            if (!IsAvailable)
            {
                return;
            }

            EnsureButton();
            EnsurePanel();
            if (stationPanelRect == null)
            {
                return;
            }

            panelTween?.Kill();
            stationPanelRect.gameObject.SetActive(true);
            stationPanelRect.SetAsLastSibling();
            stationButton?.transform.SetAsLastSibling();
            fallbackButton?.transform.SetAsLastSibling();

            if (stationPanelCanvasGroup != null)
            {
                stationPanelCanvasGroup.alpha = 0f;
                stationPanelCanvasGroup.interactable = true;
                stationPanelCanvasGroup.blocksRaycasts = true;
            }

            stationPanelRect.anchoredPosition = panelClosedPosition;
            panelTween = DOTween.Sequence()
                .Join(DOTween.To(
                        () => stationPanelRect.anchoredPosition,
                        value => stationPanelRect.anchoredPosition = value,
                        panelOpenPosition,
                        panelOpenDuration)
                    .SetEase(panelOpenEase))
                .Join(DOTween.To(GetPanelAlpha, SetPanelAlpha, 1f, panelOpenDuration))
                .OnComplete(SetPanelOpenState)
                .OnKill(() => panelTween = null);

            IsOpen = true;
            SetButtonOpenState(true);
            openChanged?.Invoke();
        }

        private void EnsureButton()
        {
            if (stationButton != null || fallbackButton != null || stationButtonPrefab == null || host == null)
            {
                return;
            }

            GameObject buttonObject = Instantiate(stationButtonPrefab, host);
            buttonObject.name = "UIStationBtn_Runtime";
            stationButtonObject = buttonObject;
            stationButton = buttonObject.GetComponent<UIStationBtn2D>() ?? buttonObject.GetComponentInChildren<UIStationBtn2D>(true);
            fallbackButton = buttonObject.GetComponent<Button>() ?? buttonObject.GetComponentInChildren<Button>(true);

            if (stationButton != null)
            {
                stationButton.Configure(stationOpenLabel, stationCloseLabel, stationCloseIcon);
                stationButton.SetClickAction(HandleStationButtonClicked);
                stationButton.SetOpenState(false);
                stationButton.Hide(true);
            }
            else if (fallbackButton != null)
            {
                fallbackButton.onClick.RemoveListener(HandleStationButtonClicked);
                fallbackButton.onClick.AddListener(HandleStationButtonClicked);
                fallbackButton.gameObject.SetActive(false);
            }
        }

        private void EnsurePanel()
        {
            if (stationPanelRect != null || stationPanelPrefab == null || host == null)
            {
                return;
            }

            GameObject panelObject = Instantiate(stationPanelPrefab, host);
            panelObject.name = "UIStationPanel_Runtime";
            stationPanelObject = panelObject;
            stationPanelRect = panelObject.transform as RectTransform;
            if (stationPanelRect == null)
            {
                Destroy(panelObject);
                return;
            }

            stationPanelCanvasGroup = panelObject.GetComponent<CanvasGroup>();
            if (stationPanelCanvasGroup == null)
            {
                stationPanelCanvasGroup = panelObject.AddComponent<CanvasGroup>();
            }

            panelOpenPosition = stationPanelRect.anchoredPosition;
            panelClosedPosition = panelOpenPosition + Vector2.up * panelClosedYOffset;
            SetPanelClosedState();
            panelObject.transform.SetAsLastSibling();
        }

        private void DestroyInstances()
        {
            panelTween?.Kill();

            if (fallbackButton != null)
            {
                fallbackButton.onClick.RemoveListener(HandleStationButtonClicked);
            }

            if (stationButtonObject != null)
            {
                Destroy(stationButtonObject);
            }
            else if (fallbackButton != null)
            {
                Destroy(fallbackButton.gameObject);
            }

            if (stationPanelObject != null)
            {
                Destroy(stationPanelObject);
            }

            stationButtonObject = null;
            stationPanelObject = null;
            stationButton = null;
            fallbackButton = null;
            stationPanelRect = null;
            stationPanelCanvasGroup = null;
            IsOpen = false;
        }

        private void HandleStationButtonClicked()
        {
            RuntimeAudioSystem2D.PlayUiClick();
            TogglePanel();
        }

        private void SetButtonOpenState(bool open)
        {
            if (stationButton != null)
            {
                stationButton.SetOpenState(open);
            }
        }

        private void SetPanelOpenState()
        {
            if (stationPanelCanvasGroup != null)
            {
                stationPanelCanvasGroup.alpha = 1f;
                stationPanelCanvasGroup.interactable = true;
                stationPanelCanvasGroup.blocksRaycasts = true;
            }

            if (stationPanelRect != null)
            {
                stationPanelRect.anchoredPosition = panelOpenPosition;
            }
        }

        private void SetPanelClosedState()
        {
            if (stationPanelRect != null)
            {
                stationPanelRect.anchoredPosition = panelClosedPosition;
                stationPanelRect.gameObject.SetActive(false);
            }

            if (stationPanelCanvasGroup != null)
            {
                stationPanelCanvasGroup.alpha = 0f;
                stationPanelCanvasGroup.interactable = false;
                stationPanelCanvasGroup.blocksRaycasts = false;
            }
        }

        private float GetPanelAlpha()
        {
            return stationPanelCanvasGroup != null ? stationPanelCanvasGroup.alpha : 0f;
        }

        private void SetPanelAlpha(float value)
        {
            if (stationPanelCanvasGroup != null)
            {
                stationPanelCanvasGroup.alpha = value;
            }
        }
    }
}
