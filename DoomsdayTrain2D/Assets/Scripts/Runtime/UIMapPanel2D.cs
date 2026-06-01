using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UIMapPanel2D : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        [Header("References")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform panelRoot;
        [SerializeField] private RectTransform mapContent;
        [SerializeField] private Button backdropButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private UIMapGridItem cellPrefab;
        [SerializeField] private GameObject confirmBubblePrefab;

        [Header("Tables (fallback when board panel not provided)")]
        [SerializeField] private string cellPropertyTablePath = "Tables/CellTypes.csv";
        [SerializeField] private string[] mapTablePaths = { "Tables/Levels/Level001Cells.csv" };
        [SerializeField, Min(0)] private int fallbackCellCount;

        [Header("Layout")]
        [SerializeField] private Vector2 cellSize = new(135f, 135f);
        [SerializeField, Min(1)] private int gridColumns = 5;

        [Header("Vision")]
        [SerializeField, Min(0)] private int visionRadius = 1;

        [Header("Drag")]
        [SerializeField] private bool dragMap = true;
        [SerializeField, Min(0f)] private float dragEdgePadding = 48f;

        [Header("Animation")]
        [SerializeField] private float openDuration = 0.32f;
        [SerializeField] private float closeDuration = 0.18f;
        [SerializeField] private Vector2 confirmBubbleOffset = new(0f, 150f);

        private readonly List<UIMapGridItem> spawnedCells = new();
        private readonly HashSet<int> previewRouteIndices = new();
        private readonly HashSet<int> visibleCellIndices = new();
        private readonly HashSet<int> exploredCellIndices = new();
        private readonly HashSet<int> reachableFogCellIndices = new();
        private Tween visibilityTween;
        private Tween routeStartTween;
        private bool built;
        private UITableBoardPanel2D boardPanel;
        private Vector2 dragStartPointerLocal;
        private Vector2 dragStartContentPosition;
        private GameObject confirmBubbleObject;
        private RectTransform confirmBubbleRect;
        private Button confirmBubbleButton;
        private TMP_Text confirmBubbleText;
        private List<int> pendingRoute;
        private List<int> activeRoute;

        public event Action Closed;
        public bool IsOpen { get; private set; }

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
            routeStartTween?.Kill();
        }

        private void OnDestroy()
        {
            visibilityTween?.Kill();
            routeStartTween?.Kill();
            DestroyConfirmBubble();
            UnbindButtons();
            UnbindBoard();
        }

        public void Open() => Open(null);

        public void Open(UITableBoardPanel2D board)
        {
            BindBoard(board);
            routeStartTween?.Kill();
            if (boardPanel == null || !boardPanel.IsBusy)
            {
                ClearRouteSelection();
            }
            else
            {
                HideConfirmBubble();
                pendingRoute = null;
                RebuildRoutePreviewFromActiveRoute();
            }
            gameObject.SetActive(true);
            EnsureBuilt();
            RefreshStates();
            FocusCurrentCell();

            visibilityTween?.Kill();
            if (canvasGroup != null)
            {
                visibilityTween = PlayMapPopupOpen()
                    .OnKill(() => visibilityTween = null);
            }

            IsOpen = true;
            transform.SetAsLastSibling();
        }

        public void Close(bool instant = false)
        {
            bool wasOpen = IsOpen;
            visibilityTween?.Kill();
            routeStartTween?.Kill();
            HideConfirmBubble();
            pendingRoute = null;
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

            visibilityTween = PlayMapPopupClose(() => gameObject.SetActive(false))
                .OnKill(() => visibilityTween = null);
        }

        private Tween PlayMapPopupOpen()
        {
            if (canvasGroup == null)
            {
                return null;
            }

            canvasGroup.gameObject.SetActive(true);
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;

            if (panelRoot == null)
            {
                return DOVirtual.DelayedCall(0.0001f, () => { });
            }

            panelRoot.DOKill();
            panelRoot.localScale = Vector3.one * 0.88f;
            float duration = Mathf.Max(0.0001f, openDuration);
            Sequence sequence = DOTween.Sequence();
            sequence.Append(panelRoot.DOScale(1.04f, duration * 0.72f).SetEase(Ease.OutBack, 1.7f));
            sequence.Append(panelRoot.DOScale(1f, duration * 0.28f).SetEase(Ease.OutQuad));
            return sequence;
        }

        private Tween PlayMapPopupClose(Action onComplete)
        {
            if (canvasGroup == null)
            {
                onComplete?.Invoke();
                return null;
            }

            canvasGroup.alpha = 1f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            if (panelRoot == null)
            {
                onComplete?.Invoke();
                return DOVirtual.DelayedCall(0.0001f, () => { });
            }

            panelRoot.DOKill();
            float duration = Mathf.Max(0.0001f, closeDuration);
            Tween tween = panelRoot
                .DOScale(0.92f, duration)
                .SetEase(Ease.InBack, 1.2f)
                .OnComplete(() =>
                {
                    panelRoot.localScale = Vector3.one;
                    onComplete?.Invoke();
                });
            return tween;
        }

        private void BindBoard(UITableBoardPanel2D board)
        {
            if (boardPanel == board) return;
            UnbindBoard();
            boardPanel = board;
            if (boardPanel != null)
            {
                boardPanel.TileLanded += HandleBoardTileLanded;
                boardPanel.TravelStepLanded += HandleBoardTravelStepLanded;
            }
        }

        private void UnbindBoard()
        {
            if (boardPanel != null)
            {
                boardPanel.TileLanded -= HandleBoardTileLanded;
                boardPanel.TravelStepLanded -= HandleBoardTravelStepLanded;
            }
        }

        private void HandleBoardTileLanded(int index, RectTransform _)
        {
            if (activeRoute != null && activeRoute.Count > 0)
            {
                ClearRouteSelection();
            }

            RefreshStates();
        }

        private void HandleBoardTravelStepLanded(int index, RectTransform _)
        {
            if (activeRoute == null)
            {
                return;
            }

            while (activeRoute.Count > 0 && activeRoute[0] == index)
            {
                activeRoute.RemoveAt(0);
            }

            if (activeRoute.Count == 0)
            {
                activeRoute = null;
            }

            RebuildRoutePreviewFromActiveRoute();
            RefreshStates();
        }

        private void EnsureBuilt()
        {
            if (built || mapContent == null || cellPrefab == null)
            {
                return;
            }

            List<MapCellDefinition> cells = ResolveCells();
            int columns = Mathf.Max(1, gridColumns);
            int rows = Mathf.Max(1, Mathf.CeilToInt(cells.Count / (float)columns));
            float midCol = (columns - 1) * 0.5f;
            float midRow = (rows - 1) * 0.5f;
            float halfW = cellSize.x * 0.5f;
            float halfH = cellSize.y * 0.5f;

            for (int i = 0; i < cells.Count; i++)
            {
                int col = i % columns;
                int row = i / columns;
                UIMapGridItem item = Instantiate(cellPrefab, mapContent);
                item.name = $"UIMapGridItem_{i:00}";
                if (item.transform is RectTransform rect)
                {
                    rect.anchorMin = new Vector2(0.5f, 0.5f);
                    rect.anchorMax = new Vector2(0.5f, 0.5f);
                    rect.pivot = new Vector2(0.5f, 0.5f);
                    rect.sizeDelta = cellSize;
                    rect.anchoredPosition = new Vector2(
                        ((col - midCol) - (row - midRow)) * halfW,
                        -((col - midCol) + (row - midRow)) * halfH);
                }
                item.Apply(cells[i], i, UIMapGridItem.State.Normal);
                item.Clicked -= HandleCellClicked;
                item.Clicked += HandleCellClicked;
                spawnedCells.Add(item);
            }

            ClampMapContentPosition();
            built = true;
        }

        private List<MapCellDefinition> ResolveCells()
        {
            if (boardPanel != null && boardPanel.CellCount > 0)
            {
                List<MapCellDefinition> list = new(boardPanel.CellCount);
                for (int i = 0; i < boardPanel.CellCount; i++)
                {
                    list.Add(boardPanel.GetCellDefinitionAt(i));
                }
                return list;
            }

            MapCellPropertyTable propertyTable = UITableBoardTableResolver2D.LoadCellPropertyTable(cellPropertyTablePath);
            MapCellTable cellTable = UITableBoardTableResolver2D.LoadMergedCellTable(mapTablePaths);
            int cellCount = cellTable.GetRequiredCellCount();
            if (cellCount <= 0) cellCount = fallbackCellCount;
            return cellTable.ResolveCells(propertyTable, cellCount, fillMissingWithSequence: false);
        }

        private void RefreshStates()
        {
            if (spawnedCells.Count == 0) return;
            int currentIndex = boardPanel != null ? boardPanel.CurrentTileIndex : 0;
            RebuildVisibleCells(currentIndex);
            exploredCellIndices.UnionWith(visibleCellIndices);
            RebuildReachableFogCells();

            for (int i = 0; i < spawnedCells.Count; i++)
            {
                UIMapGridItem item = spawnedCells[i];
                if (item == null) continue;
                bool explored = exploredCellIndices.Contains(i);
                UIMapGridItem.State state = !explored
                    ? reachableFogCellIndices.Contains(i)
                        ? UIMapGridItem.State.ReachableFog
                        : UIMapGridItem.State.BlockedFog
                    : i == currentIndex
                    ? UIMapGridItem.State.Current
                    : UIMapGridItem.State.Normal;
                MapCellDefinition def = boardPanel != null ? boardPanel.GetCellDefinitionAt(i) : null;
                item.Apply(def, i, state);
                item.SetReachableOutlineVisible(state == UIMapGridItem.State.ReachableFog);
                item.SetRoutePreviewVisible(previewRouteIndices.Contains(i));
            }
        }

        private void HandleCellClicked(UIMapGridItem item)
        {
            if (item == null || boardPanel == null) return;
            if (item.CurrentState == UIMapGridItem.State.Current) return;
            if (boardPanel.IsBusy) return;

            List<int> route = FindRoute(boardPanel.CurrentTileIndex, item.CellIndex);
            if (route == null || route.Count < 2)
            {
                return;
            }

            RuntimeAudioSystem2D.PlayUiClick();
            ShowRoutePreview(route);
        }

        private void ShowRoutePreview(IReadOnlyList<int> route)
        {
            previewRouteIndices.Clear();
            if (route != null)
            {
                for (int i = 1; i < route.Count; i++)
                {
                    previewRouteIndices.Add(route[i]);
                }
            }

            pendingRoute = route != null ? new List<int>(route) : null;
            RefreshStates();
            ShowConfirmBubble(route);
        }

        private void StartPreviewedRoute(IReadOnlyList<int> route)
        {
            routeStartTween = null;
            if (boardPanel == null || boardPanel.IsBusy)
            {
                ClearRouteSelection();
                RefreshStates();
                return;
            }

            if (boardPanel.TravelAlongRoute(route))
            {
                activeRoute = new List<int>(route);
                if (activeRoute.Count > 0 && activeRoute[0] == boardPanel.CurrentTileIndex)
                {
                    activeRoute.RemoveAt(0);
                }

                RebuildRoutePreviewFromActiveRoute();
                HideConfirmBubble();
                pendingRoute = null;
                Close();
            }
            else
            {
                ClearRouteSelection();
                RefreshStates();
            }
        }

        private List<int> FindRoute(int fromIndex, int toIndex)
        {
            int count = spawnedCells.Count;
            if (fromIndex < 0 || fromIndex >= count || toIndex < 0 || toIndex >= count || fromIndex == toIndex)
            {
                return null;
            }

            Queue<int> open = new();
            bool[] visited = new bool[count];
            int[] previous = new int[count];
            for (int i = 0; i < previous.Length; i++)
            {
                previous[i] = -1;
            }

            visited[fromIndex] = true;
            open.Enqueue(fromIndex);

            while (open.Count > 0)
            {
                int current = open.Dequeue();
                if (current == toIndex)
                {
                    return BuildRoute(previous, fromIndex, toIndex);
                }

                foreach (int next in GetNeighbors(current, count))
                {
                    if (visited[next] || !CanRouteEnterCell(next, toIndex))
                    {
                        continue;
                    }

                    visited[next] = true;
                    previous[next] = current;
                    open.Enqueue(next);
                }
            }

            return null;
        }

        private bool CanRouteEnterCell(int cellIndex, int targetIndex)
        {
            if (exploredCellIndices.Contains(cellIndex))
            {
                return true;
            }

            return cellIndex == targetIndex && reachableFogCellIndices.Contains(cellIndex);
        }

        private IEnumerable<int> GetNeighbors(int index, int count)
        {
            int columns = Mathf.Max(1, gridColumns);
            int col = index % columns;
            int row = index / columns;

            int left = index - 1;
            if (col > 0 && left >= 0)
            {
                yield return left;
            }

            int right = index + 1;
            if (col < columns - 1 && right < count)
            {
                yield return right;
            }

            int up = index - columns;
            if (row > 0 && up >= 0)
            {
                yield return up;
            }

            int down = index + columns;
            if (down < count)
            {
                yield return down;
            }
        }

        private static List<int> BuildRoute(int[] previous, int fromIndex, int toIndex)
        {
            List<int> route = new();
            int current = toIndex;
            while (current >= 0)
            {
                route.Add(current);
                if (current == fromIndex)
                {
                    route.Reverse();
                    return route;
                }

                current = previous[current];
            }

            return null;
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
            routeStartTween?.Kill();
            HideConfirmBubble();
            pendingRoute = null;
            RefreshStates();
            Close();
        }

        private void HandleConfirmBubbleClicked()
        {
            if (pendingRoute == null || pendingRoute.Count < 2)
            {
                return;
            }

            RuntimeAudioSystem2D.PlayUiClick();
            StartPreviewedRoute(pendingRoute);
        }

        private void ShowConfirmBubble(IReadOnlyList<int> route)
        {
            EnsureConfirmBubble();
            if (confirmBubbleObject == null || confirmBubbleRect == null || route == null || route.Count < 2)
            {
                HideConfirmBubble();
                return;
            }

            confirmBubbleObject.SetActive(true);
            if (confirmBubbleText != null)
            {
                confirmBubbleText.text = "\u786E\u8BA4";
            }

            confirmBubbleRect.anchoredPosition = CalculateRouteEndPoint(route) + confirmBubbleOffset;
            confirmBubbleRect.SetAsLastSibling();
        }

        private Vector2 CalculateRouteEndPoint(IReadOnlyList<int> route)
        {
            int cellIndex = route[route.Count - 1];
            if (cellIndex >= 0 && cellIndex < spawnedCells.Count && spawnedCells[cellIndex] != null
                && spawnedCells[cellIndex].transform is RectTransform rect)
            {
                return rect.anchoredPosition;
            }

            return Vector2.zero;
        }

        private void EnsureConfirmBubble()
        {
            if (confirmBubbleObject != null || confirmBubblePrefab == null || mapContent == null)
            {
                return;
            }

            confirmBubbleObject = Instantiate(confirmBubblePrefab, mapContent);
            confirmBubbleObject.name = "UIMapConfirmBubble";
            confirmBubbleRect = confirmBubbleObject.transform as RectTransform;
            confirmBubbleButton = confirmBubbleObject.GetComponent<Button>() ?? confirmBubbleObject.GetComponentInChildren<Button>(true);
            confirmBubbleText = confirmBubbleObject.GetComponentInChildren<TMP_Text>(true);
            if (confirmBubbleButton != null)
            {
                confirmBubbleButton.onClick.RemoveListener(HandleConfirmBubbleClicked);
                confirmBubbleButton.onClick.AddListener(HandleConfirmBubbleClicked);
            }

            if (confirmBubbleRect != null)
            {
                confirmBubbleRect.anchorMin = new Vector2(0.5f, 0.5f);
                confirmBubbleRect.anchorMax = new Vector2(0.5f, 0.5f);
                confirmBubbleRect.pivot = new Vector2(0.5f, 0.5f);
            }

            confirmBubbleObject.SetActive(false);
        }

        private void HideConfirmBubble()
        {
            if (confirmBubbleObject != null)
            {
                confirmBubbleObject.SetActive(false);
            }
        }

        private void DestroyConfirmBubble()
        {
            if (confirmBubbleButton != null)
            {
                confirmBubbleButton.onClick.RemoveListener(HandleConfirmBubbleClicked);
            }

            if (confirmBubbleObject != null)
            {
                Destroy(confirmBubbleObject);
            }
        }

        private void ClearRouteSelection()
        {
            previewRouteIndices.Clear();
            pendingRoute = null;
            activeRoute = null;
            HideConfirmBubble();
        }

        private void RebuildRoutePreviewFromActiveRoute()
        {
            previewRouteIndices.Clear();
            if (activeRoute == null)
            {
                return;
            }

            for (int i = 0; i < activeRoute.Count; i++)
            {
                previewRouteIndices.Add(activeRoute[i]);
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!dragMap || mapContent == null)
            {
                return;
            }

            RectTransform viewport = ResolveDragViewport();
            Camera eventCamera = eventData != null ? eventData.pressEventCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, eventData.position, eventCamera, out dragStartPointerLocal))
            {
                return;
            }

            dragStartContentPosition = mapContent.anchoredPosition;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!dragMap || mapContent == null)
            {
                return;
            }

            RectTransform viewport = ResolveDragViewport();
            Camera eventCamera = eventData != null ? eventData.pressEventCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, eventData.position, eventCamera, out Vector2 pointerLocal))
            {
                return;
            }

            SetMapContentPosition(dragStartContentPosition + pointerLocal - dragStartPointerLocal);
        }

        private void RebuildVisibleCells(int currentIndex)
        {
            visibleCellIndices.Clear();
            int count = spawnedCells.Count;
            if (count == 0)
            {
                return;
            }

            int columns = Mathf.Max(1, gridColumns);
            int radius = Mathf.Max(0, visionRadius);
            int currentCol = currentIndex % columns;
            int currentRow = currentIndex / columns;

            for (int i = 0; i < count; i++)
            {
                int col = i % columns;
                int row = i / columns;
                if (Mathf.Abs(col - currentCol) <= radius && Mathf.Abs(row - currentRow) <= radius)
                {
                    visibleCellIndices.Add(i);
                }
            }
        }

        private void RebuildReachableFogCells()
        {
            reachableFogCellIndices.Clear();
            int count = spawnedCells.Count;
            for (int i = 0; i < count; i++)
            {
                if (exploredCellIndices.Contains(i))
                {
                    continue;
                }

                foreach (int neighbor in GetNeighbors(i, count))
                {
                    if (exploredCellIndices.Contains(neighbor))
                    {
                        reachableFogCellIndices.Add(i);
                        break;
                    }
                }
            }
        }

        private void FocusCurrentCell()
        {
            if (mapContent == null || boardPanel == null || spawnedCells.Count == 0)
            {
                return;
            }

            int currentIndex = Mathf.Clamp(boardPanel.CurrentTileIndex, 0, spawnedCells.Count - 1);
            RectTransform currentCell = spawnedCells[currentIndex] != null
                ? spawnedCells[currentIndex].transform as RectTransform
                : null;
            if (currentCell == null)
            {
                return;
            }

            SetMapContentPosition(-currentCell.anchoredPosition);
        }

        private void SetMapContentPosition(Vector2 anchoredPosition)
        {
            if (mapContent == null)
            {
                return;
            }

            mapContent.anchoredPosition = ClampMapContentPosition(anchoredPosition);
        }

        private void ClampMapContentPosition()
        {
            if (mapContent == null)
            {
                return;
            }

            mapContent.anchoredPosition = ClampMapContentPosition(mapContent.anchoredPosition);
        }

        private Vector2 ClampMapContentPosition(Vector2 target)
        {
            RectTransform viewport = ResolveDragViewport();
            if (viewport == null || spawnedCells.Count == 0)
            {
                return target;
            }

            Rect bounds = CalculateCellBounds();
            Rect view = viewport.rect;
            Vector2 min = new(view.xMin - bounds.xMax + dragEdgePadding, view.yMin - bounds.yMax + dragEdgePadding);
            Vector2 max = new(view.xMax - bounds.xMin - dragEdgePadding, view.yMax - bounds.yMin - dragEdgePadding);
            if (min.x > max.x) target.x = (min.x + max.x) * 0.5f;
            else target.x = Mathf.Clamp(target.x, min.x, max.x);
            if (min.y > max.y) target.y = (min.y + max.y) * 0.5f;
            else target.y = Mathf.Clamp(target.y, min.y, max.y);
            return target;
        }

        private Rect CalculateCellBounds()
        {
            bool hasBounds = false;
            Rect bounds = default;
            for (int i = 0; i < spawnedCells.Count; i++)
            {
                if (spawnedCells[i] == null || spawnedCells[i].transform is not RectTransform rect)
                {
                    continue;
                }

                Rect local = rect.rect;
                Rect cellRect = new(
                    rect.anchoredPosition.x + local.xMin,
                    rect.anchoredPosition.y + local.yMin,
                    local.width,
                    local.height);
                if (!hasBounds)
                {
                    bounds = cellRect;
                    hasBounds = true;
                }
                else
                {
                    bounds.xMin = Mathf.Min(bounds.xMin, cellRect.xMin);
                    bounds.yMin = Mathf.Min(bounds.yMin, cellRect.yMin);
                    bounds.xMax = Mathf.Max(bounds.xMax, cellRect.xMax);
                    bounds.yMax = Mathf.Max(bounds.yMax, cellRect.yMax);
                }
            }

            return hasBounds ? bounds : new Rect(Vector2.zero, Vector2.zero);
        }

        private RectTransform ResolveDragViewport()
        {
            return mapContent != null && mapContent.parent is RectTransform parent
                ? parent
                : panelRoot != null
                    ? panelRoot
                    : transform as RectTransform;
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
