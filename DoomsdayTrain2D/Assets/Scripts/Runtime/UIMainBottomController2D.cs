using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UIMainBottomController2D : MonoBehaviour
    {
        [Header("Layout")]
        [SerializeField] private Vector2 pilotPanelOffset = Vector2.zero;

        [Header("Animation")]
        [SerializeField, Min(0.01f)] private float panelOpenDuration = 0.22f;
        [SerializeField, Min(0.01f)] private float panelCloseDuration = 0.16f;
        [SerializeField, Min(0.01f)] private float mapFadeDuration = 0.18f;
        [SerializeField, Min(1f)] private float buttonBounceScale = 1.12f;
        [SerializeField, Min(0.01f)] private float buttonBounceUpDuration = 0.08f;
        [SerializeField, Min(0.01f)] private float buttonBounceDownDuration = 0.14f;

        private UIMainBottomView2D view;
        private Canvas ownerCanvas;
        private TrainRuntimeController2D trainController;
        private PilotListPanelView2D runtimePilotPanelView;
        private ExpandableButtonPanel2D runtimePilotExpandablePanel;
        private Tween pilotPanelTween;
        private Tween mapTween;
        private Tween pilotButtonTween;
        private Tween viewButtonTween;
        private bool pilotOpen;
        private bool mapOpen;
        private bool initialized;
        private bool subscribedToObservationState;

        private void Awake()
        {
            Initialize();
        }

        private void Start()
        {
            Initialize();
        }

        private void OnDestroy()
        {
            pilotPanelTween?.Kill();
            mapTween?.Kill();
            pilotButtonTween?.Kill();
            viewButtonTween?.Kill();
            UnsubscribeObservationState();
        }

        private void Initialize()
        {
            if (initialized)
            {
                return;
            }

            view = GetComponent<UIMainBottomView2D>();
            ownerCanvas = GetComponentInParent<Canvas>();
            trainController = FindObjectOfType<TrainRuntimeController2D>(true);

            PrepareView();
            BindButtons();
            SubscribeObservationState();
            RefreshViewButtonVisualState();

            initialized = true;
        }

        private void PrepareView()
        {
            if (view == null)
            {
                return;
            }

            SetCanvasGroupVisible(view.PilotButtonCanvasGroup, true);
            SetCanvasGroupVisible(view.ViewButtonCanvasGroup, true);

            if (view.PilotExpandablePanel != null && runtimePilotExpandablePanel != view.PilotExpandablePanel)
            {
                view.PilotExpandablePanel.gameObject.SetActive(false);
            }

            if (view.MapCanvasGroup != null)
            {
                view.MapCanvasGroup.alpha = 0f;
                view.MapCanvasGroup.interactable = false;
                view.MapCanvasGroup.blocksRaycasts = false;
            }

            if (view.MapPanelView != null)
            {
                view.MapPanelView.gameObject.SetActive(false);
                view.MapPanelView.SetLocationsInteractable(false);
            }

            if (view.BackdropButton != null)
            {
                view.BackdropButton.gameObject.SetActive(false);
            }
        }

        private void BindButtons()
        {
            if (view == null)
            {
                return;
            }

            RebindButton(view.PilotButton, HandlePilotButtonClicked);
            RebindButton(view.ViewButton, HandleViewButtonClicked);
            RebindButton(view.BackdropButton, HandleBackdropClicked);

            if (view.MapPanelView != null)
            {
                RebindButton(view.MapPanelView.CloseButton, HandleMapCloseClicked);
            }
        }

        private void SubscribeObservationState()
        {
            if (subscribedToObservationState || trainController == null)
            {
                return;
            }

            trainController.ObservationStateChanged += HandleObservationStateChanged;
            subscribedToObservationState = true;
        }

        private void UnsubscribeObservationState()
        {
            if (!subscribedToObservationState || trainController == null)
            {
                return;
            }

            trainController.ObservationStateChanged -= HandleObservationStateChanged;
            subscribedToObservationState = false;
        }

        private void HandleObservationStateChanged(bool _)
        {
            RefreshViewButtonVisualState();
        }

        private void HandlePilotButtonClicked()
        {
            PlayButtonBounce(view?.PilotButton, ref pilotButtonTween, TogglePilotPanel);
        }

        private void HandleViewButtonClicked()
        {
            PlayButtonBounce(view?.ViewButton, ref viewButtonTween, () =>
            {
                ClosePilotPanel(instant: true);
                CloseMapPanel(instant: true);
                trainController?.ToggleObservation();
                RefreshViewButtonVisualState();
            });
        }

        private void HandleBackdropClicked()
        {
            if (mapOpen)
            {
                CloseMapPanel(instant: false);
                return;
            }

            if (pilotOpen)
            {
                ClosePilotPanel(instant: false);
            }
        }

        private void HandleBrakeClicked()
        {
            trainController?.Brake();
        }

        private void HandleContinueClicked()
        {
            trainController?.Resume();
        }

        private void HandleMapClicked()
        {
            if (trainController == null || !trainController.IsMoving)
            {
                return;
            }

            ClosePilotPanel(instant: true);
            trainController.ExitObservation();
            OpenMapPanel();
        }

        private void HandleMapCloseClicked()
        {
            CloseMapPanel(instant: false);
        }

        private void TogglePilotPanel()
        {
            if (pilotOpen)
            {
                ClosePilotPanel(instant: false);
            }
            else
            {
                OpenPilotPanel();
            }
        }

        private void OpenPilotPanel()
        {
            EnsurePilotPanelInstance();
            if (runtimePilotExpandablePanel == null || view?.PilotButton == null)
            {
                return;
            }

            CloseMapPanel(instant: true);
            trainController?.ExitObservation();

            pilotPanelTween?.Kill();
            runtimePilotExpandablePanel.gameObject.SetActive(true);
            pilotPanelTween = runtimePilotExpandablePanel.OpenFrom(
                view.PilotButton.transform as RectTransform,
                ownerCanvas,
                pilotPanelOffset,
                panelOpenDuration,
                GetSourcePilotPanelWidth());

            SetCanvasGroupVisible(view.PilotButtonCanvasGroup, false);
            SetBackdropVisible(true);
            pilotOpen = true;
            RefreshViewButtonVisualState();
        }

        private void ClosePilotPanel(bool instant)
        {
            if (runtimePilotExpandablePanel == null)
            {
                pilotOpen = false;
                SetBackdropVisible(mapOpen);
                return;
            }

            pilotPanelTween?.Kill();
            pilotPanelTween = runtimePilotExpandablePanel.Close(instant, panelCloseDuration, () =>
            {
                SetCanvasGroupVisible(view.PilotButtonCanvasGroup, true);
                DestroyRuntimePilotPanel();
            });

            if (instant)
            {
                SetCanvasGroupVisible(view.PilotButtonCanvasGroup, true);
                DestroyRuntimePilotPanel();
            }

            pilotOpen = false;
            SetBackdropVisible(mapOpen);
        }

        private void OpenMapPanel()
        {
            if (view?.MapPanelView == null || view.MapCanvasGroup == null)
            {
                return;
            }

            mapTween?.Kill();
            view.MapPanelView.gameObject.SetActive(true);
            view.MapCanvasGroup.alpha = 0f;
            view.MapCanvasGroup.interactable = true;
            view.MapCanvasGroup.blocksRaycasts = true;
            SetRootButtonsVisible(false);
            SetBackdropVisible(true);

            mapTween = DOTween.To(
                    () => view.MapCanvasGroup.alpha,
                    value => view.MapCanvasGroup.alpha = value,
                    1f,
                    mapFadeDuration)
                .SetEase(Ease.OutCubic);

            mapOpen = true;
        }

        private void CloseMapPanel(bool instant)
        {
            if (view?.MapPanelView == null || view.MapCanvasGroup == null)
            {
                mapOpen = false;
                SetRootButtonsVisible(true);
                SetBackdropVisible(pilotOpen);
                return;
            }

            mapTween?.Kill();
            if (instant)
            {
                view.MapCanvasGroup.alpha = 0f;
                view.MapCanvasGroup.interactable = false;
                view.MapCanvasGroup.blocksRaycasts = false;
                view.MapPanelView.gameObject.SetActive(false);
                SetRootButtonsVisible(true);
                mapOpen = false;
                SetBackdropVisible(pilotOpen);
                return;
            }

            mapTween = DOTween.To(
                    () => view.MapCanvasGroup.alpha,
                    value => view.MapCanvasGroup.alpha = value,
                    0f,
                    mapFadeDuration)
                .SetEase(Ease.InCubic)
                .OnComplete(() =>
                {
                    if (view == null || view.MapCanvasGroup == null || view.MapPanelView == null)
                    {
                        return;
                    }

                    view.MapCanvasGroup.interactable = false;
                    view.MapCanvasGroup.blocksRaycasts = false;
                    view.MapPanelView.gameObject.SetActive(false);
                    SetRootButtonsVisible(true);
                    SetBackdropVisible(pilotOpen);
                });

            mapOpen = false;
        }

        private void RefreshViewButtonVisualState()
        {
            if (view == null)
            {
                return;
            }

            bool isObserving = trainController != null && trainController.IsObserving;
            if (view.ViewButtonIcon != null)
            {
                Sprite sprite = isObserving && view.OverviewViewIcon != null
                    ? view.OverviewViewIcon
                    : view.DefaultViewIcon;
                if (sprite != null)
                {
                    view.ViewButtonIcon.sprite = sprite;
                }
            }

            if (view.ViewButtonText != null)
            {
                view.ViewButtonText.text = isObserving ? view.OverviewLabel : view.ObserveLabel;
            }
        }

        private void EnsurePilotPanelInstance()
        {
            if (runtimePilotPanelView != null && runtimePilotExpandablePanel != null)
            {
                return;
            }

            PilotListPanelView2D sourcePanel = view != null && view.PilotPanelPrefab != null
                ? view.PilotPanelPrefab
                : view?.PilotPanelView;

            if (sourcePanel == null)
            {
                runtimePilotPanelView = null;
                runtimePilotExpandablePanel = null;
                return;
            }

            RectTransform host = view.PanelHost != null ? view.PanelHost : transform as RectTransform;
            runtimePilotPanelView = Instantiate(sourcePanel, host);
            runtimePilotPanelView.name = "UIPilotListPanel_Runtime";

            runtimePilotExpandablePanel = runtimePilotPanelView.GetComponent<ExpandableButtonPanel2D>();
            runtimePilotPanelView.gameObject.SetActive(false);
            if (view.PilotPanelView != null)
            {
                view.PilotPanelView.gameObject.SetActive(false);
            }

            RebindButton(runtimePilotPanelView.BrakeButton, HandleBrakeClicked);
            RebindButton(runtimePilotPanelView.ContinueButton, HandleContinueClicked);
            RebindButton(runtimePilotPanelView.MapButton, HandleMapClicked);
        }

        private void DestroyRuntimePilotPanel()
        {
            if (runtimePilotPanelView != null)
            {
                Destroy(runtimePilotPanelView.gameObject);
            }

            runtimePilotPanelView = null;
            runtimePilotExpandablePanel = null;
        }

        private float GetSourcePilotPanelWidth()
        {
            RectTransform sourceRect = null;
            if (view?.PilotPanelPrefab != null)
            {
                sourceRect = view.PilotPanelPrefab.transform as RectTransform;
            }
            else if (view?.PilotPanelView != null)
            {
                sourceRect = view.PilotPanelView.transform as RectTransform;
            }

            if (sourceRect == null)
            {
                return -1f;
            }

            return sourceRect.rect.width > 0f ? sourceRect.rect.width : sourceRect.sizeDelta.x;
        }

        private void SetRootButtonsVisible(bool visible)
        {
            if (view == null)
            {
                return;
            }

            SetCanvasGroupVisible(view.PilotButtonCanvasGroup, visible && !pilotOpen);
            SetCanvasGroupVisible(view.ViewButtonCanvasGroup, visible);
        }

        private void SetBackdropVisible(bool visible)
        {
            if (view?.BackdropButton == null)
            {
                return;
            }

            view.BackdropButton.gameObject.SetActive(visible);
            if (visible)
            {
                view.BackdropButton.transform.SetAsFirstSibling();
            }
        }

        private void PlayButtonBounce(Button button, ref Tween tween, UnityAction onPeak)
        {
            if (button == null)
            {
                onPeak?.Invoke();
                return;
            }

            RectTransform rectTransform = button.transform as RectTransform;
            if (rectTransform == null)
            {
                onPeak?.Invoke();
                return;
            }

            tween?.Kill();
            rectTransform.localScale = Vector3.one;
            tween = DOTween.Sequence()
                .Append(rectTransform.DOScale(buttonBounceScale, buttonBounceUpDuration).SetEase(Ease.OutBack))
                .AppendCallback(() => onPeak?.Invoke())
                .Append(rectTransform.DOScale(1f, buttonBounceDownDuration).SetEase(Ease.OutCubic));
        }

        private static void SetCanvasGroupVisible(CanvasGroup canvasGroup, bool visible)
        {
            if (canvasGroup == null)
            {
                return;
            }

            canvasGroup.alpha = visible ? 1f : 0f;
            canvasGroup.interactable = visible;
            canvasGroup.blocksRaycasts = visible;
        }

        private static void RebindButton(Button button, UnityAction action)
        {
            if (button == null || action == null)
            {
                return;
            }

            button.onClick.RemoveListener(action);
            button.onClick.AddListener(action);
        }
    }
}
