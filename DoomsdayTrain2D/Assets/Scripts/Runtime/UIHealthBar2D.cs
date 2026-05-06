using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UIHealthBar2D : MonoBehaviour
    {
        [SerializeField] private TrainHealth2D trainHealth;
        [SerializeField] private SingleHealthBarItem2D itemPrefab;
        [SerializeField] private RectTransform background;
        [SerializeField] private RectTransform itemContainer;
        [Header("Reveal")]
        [SerializeField, Min(0.01f)] private float revealDuration = 0.22f;
        [SerializeField, Min(0.01f)] private float hideDuration = 0.18f;
        [SerializeField, Min(0f)] private float hideDelay = 20f;
        [SerializeField, Min(1f)] private float maxRowWidth = 340f;
        [SerializeField, Min(1f)] private float itemPreferredWidth = 100f;
        [SerializeField, Min(1f)] private float itemMinWidth = 60f;
        [SerializeField, Min(1f)] private float itemHeight = 24f;
        [SerializeField, Min(0f)] private float spacing = 8f;
        [SerializeField] private bool includeInactiveTrain = true;

        private readonly List<SingleHealthBarItem2D> items = new();
        private bool subscribed;
        private Tween backgroundTween;

        private RectTransform RectTransform => transform as RectTransform;

        private void Reset()
        {
            AutoBind();
        }

        private void Awake()
        {
            AutoBind();
        }

        private void Start()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            AutoBind();
            Subscribe();
            SetBackgroundHidden();
        }

        private void OnEnable()
        {
            AutoBind();
            if (!Application.isPlaying)
            {
                ConfigureContainerLayout();
                return;
            }

            Subscribe();
            Rebuild();
        }

        private void OnDisable()
        {
            Unsubscribe();
            backgroundTween?.Kill();
        }

        private void OnValidate()
        {
            itemPreferredWidth = Mathf.Max(1f, itemPreferredWidth);
            itemMinWidth = Mathf.Clamp(itemMinWidth, 1f, itemPreferredWidth);
            maxRowWidth = Mathf.Max(itemMinWidth, maxRowWidth);
            itemHeight = Mathf.Max(1f, itemHeight);
            spacing = Mathf.Max(0f, spacing);
            revealDuration = Mathf.Max(0.01f, revealDuration);
            hideDuration = Mathf.Max(0.01f, hideDuration);
            hideDelay = Mathf.Max(0f, hideDelay);
            AutoBind();
            if (!Application.isPlaying)
            {
                ConfigureContainerLayout();
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            ConfigureContainerLayout();
        }

        public void SetTrainHealth(TrainHealth2D value)
        {
            if (trainHealth == value)
            {
                return;
            }

            Unsubscribe();
            trainHealth = value;
            Subscribe();
            if (Application.isPlaying)
            {
                Rebuild();
            }
        }

        public void Rebuild()
        {
            if (!Application.isPlaying)
            {
                ConfigureContainerLayout();
                return;
            }

            Rebuild(refreshTrain: true);
        }

        private void Rebuild(bool refreshTrain)
        {
            if (trainHealth == null)
            {
                ResolveTrainHealth();
            }

            if (refreshTrain)
            {
                trainHealth?.RefreshCarriages();
            }

            IReadOnlyList<TrainCarHealth2D> carHealthItems = trainHealth != null
                ? trainHealth.CarHealthItems
                : Array.Empty<TrainCarHealth2D>();

            EnsureItemCount(carHealthItems.Count);
            for (int i = 0; i < items.Count; i++)
            {
                bool active = i < carHealthItems.Count;
                SingleHealthBarItem2D item = items[i];
                if (item == null)
                {
                    continue;
                }

                item.gameObject.SetActive(active);
                item.Bind(active ? carHealthItems[i] : null);
            }

            ConfigureContainerLayout();
        }

        private void EnsureItemCount(int count)
        {
            if (itemPrefab == null || itemContainer == null)
            {
                return;
            }

            for (int i = items.Count - 1; i >= 0; i--)
            {
                if (items[i] != null)
                {
                    continue;
                }

                items.RemoveAt(i);
            }

            while (items.Count < count)
            {
                SingleHealthBarItem2D item = Instantiate(itemPrefab, itemContainer);
                item.name = $"{itemPrefab.name}_{items.Count + 1:00}";
                items.Add(item);
            }
        }

        private void ConfigureContainerLayout()
        {
            RectTransform container = itemContainer != null ? itemContainer : RectTransform;
            if (container == null)
            {
                return;
            }

            float availableWidth = ResolveAvailableWidth(container);
            int activeCount = GetActiveItemCount();
            float originalItemWidth = ResolveOriginalItemWidth();
            float originalItemHeight = ResolveOriginalItemHeight();
            float layoutSpacing = ResolveLayoutSpacing(container);
            float itemWidth = ResolveItemWidth(availableWidth, activeCount, originalItemWidth, layoutSpacing);

            for (int i = 0; i < items.Count; i++)
            {
                SingleHealthBarItem2D item = items[i];
                if (item == null)
                {
                    continue;
                }

                LayoutElement layoutElement = item.GetComponent<LayoutElement>();
                if (layoutElement == null)
                {
                    layoutElement = item.gameObject.AddComponent<LayoutElement>();
                }

                layoutElement.preferredWidth = itemWidth;
                layoutElement.minWidth = itemMinWidth;
                layoutElement.preferredHeight = originalItemHeight;
                layoutElement.minHeight = originalItemHeight;
                layoutElement.flexibleWidth = 0f;
                layoutElement.flexibleHeight = 0f;
            }
        }

        private float ResolveAvailableWidth(RectTransform container)
        {
            float rectWidth = container.rect.width;
            if (rectWidth <= 0.01f)
            {
                rectWidth = RectTransform != null ? RectTransform.rect.width : 0f;
            }

            if (rectWidth <= 0.01f)
            {
                rectWidth = maxRowWidth;
            }

            return rectWidth;
        }

        private float ResolveItemWidth(float availableWidth, int activeCount, float originalItemWidth, float layoutSpacing)
        {
            if (activeCount <= 0)
            {
                return originalItemWidth;
            }

            float totalSpacing = layoutSpacing * Mathf.Max(0, activeCount - 1);
            float originalTotalWidth = originalItemWidth * activeCount + totalSpacing;
            if (originalTotalWidth <= availableWidth)
            {
                return originalItemWidth;
            }

            float widthThatFits = (availableWidth - totalSpacing) / activeCount;
            return Mathf.Clamp(widthThatFits, itemMinWidth, originalItemWidth);
        }

        private float ResolveOriginalItemWidth()
        {
            RectTransform prefabRect = itemPrefab != null ? itemPrefab.transform as RectTransform : null;
            if (prefabRect != null && prefabRect.rect.width > 0.01f)
            {
                return prefabRect.rect.width;
            }

            if (prefabRect != null && prefabRect.sizeDelta.x > 0.01f)
            {
                return prefabRect.sizeDelta.x;
            }

            return itemPreferredWidth;
        }

        private float ResolveOriginalItemHeight()
        {
            RectTransform prefabRect = itemPrefab != null ? itemPrefab.transform as RectTransform : null;
            if (prefabRect != null && prefabRect.rect.height > 0.01f)
            {
                return prefabRect.rect.height;
            }

            if (prefabRect != null && prefabRect.sizeDelta.y > 0.01f)
            {
                return prefabRect.sizeDelta.y;
            }

            return itemHeight;
        }

        private float ResolveLayoutSpacing(RectTransform container)
        {
            HorizontalLayoutGroup layoutGroup = container != null ? container.GetComponent<HorizontalLayoutGroup>() : null;
            return layoutGroup != null ? layoutGroup.spacing : spacing;
        }

        private int GetActiveItemCount()
        {
            int count = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null && items[i].gameObject.activeSelf)
                {
                    count++;
                }
            }

            return count;
        }

        private void Subscribe()
        {
            if (subscribed || trainHealth == null)
            {
                return;
            }

            trainHealth.CarriageListChanged += HandleCarriageListChanged;
            trainHealth.CarriageHealthChanged += HandleCarriageHealthChanged;
            trainHealth.CarriageDamaged += HandleCarriageDamaged;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed || trainHealth == null)
            {
                subscribed = false;
                return;
            }

            trainHealth.CarriageListChanged -= HandleCarriageListChanged;
            trainHealth.CarriageHealthChanged -= HandleCarriageHealthChanged;
            trainHealth.CarriageDamaged -= HandleCarriageDamaged;
            subscribed = false;
        }

        private void HandleCarriageListChanged(IReadOnlyList<TrainCarHealth2D> _)
        {
            Rebuild(refreshTrain: false);
        }

        private void HandleCarriageHealthChanged(TrainCarHealth2D _)
        {
            ConfigureContainerLayout();
        }

        private void HandleCarriageDamaged(TrainCarHealth2D _, int damage)
        {
            if (damage <= 0)
            {
                return;
            }

            RevealTemporarily();
        }

        public void RevealTemporarily()
        {
            if (background == null)
            {
                return;
            }

            backgroundTween?.Kill();
            background.gameObject.SetActive(true);
            Vector2 shownPosition = ResolveShownBackgroundPosition();
            Vector2 hiddenPosition = ResolveHiddenBackgroundPosition();
            backgroundTween = DOTween.Sequence()
                .Append(DOTween.To(
                    () => background.anchoredPosition,
                    value => background.anchoredPosition = value,
                    shownPosition,
                    revealDuration).SetEase(Ease.OutCubic))
                .AppendInterval(hideDelay)
                .Append(DOTween.To(
                    () => background.anchoredPosition,
                    value => background.anchoredPosition = value,
                    hiddenPosition,
                    hideDuration).SetEase(Ease.InCubic));
        }

        private void AutoBind()
        {
            background ??= transform.Find("Background") as RectTransform;
            itemContainer ??= transform.Find("HealthBarContainer") as RectTransform;
            itemContainer ??= transform.Find("Background/HealthBarContainer") as RectTransform;
            itemContainer ??= background != null ? background.GetComponentInChildren<HorizontalLayoutGroup>(true)?.transform as RectTransform : null;
            itemContainer ??= RectTransform;

            if (Application.isPlaying)
            {
                ResolveTrainHealth();
                if (background != null)
                {
                    SetBackgroundHidden();
                }
            }

            if (itemPrefab == null)
            {
                itemPrefab = GetComponentInChildren<SingleHealthBarItem2D>(true);
            }
        }

        private void SetBackgroundHidden()
        {
            if (background == null)
            {
                return;
            }

            backgroundTween?.Kill();
            background.anchoredPosition = ResolveHiddenBackgroundPosition();
        }

        private Vector2 ResolveShownBackgroundPosition()
        {
            if (background == null || RectTransform == null)
            {
                return Vector2.zero;
            }

            Vector2 shownPosition = background.anchoredPosition;
            float parentTop = RectTransform.rect.yMax;
            float backgroundPivotToTop = background.rect.height * (1f - background.pivot.y);
            shownPosition.y = parentTop - backgroundPivotToTop - ResolveBackgroundAnchorReferenceY();
            return shownPosition;
        }

        private Vector2 ResolveHiddenBackgroundPosition()
        {
            if (background == null || RectTransform == null)
            {
                return Vector2.zero;
            }

            Vector2 hiddenPosition = background.anchoredPosition;
            float parentBottom = RectTransform.rect.yMin;
            float backgroundPivotToBottom = background.rect.height * background.pivot.y;
            hiddenPosition.y = parentBottom + backgroundPivotToBottom - ResolveBackgroundAnchorReferenceY();
            return hiddenPosition;
        }

        private float ResolveBackgroundAnchorReferenceY()
        {
            if (background == null || RectTransform == null)
            {
                return 0f;
            }

            float anchorY = (background.anchorMin.y + background.anchorMax.y) * 0.5f;
            return Mathf.Lerp(RectTransform.rect.yMin, RectTransform.rect.yMax, anchorY);
        }

        private void ResolveTrainHealth()
        {
            if (trainHealth != null)
            {
                return;
            }

            trainHealth = FindObjectOfType<TrainHealth2D>(includeInactiveTrain);
        }
    }
}
