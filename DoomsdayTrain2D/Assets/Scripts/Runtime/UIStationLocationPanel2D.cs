using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UIStationLocationPanel2D : MonoBehaviour
    {
        public event Action<string, WorldMapLocationDefinition2D> ActionSelected;
        public event Action<bool> VisibilityChanged;

        [Header("References")]
        [SerializeField] private CanvasGroup rootCanvasGroup;
        [SerializeField] private RectTransform panelRoot;
        [SerializeField] private Button backdropButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image headerDecorationImage;
        [SerializeField] private Image headerIconImage;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text subtitleText;
        [SerializeField] private RectTransform actionListRoot;
        [SerializeField] private UIStationLocationActionItem2D actionItemPrefab;

        [Header("Animation")]
        [SerializeField, Min(0.01f)] private float showDuration = 0.2f;
        [SerializeField, Min(0.01f)] private float hideDuration = 0.16f;
        [SerializeField, Min(0f)] private float showOffsetY = 26f;
        [SerializeField, Min(1f)] private float hiddenScale = 0.96f;
        [SerializeField, Min(0f)] private float itemStagger = 0.04f;
        [SerializeField, Min(0.01f)] private float itemIntroDuration = 0.18f;
        [SerializeField] private Ease showEase = Ease.OutCubic;
        [SerializeField] private Ease hideEase = Ease.InCubic;

        private readonly List<UIStationLocationActionItem2D> actionItems = new();
        private Sequence visibilitySequence;
        private WorldMapLocationDefinition2D currentLocation;
        private bool isOpen;
        private Vector2 panelShownPosition;
        private bool panelPositionCached;

        public bool IsOpen => isOpen;

        private void Reset()
        {
            AutoBind();
        }

        private void Awake()
        {
            AutoBind();
            CachePanelPosition();
            SetHiddenImmediate();
        }

        private void OnValidate()
        {
            AutoBind();
        }

        private void OnDestroy()
        {
            visibilitySequence?.Kill();
            UnbindButtons();
        }

        public void Show(WorldMapLocationDefinition2D location, StationLocationPanelDefinition2D definition)
        {
            AutoBind();
            CachePanelPosition();

            if (location == null || definition == null || definition.StationType == StationType2D.None)
            {
                Hide();
                return;
            }

            currentLocation = location;
            ApplyTheme(location, definition);
            RebuildActions(definition);

            visibilitySequence?.Kill();
            gameObject.SetActive(true);
            if (rootCanvasGroup != null)
            {
                rootCanvasGroup.alpha = 0f;
                rootCanvasGroup.interactable = true;
                rootCanvasGroup.blocksRaycasts = true;
            }

            if (panelRoot != null)
            {
                panelRoot.anchoredPosition = panelShownPosition + Vector2.down * showOffsetY;
                panelRoot.localScale = Vector3.one * hiddenScale;
            }

            ResetActionItemsForIntro();

            visibilitySequence = DOTween.Sequence();
            if (rootCanvasGroup != null)
            {
                visibilitySequence.Join(DOTween.To(() => rootCanvasGroup.alpha, value => rootCanvasGroup.alpha = value, 1f, showDuration));
            }

            if (panelRoot != null)
            {
                visibilitySequence.Join(DOTween.To(
                        () => panelRoot.anchoredPosition,
                        value => panelRoot.anchoredPosition = value,
                        panelShownPosition,
                        showDuration)
                    .SetEase(showEase));
                visibilitySequence.Join(panelRoot.DOScale(1f, showDuration).SetEase(Ease.OutBack));
            }

            visibilitySequence
                .AppendCallback(PlayActionItemIntro)
                .OnComplete(() =>
                {
                    isOpen = true;
                    VisibilityChanged?.Invoke(true);
                })
                .OnKill(() => visibilitySequence = null);

            BindButtons();
            transform.SetAsLastSibling();
        }

        public void Hide()
        {
            if (rootCanvasGroup == null || panelRoot == null)
            {
                SetHiddenImmediate();
                return;
            }

            visibilitySequence?.Kill();
            if (!gameObject.activeSelf)
            {
                SetHiddenImmediate();
                return;
            }

            rootCanvasGroup.interactable = false;
            rootCanvasGroup.blocksRaycasts = false;
            visibilitySequence = DOTween.Sequence()
                .Join(DOTween.To(() => rootCanvasGroup.alpha, value => rootCanvasGroup.alpha = value, 0f, hideDuration))
                .Join(DOTween.To(
                        () => panelRoot.anchoredPosition,
                        value => panelRoot.anchoredPosition = value,
                        panelShownPosition + Vector2.down * showOffsetY,
                        hideDuration)
                    .SetEase(hideEase))
                .Join(panelRoot.DOScale(hiddenScale, hideDuration).SetEase(hideEase))
                .OnComplete(SetHiddenImmediate)
                .OnKill(() => visibilitySequence = null);
        }

        public void HideImmediate()
        {
            visibilitySequence?.Kill();
            SetHiddenImmediate();
        }

        private void ApplyTheme(WorldMapLocationDefinition2D location, StationLocationPanelDefinition2D definition)
        {
            if (titleText != null)
            {
                titleText.text = string.IsNullOrWhiteSpace(location.StationTitleOverride)
                    ? location.DisplayName
                    : location.StationTitleOverride;
                titleText.color = definition.PrimaryColor;
            }

            if (subtitleText != null)
            {
                subtitleText.text = location.StationSubtitle;
                subtitleText.gameObject.SetActive(!string.IsNullOrWhiteSpace(location.StationSubtitle));
                subtitleText.color = definition.SecondaryColor;
            }

            if (backgroundImage != null && definition.BackgroundSprite != null)
            {
                backgroundImage.sprite = definition.BackgroundSprite;
            }

            if (headerDecorationImage != null)
            {
                headerDecorationImage.sprite = definition.HeaderDecorationSprite;
                headerDecorationImage.enabled = definition.HeaderDecorationSprite != null;
                headerDecorationImage.color = definition.PrimaryColor;
            }

            if (headerIconImage != null)
            {
                headerIconImage.sprite = definition.HeaderIcon;
                headerIconImage.enabled = definition.HeaderIcon != null;
                headerIconImage.color = definition.PrimaryColor;
            }
        }

        private void RebuildActions(StationLocationPanelDefinition2D definition)
        {
            if (actionListRoot == null || actionItemPrefab == null)
            {
                return;
            }

            int requiredCount = definition.Actions.Length;
            EnsureActionItemCount(requiredCount);

            for (int i = 0; i < actionItems.Count; i++)
            {
                UIStationLocationActionItem2D item = actionItems[i];
                bool active = i < requiredCount;
                if (item == null)
                {
                    continue;
                }

                item.gameObject.SetActive(active);
                if (!active)
                {
                    continue;
                }

                StationLocationPanelDefinition2D.ActionDefinition actionDefinition = definition.Actions[i];
                UIStationLocationActionItem2D capturedItem = item;
                item.Apply(
                    actionDefinition,
                    definition.PrimaryColor,
                    definition.SecondaryColor,
                    () => HandleActionItemClicked(capturedItem));
                item.transform.SetSiblingIndex(i);
            }
        }

        private void EnsureActionItemCount(int requiredCount)
        {
            while (actionItems.Count < requiredCount)
            {
                UIStationLocationActionItem2D item = Instantiate(actionItemPrefab, actionListRoot);
                item.name = $"{actionItemPrefab.name}_{actionItems.Count:00}";
                actionItems.Add(item);
            }
        }

        private void ResetActionItemsForIntro()
        {
            for (int i = 0; i < actionItems.Count; i++)
            {
                UIStationLocationActionItem2D item = actionItems[i];
                if (item == null || !item.gameObject.activeSelf)
                {
                    continue;
                }

                if (item.CanvasGroup != null)
                {
                    item.CanvasGroup.alpha = 0f;
                }
            }
        }

        private void PlayActionItemIntro()
        {
            for (int i = 0; i < actionItems.Count; i++)
            {
                UIStationLocationActionItem2D item = actionItems[i];
                if (item == null || !item.gameObject.activeSelf)
                {
                    continue;
                }

                item.PlayIntro(i * itemStagger, itemIntroDuration);
            }
        }

        private void HandleActionItemClicked(UIStationLocationActionItem2D item)
        {
            if (item == null)
            {
                return;
            }

            item.PlayClick(() =>
            {
                RuntimeAudioSystem2D.PlayUiClick();
                ActionSelected?.Invoke(item.ActionId, currentLocation);
            });
        }

        private void BindButtons()
        {
            if (backdropButton != null)
            {
                backdropButton.onClick.RemoveListener(HandleCloseClicked);
                backdropButton.onClick.AddListener(HandleCloseClicked);
            }

            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(HandleCloseClicked);
                closeButton.onClick.AddListener(HandleCloseClicked);
            }
        }

        private void UnbindButtons()
        {
            if (backdropButton != null)
            {
                backdropButton.onClick.RemoveListener(HandleCloseClicked);
            }

            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(HandleCloseClicked);
            }
        }

        private void HandleCloseClicked()
        {
            RuntimeAudioSystem2D.PlayUiClick();
            Hide();
        }

        private void SetHiddenImmediate()
        {
            isOpen = false;
            currentLocation = null;
            if (rootCanvasGroup != null)
            {
                rootCanvasGroup.alpha = 0f;
                rootCanvasGroup.interactable = false;
                rootCanvasGroup.blocksRaycasts = false;
            }

            if (panelRoot != null)
            {
                CachePanelPosition();
                panelRoot.anchoredPosition = panelShownPosition + Vector2.down * showOffsetY;
                panelRoot.localScale = Vector3.one * hiddenScale;
            }

            gameObject.SetActive(false);
            VisibilityChanged?.Invoke(false);
        }

        private void AutoBind()
        {
            rootCanvasGroup ??= GetComponent<CanvasGroup>();
            if (rootCanvasGroup == null)
            {
                rootCanvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            panelRoot ??= transform.Find("PanelRoot") as RectTransform;
            backdropButton ??= transform.Find("Backdrop")?.GetComponent<Button>();
            closeButton ??= transform.Find("PanelRoot/Header/CloseButton")?.GetComponent<Button>();
            backgroundImage ??= panelRoot != null ? panelRoot.GetComponent<Image>() : null;
            headerDecorationImage ??= transform.Find("PanelRoot/Header/Decoration")?.GetComponent<Image>();
            headerIconImage ??= transform.Find("PanelRoot/Header/Icon")?.GetComponent<Image>();
            titleText ??= transform.Find("PanelRoot/Header/Title")?.GetComponent<TMP_Text>();
            subtitleText ??= transform.Find("PanelRoot/Header/Subtitle")?.GetComponent<TMP_Text>();
            actionListRoot ??= transform.Find("PanelRoot/ActionList") as RectTransform;
            actionItemPrefab ??= transform.Find("Templates/ActionItemTemplate")?.GetComponent<UIStationLocationActionItem2D>();
        }

        private void CachePanelPosition()
        {
            if (panelPositionCached || panelRoot == null)
            {
                return;
            }

            panelShownPosition = panelRoot.anchoredPosition;
            panelPositionCached = true;
        }
    }
}
