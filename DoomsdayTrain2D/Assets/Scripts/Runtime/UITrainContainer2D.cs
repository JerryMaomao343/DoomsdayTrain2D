using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    // train-car storage panel
    // pop-style
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UITrainContainer2D : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform slotRoot;
        [SerializeField] private UISlotItem2D slotPrefab;
        [SerializeField] private Button backdropButton;
        [SerializeField] private Button closeButton;

        [Header("Layout")]
        [SerializeField] private Vector2Int defaultSize = new(4, 3);
        [SerializeField] private Vector2 slotPadding = new(40f, 40f);
        [SerializeField] private float slotSpacing = 4f;

        [Header("Animation")]
        [SerializeField] private float openDuration = 0.32f;
        [SerializeField] private float closeDuration = 0.18f;

        private readonly List<UISlotItem2D> spawnedSlots = new();
        private Tween visibilityTween;
        private Vector2Int currentSize;

        public event Action Closed;
        public bool IsOpen { get; private set; }
        public Vector2Int CurrentSize => currentSize;
        public IReadOnlyList<UISlotItem2D> Slots => spawnedSlots;

        private void Awake()
        {
            SetHiddenImmediate();
        }

        private void OnEnable()
        {
            BindButtons();
        }

        private void OnDisable()
        {
            visibilityTween?.Kill();
        }

        private void OnDestroy()
        {
            visibilityTween?.Kill();
            UnbindButtons();
        }

        public void Open() => Open(defaultSize);

        public void Open(Vector2Int size)
        {
            size = new Vector2Int(Mathf.Max(1, size.x), Mathf.Max(1, size.y));
            gameObject.SetActive(true);
            Build(size);

            visibilityTween?.Kill();
            if (canvasGroup != null)
            {
                visibilityTween = UITransitionUtility2D
                    .PopOpen(canvasGroup, slotRoot, openDuration)
                    .OnKill(() => visibilityTween = null);
            }

            IsOpen = true;
            transform.SetAsLastSibling();
        }

        public void Close(bool instant = false)
        {
            bool wasOpen = IsOpen;
            visibilityTween?.Kill();
            IsOpen = false;
            if (wasOpen)
            {
                Closed?.Invoke();
            }

            if (instant || canvasGroup == null)
            {
                SetHiddenImmediate();
                return;
            }

            visibilityTween = UITransitionUtility2D
                .PopClose(canvasGroup, slotRoot, closeDuration, () => gameObject.SetActive(false))
                .OnKill(() => visibilityTween = null);
        }

        private void Build(Vector2Int size)
        {
            if (slotRoot == null || slotPrefab == null) return;
            if (currentSize == size && spawnedSlots.Count == size.x * size.y) return;

            ClearSlots();
            currentSize = size;

            Rect rootRect = slotRoot.rect;
            float availableW = Mathf.Max(1f, rootRect.width - slotPadding.x * 2f - slotSpacing * (size.x - 1));
            float availableH = Mathf.Max(1f, rootRect.height - slotPadding.y * 2f - slotSpacing * (size.y - 1));
            float cellSize = Mathf.Min(availableW / size.x, availableH / size.y);
            float gridW = cellSize * size.x + slotSpacing * (size.x - 1);
            float gridH = cellSize * size.y + slotSpacing * (size.y - 1);
            float originX = -gridW * 0.5f + cellSize * 0.5f;
            float originY = gridH * 0.5f - cellSize * 0.5f;

            for (int r = 0; r < size.y; r++)
            {
                for (int c = 0; c < size.x; c++)
                {
                    UISlotItem2D slot = Instantiate(slotPrefab, slotRoot);
                    slot.name = $"UISlotItem_{c}_{r}";
                    slot.SetCoordinates(c, r);
                    RectTransform rect = slot.Rect;
                    rect.anchorMin = new Vector2(0.5f, 0.5f);
                    rect.anchorMax = new Vector2(0.5f, 0.5f);
                    rect.pivot = new Vector2(0.5f, 0.5f);
                    rect.sizeDelta = new Vector2(cellSize, cellSize);
                    rect.anchoredPosition = new Vector2(
                        originX + c * (cellSize + slotSpacing),
                        originY - r * (cellSize + slotSpacing));
                    rect.localScale = Vector3.one;
                    spawnedSlots.Add(slot);
                }
            }
        }

        private void ClearSlots()
        {
            for (int i = spawnedSlots.Count - 1; i >= 0; i--)
            {
                if (spawnedSlots[i] != null) Destroy(spawnedSlots[i].gameObject);
            }
            spawnedSlots.Clear();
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
            if (backdropButton != null) backdropButton.onClick.RemoveListener(HandleCloseClicked);
            if (closeButton != null) closeButton.onClick.RemoveListener(HandleCloseClicked);
        }

        private void HandleCloseClicked()
        {
            RuntimeAudioSystem2D.PlayUiClick();
            Close();
        }

        private void SetHiddenImmediate()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
            gameObject.SetActive(false);
            IsOpen = false;
        }
    }
}
