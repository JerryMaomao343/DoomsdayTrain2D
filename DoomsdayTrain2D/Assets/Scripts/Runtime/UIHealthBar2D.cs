using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [Obsolete("Use UITrainEnergyBar2D for the unified train HP UI. Retained for legacy scenes only.")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UIHealthBar2D : MonoBehaviour
    {
        [SerializeField] private TrainHealth2D trainHealth;
        [SerializeField] private SingleHealthBarItem2D itemPrefab;
        [SerializeField] private RectTransform healthItemPivot;
        [SerializeField] private Camera worldCamera;
        [SerializeField, Min(0f)] private float hideDelay = 20f;
        [SerializeField] private Vector2 sidebarSpacing = new(0f, -64f);
        [SerializeField] private Vector2 viewportPadding = new(0.04f, 0.04f);
        [SerializeField, Min(0f)] private float viewportHysteresis = 0.08f;
        [SerializeField, Min(0.01f)] private float revealFadeDuration = 0.18f;
        [SerializeField, Min(0.01f)] private float hideFadeDuration = 0.18f;
        [SerializeField, Min(0.01f)] private float transitionSmoothTime = 0.16f;
        [SerializeField] private Ease transitionEase = Ease.OutCubic;
        [SerializeField] private bool reverseSidebarOrder;
        [SerializeField] private bool includeInactiveTrain = true;

        private readonly List<SingleHealthBarItem2D> items = new();
        private readonly List<ItemState> states = new();
        private bool subscribed;
        private bool visible;
        private float lastDamageTime = float.NegativeInfinity;
        private Canvas parentCanvas;
        private CanvasGroup canvasGroup;
        private Tween panelTween;

        private RectTransform RectTransform => transform as RectTransform;

        private enum Slot
        {
            Dock,
            Train
        }

        private sealed class ItemState
        {
            public Slot slot = Slot.Dock;
            public Slot targetSlot = Slot.Dock;
            public bool stableInView;
            public bool hasPosition;
            public Vector2 tweenTarget;
            public Tween tween;
        }

        private void Reset()
        {
            AutoBind();
        }

        private void Awake()
        {
            AutoBind();
            SetPanelAlpha(0f);
        }

        private void Start()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            AutoBind();
            Subscribe();
            Rebuild(refreshTrain: true);
            SetPanelAlpha(0f);
        }

        private void OnEnable()
        {
            AutoBind();
            if (!Application.isPlaying)
            {
                return;
            }

            Subscribe();
            Rebuild(refreshTrain: true);
        }

        private void LateStartBind()
        {
            if (!Application.isPlaying || trainHealth != null)
            {
                return;
            }

            AutoBind();
            Subscribe();
            Rebuild(refreshTrain: true);
        }

        private void OnDisable()
        {
            Unsubscribe();
            panelTween?.Kill();
            KillItemTweens();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            LateStartBind();

            if (visible && Time.time - lastDamageTime >= hideDelay)
            {
                Hide();
            }

            if (visible)
            {
                UpdateItemPositions(animate: true);
            }
        }

        private void OnValidate()
        {
            hideDelay = Mathf.Max(0f, hideDelay);
            viewportPadding.x = Mathf.Clamp01(viewportPadding.x);
            viewportPadding.y = Mathf.Clamp01(viewportPadding.y);
            viewportHysteresis = Mathf.Max(0f, viewportHysteresis);
            revealFadeDuration = Mathf.Max(0.01f, revealFadeDuration);
            hideFadeDuration = Mathf.Max(0.01f, hideFadeDuration);
            transitionSmoothTime = Mathf.Max(0.01f, transitionSmoothTime);
            AutoBind();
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
                Rebuild(refreshTrain: true);
            }
        }

        public void Rebuild()
        {
            Rebuild(refreshTrain: true);
        }

        public void RevealTemporarily()
        {
            lastDamageTime = Time.time;
            Rebuild(refreshTrain: true);
            Show();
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

                item.gameObject.SetActive(active && gameObject.activeInHierarchy);
                item.Bind(active ? carHealthItems[i] : null);
                if (!active && i < states.Count)
                {
                    ResetState(states[i]);
                }
            }
        }

        private void EnsureItemCount(int count)
        {
            if (itemPrefab == null || RectTransform == null)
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
                if (i < states.Count)
                {
                    states.RemoveAt(i);
                }
            }

            while (items.Count < count)
            {
                SingleHealthBarItem2D item = Instantiate(itemPrefab, RectTransform);
                item.name = $"{itemPrefab.name}_{items.Count + 1:00}";
                items.Add(item);
                states.Add(new ItemState());
            }

            while (states.Count < items.Count)
            {
                states.Add(new ItemState());
            }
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
            if (visible)
            {
                UpdateItemPositions(animate: false);
            }
        }

        private void HandleCarriageDamaged(TrainCarHealth2D _, int damage)
        {
            if (damage > 0)
            {
                RevealTemporarily();
            }
        }

        private void Show()
        {
            visible = true;
            panelTween?.Kill();
            EnsureCanvasGroup();
            panelTween = DOTween
                .To(() => canvasGroup.alpha, SetPanelAlpha, 1f, revealFadeDuration)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true);
        }

        private void Hide()
        {
            visible = false;
            panelTween?.Kill();
            EnsureCanvasGroup();
            panelTween = DOTween
                .To(() => canvasGroup.alpha, SetPanelAlpha, 0f, hideFadeDuration)
                .SetEase(Ease.InCubic)
                .SetUpdate(true);
        }

        private void UpdateItemPositions(bool animate)
        {
            if (trainHealth == null)
            {
                ResolveTrainHealth();
            }

            if (worldCamera == null)
            {
                worldCamera = Camera.main;
            }

            if (worldCamera == null || RectTransform == null)
            {
                return;
            }

            IReadOnlyList<TrainCarHealth2D> carHealthItems = trainHealth != null
                ? trainHealth.CarHealthItems
                : Array.Empty<TrainCarHealth2D>();

            bool[] docked = BuildDockedFlags(carHealthItems);
            int[] dockIndices = BuildDockIndices(docked, carHealthItems.Count);
            for (int i = 0; i < items.Count; i++)
            {
                if (i >= carHealthItems.Count || carHealthItems[i] == null)
                {
                    continue;
                }

                SingleHealthBarItem2D item = items[i];
                RectTransform itemRect = item != null ? item.transform as RectTransform : null;
                if (itemRect == null)
                {
                    continue;
                }

                ItemState state = states[i];
                Slot targetSlot = docked[i] ? Slot.Dock : Slot.Train;
                Vector2 targetPosition = ResolveTargetPosition(
                    item,
                    carHealthItems[i],
                    targetSlot,
                    dockIndices,
                    i,
                    out targetSlot);

                ApplyItemPosition(itemRect, state, targetPosition, targetSlot, animate);
            }
        }

        private Vector2 ResolveTargetPosition(
            SingleHealthBarItem2D item,
            TrainCarHealth2D carHealth,
            Slot requestedSlot,
            int[] dockIndices,
            int itemIndex,
            out Slot resolvedSlot)
        {
            resolvedSlot = requestedSlot;
            if (requestedSlot == Slot.Train
                && TryWorldToPanelPoint(ResolveTrainBarWorldPosition(carHealth), out Vector2 panelPoint))
            {
                return panelPoint - item.TrainPivotOffset;
            }

            resolvedSlot = Slot.Dock;
            int dockIndex = itemIndex < dockIndices.Length ? dockIndices[itemIndex] : itemIndex;
            return ResolveSidebarPoint(Mathf.Max(0, dockIndex)) - item.TrainPivotOffset;
        }

        private void ApplyItemPosition(RectTransform itemRect, ItemState state, Vector2 targetPosition, Slot targetSlot, bool animate)
        {
            if (!state.hasPosition)
            {
                itemRect.anchoredPosition = targetPosition;
                state.hasPosition = true;
                state.slot = targetSlot;
                state.targetSlot = targetSlot;
                return;
            }

            bool slotChanged = state.slot != targetSlot;
            if (!animate)
            {
                state.tween?.Kill();
                state.tween = null;
                itemRect.anchoredPosition = targetPosition;
                state.slot = targetSlot;
                state.targetSlot = targetSlot;
                state.tweenTarget = targetPosition;
                return;
            }

            if (targetSlot == Slot.Train && !slotChanged && (state.tween == null || !state.tween.IsActive()))
            {
                itemRect.anchoredPosition = targetPosition;
                state.targetSlot = targetSlot;
                state.tweenTarget = targetPosition;
                return;
            }

            if (state.tween != null
                && state.tween.IsActive()
                && state.targetSlot == targetSlot
                && (state.tweenTarget - targetPosition).sqrMagnitude < 4f)
            {
                return;
            }

            state.tween?.Kill();
            state.targetSlot = targetSlot;
            state.tweenTarget = targetPosition;
            state.tween = DOTween
                .To(
                    () => itemRect.anchoredPosition,
                    value => itemRect.anchoredPosition = value,
                    targetPosition,
                    transitionSmoothTime)
                .SetEase(transitionEase)
                .SetUpdate(true)
                .OnComplete(() =>
                {
                    if (targetSlot == Slot.Dock)
                    {
                        itemRect.anchoredPosition = targetPosition;
                    }

                    state.slot = targetSlot;
                    state.targetSlot = targetSlot;
                    state.tween = null;
                });
        }

        private bool[] BuildDockedFlags(IReadOnlyList<TrainCarHealth2D> carHealthItems)
        {
            bool[] docked = new bool[items.Count];
            for (int i = 0; i < items.Count; i++)
            {
                if (i >= carHealthItems.Count || carHealthItems[i] == null)
                {
                    docked[i] = true;
                    continue;
                }

                Vector3 viewportPosition = worldCamera.WorldToViewportPoint(ResolveTrainBarWorldPosition(carHealthItems[i]));
                docked[i] = !ResolveStableInView(states[i], viewportPosition);
            }

            return docked;
        }

        private int[] BuildDockIndices(bool[] docked, int carCount)
        {
            int[] dockIndices = new int[items.Count];
            Array.Fill(dockIndices, -1);

            int dockIndex = 0;
            if (reverseSidebarOrder)
            {
                for (int i = Mathf.Min(items.Count, carCount) - 1; i >= 0; i--)
                {
                    if (docked[i])
                    {
                        dockIndices[i] = dockIndex++;
                    }
                }

                return dockIndices;
            }

            for (int i = 0; i < items.Count && i < carCount; i++)
            {
                if (docked[i])
                {
                    dockIndices[i] = dockIndex++;
                }
            }

            return dockIndices;
        }

        private Vector3 ResolveTrainBarWorldPosition(TrainCarHealth2D carHealth)
        {
            if (carHealth.TryGetClosestDamagePoint(carHealth.transform.position, out Vector3 closestPoint))
            {
                return closestPoint;
            }

            return carHealth.transform.position;
        }

        private bool ResolveStableInView(ItemState state, Vector3 viewportPosition)
        {
            Vector2 padding = state.stableInView
                ? new Vector2(
                    Mathf.Max(0f, viewportPadding.x - viewportHysteresis),
                    Mathf.Max(0f, viewportPadding.y - viewportHysteresis))
                : viewportPadding;

            bool inView = viewportPosition.z > 0f
                && viewportPosition.x >= padding.x
                && viewportPosition.x <= 1f - padding.x
                && viewportPosition.y >= padding.y
                && viewportPosition.y <= 1f - padding.y;

            state.stableInView = inView;
            return inView;
        }

        private bool TryWorldToPanelPoint(Vector3 worldPosition, out Vector2 panelPoint)
        {
            panelPoint = Vector2.zero;
            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(worldCamera, worldPosition);
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(
                RectTransform,
                screenPoint,
                ResolveCanvasCamera(),
                out panelPoint);
        }

        private Vector2 ResolveSidebarPoint(int sidebarIndex)
        {
            RectTransform pivot = healthItemPivot != null ? healthItemPivot : RectTransform;
            Vector2 pivotPoint = Vector2.zero;
            if (pivot != null)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    RectTransform,
                    RectTransformUtility.WorldToScreenPoint(ResolveCanvasCamera(), pivot.position),
                    ResolveCanvasCamera(),
                    out pivotPoint);
            }

            return pivotPoint + sidebarSpacing * sidebarIndex;
        }

        private Camera ResolveCanvasCamera()
        {
            parentCanvas ??= GetComponentInParent<Canvas>();
            if (parentCanvas == null || parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                return null;
            }

            return parentCanvas.worldCamera;
        }

        private void SetPanelAlpha(float alpha)
        {
            EnsureCanvasGroup();
            canvasGroup.alpha = alpha;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        private void EnsureCanvasGroup()
        {
            if (canvasGroup != null)
            {
                return;
            }

            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
        }

        private void KillItemTweens()
        {
            for (int i = 0; i < states.Count; i++)
            {
                states[i].tween?.Kill();
                states[i].tween = null;
            }
        }

        private static void ResetState(ItemState state)
        {
            state.tween?.Kill();
            state.tween = null;
            state.slot = Slot.Dock;
            state.targetSlot = Slot.Dock;
            state.stableInView = false;
            state.hasPosition = false;
        }

        private void AutoBind()
        {
            healthItemPivot ??= transform.Find("HealthItemPivot") as RectTransform;
            parentCanvas ??= GetComponentInParent<Canvas>();
            canvasGroup ??= GetComponent<CanvasGroup>();

            if (itemPrefab == null)
            {
                itemPrefab = GetComponentInChildren<SingleHealthBarItem2D>(true);
            }

            ResolveTrainHealth();
            if (worldCamera == null)
            {
                worldCamera = Camera.main;
            }
        }

        private void ResolveTrainHealth()
        {
            if (trainHealth != null)
            {
                return;
            }

            RuntimeSceneRefs2D sceneRefs = RuntimeSceneRefs2D.Existing;
            trainHealth = sceneRefs != null ? sceneRefs.TrainHealth : null;
        }
    }
}
