using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UITableBoardPanel2D : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RectTransform chessboardPanel;
        [SerializeField] private RectTransform boardContent;
        [SerializeField] private UITableBoardDragViewport2D dragViewport;
        [FormerlySerializedAs("tileContainer")]
        [SerializeField] private RectTransform gridContainer;
        [FormerlySerializedAs("tilePrefab")]
        [SerializeField] private RectTransform gridItemPrefab;
        [SerializeField] private RectTransform position1MarkPointer;
        [SerializeField] private RectTransform pieceMarker;
        [SerializeField] private UITableSlotEngineView2D slotEngine;
        [SerializeField] private UITableLever2D lever;

        [Header("Tuning")]
        [SerializeField] private UITableTuningConfig2D tuningConfig;

        [Header("Board")]
        [SerializeField, Min(8)] private int gridItemCount = 24;
        [Tooltip("Set to -1 to start at the middle tile.")]
        [SerializeField] private int initialTileIndex = -1;
        [SerializeField, Min(0.1f)] private float itemScale = 1f;
        [SerializeField] private Vector2 itemGap = new(64f, 64f);
        [SerializeField, Min(0f)] private Vector2 boardPadding = new(260f, 260f);
        [SerializeField, Min(0f)] private float horizontalEdgePadding = 24f;

        [Header("Movement")]
        [SerializeField, Min(0.01f)] private float stepMoveDuration = 0.22f;
        [SerializeField, Min(0f)] private float followStepDuration = 0.16f;
        [SerializeField, Min(0.01f)] private float boardTravelScrollSpeed = 10f;
        [SerializeField, Min(0f)] private float landedFlashDuration = 0.18f;
        [SerializeField] private Color landedFlashColor = new(1f, 0.96f, 0.72f, 1f);

        [Header("Map Table")]
        [Tooltip("Shared cell property table under StreamingAssets. Defines type, name, icon, and default foils.")]
        [SerializeField] private string cellPropertyTablePath = "Tables/CellTypes.csv";
        [Tooltip("Level cell tables under StreamingAssets, forward-slash separated. Multiple tables get merged in order.")]
        [SerializeField] private string[] mapTablePaths = { "Tables/Levels/Level001Cells.csv" };
        [Tooltip("If true, the expanded cell pool is shuffled before placement.")]
        [SerializeField] private bool shufflePool = false;
        [SerializeField] private GroundChunkContentController2D groundContentController;
        private readonly List<RectTransform> gridItems = new();
        private readonly List<Vector2> itemAnchors = new();
        private readonly List<MapCellDefinition> cellDefinitions = new();
        private readonly Queue<int> pendingRouteTileIndices = new();
        private Tween tableSequence;
        private Sequence followSequence;
        private int pendingTravelSteps;
        private bool waitingForCenterStop;
        private bool routeTravelActive;
        private bool routeStepInProgress;
        private bool initialTileApplied;
        private bool initialized;
        private GroundChunkScroller2D groundScroller;
        private GroundChunkScroller2D boundGroundScroller;
        public event Action<int, RectTransform> TileLanded;
        public event Action<int, RectTransform> TravelStepLanded;
        public event Action LeverPulled;
        public int CurrentTileIndex { get; private set; }
        public bool IsBusy { get; private set; }
        public int CellCount => cellDefinitions.Count;
        public IReadOnlyList<MapCellDefinition> CellDefinitions => cellDefinitions;

        private void Awake()
        {
            ApplyTuningConfig();
            Initialize();
        }

        private void OnEnable()
        {
            ApplyTuningConfig();
            Initialize();
            BindLever();
            BindTrainScroller();
            ConfigureBoardViewport();
            SyncBoardIndicator(CurrentTileIndex, true);
        }

        private void Start()
        {
            ApplyTuningConfig();
            Initialize();
            ConfigureBoardViewport();
            SyncBoardIndicator(CurrentTileIndex, true);
        }

        private void OnDisable()
        {
            KillTableSequence();
            KillFollowSequence();
            UnbindLever();
            UnbindTrainScroller();
            pendingRouteTileIndices.Clear();
            routeTravelActive = false;
            routeStepInProgress = false;
            if (lever != null)
            {
                lever.SetInteractable(true);
            }

            IsBusy = false;
        }

        private void OnDestroy()
        {
            KillTableSequence();
            KillFollowSequence();
            UnbindLever();
            UnbindTrainScroller();
            pendingRouteTileIndices.Clear();
            routeTravelActive = false;
            routeStepInProgress = false;
        }

        private void OnValidate()
        {
            ApplyTuningConfig();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!initialized)
            {
                return;
            }

            ConfigureBoardViewport();
        }

        public void RollAndMove()
        {
            ApplyTuningConfig();
            Initialize();
            if (IsBusy || slotEngine == null || gridItems.Count == 0)
            {
                return;
            }

            int[] results = slotEngine.CreateRollResults();
            int steps = Mathf.Max(0, results[0] + results[1] + results[2]);

            IsBusy = true;
            lever?.SetInteractable(false);
            KillTableSequence();
            KillFollowSequence();
            pendingRouteTileIndices.Clear();
            routeTravelActive = false;
            routeStepInProgress = false;
            pendingTravelSteps = 0;

            tableSequence = slotEngine.PlayRoll(results, () => BeginTravel(steps));
            tableSequence.OnKill(() => tableSequence = null);
        }

        public bool TravelToTileIndex(int targetIndex)
        {
            ApplyTuningConfig();
            Initialize();
            if (IsBusy || gridItems.Count == 0 || cellDefinitions.Count == 0)
            {
                return false;
            }
            int count = cellDefinitions.Count;
            if (targetIndex < 0 || targetIndex >= count) return false;
            int steps = targetIndex - CurrentTileIndex;
            if (steps < 0) steps += count;
            if (steps <= 0) return false;

            IsBusy = true;
            lever?.SetInteractable(false);
            KillTableSequence();
            KillFollowSequence();
            pendingRouteTileIndices.Clear();
            routeTravelActive = false;
            routeStepInProgress = false;
            pendingTravelSteps = 0;
            LeverPulled?.Invoke();
            BeginTravel(steps);
            return true;
        }

        public bool TravelAlongRoute(IReadOnlyList<int> routeIndices)
        {
            ApplyTuningConfig();
            Initialize();
            ResolveReferences();

            if (IsBusy || routeIndices == null || routeIndices.Count < 2 || gridItems.Count == 0 || cellDefinitions.Count == 0)
            {
                return false;
            }

            if (routeIndices[0] != CurrentTileIndex)
            {
                return false;
            }

            List<MapCellDefinition> routeCells = new(routeIndices.Count);
            pendingRouteTileIndices.Clear();
            for (int i = 0; i < routeIndices.Count; i++)
            {
                int index = routeIndices[i];
                if (index < 0 || index >= cellDefinitions.Count)
                {
                    pendingRouteTileIndices.Clear();
                    return false;
                }

                MapCellDefinition cell = cellDefinitions[index];
                if (cell == null)
                {
                    pendingRouteTileIndices.Clear();
                    return false;
                }

                routeCells.Add(cell);
                if (i > 0)
                {
                    pendingRouteTileIndices.Enqueue(index);
                }
            }

            int travelStepCount = routeIndices.Count - 1;
            if (travelStepCount <= 0 || routeCells.Count == 0 || groundContentController == null || !groundContentController.StartRouteSequence(routeCells))
            {
                pendingRouteTileIndices.Clear();
                return false;
            }

            IsBusy = true;
            lever?.SetInteractable(false);
            KillTableSequence();
            KillFollowSequence();
            routeTravelActive = true;
            pendingTravelSteps = 0;
            LeverPulled?.Invoke();
            BeginTravel(travelStepCount);
            return true;
        }

        [ContextMenu("Refresh Board")]
        public void RefreshBoard()
        {
            ApplyTuningConfig();
            ResolveReferences();
            BuildBoard();
            ConfigureBoardViewport();
            SyncBoardIndicator(CurrentTileIndex, true);

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                EditorUtility.SetDirty(this);
                EditorUtility.SetDirty(gameObject);
            }
#endif
        }

        private void Initialize()
        {
            if (initialized)
            {
                return;
            }

            ApplyTuningConfig();
            ResolveReferences();
            BuildBoard();
            BindLever();
            initialized = true;
        }

        private void ResolveReferences()
        {
            ApplyTuningConfig();
            chessboardPanel ??= FindChildRect(transform, "UIChessboardPanel");
            chessboardPanel ??= transform as RectTransform;
            boardContent ??= FindChildRect(chessboardPanel, "BoardRoot");
            gridContainer ??= FindChildRect(chessboardPanel, "TileContainer");
            if (boardContent == null && gridContainer != null)
            {
                boardContent = gridContainer.parent as RectTransform;
            }

            pieceMarker ??= FindChildRect(chessboardPanel, "PieceMarker");
            position1MarkPointer ??= FindChildRect(chessboardPanel, "Position1MarkPointer");
            dragViewport ??= chessboardPanel != null ? chessboardPanel.GetComponent<UITableBoardDragViewport2D>() : null;
            if (dragViewport == null && chessboardPanel != null && Application.isPlaying)
            {
                dragViewport = chessboardPanel.gameObject.AddComponent<UITableBoardDragViewport2D>();
            }

            slotEngine ??= GetComponentInChildren<UITableSlotEngineView2D>(true);
            if (slotEngine != null)
            {
                slotEngine.SetTuningConfig(tuningConfig);
            }

            lever ??= GetComponentInChildren<UITableLever2D>(true);
            RuntimeSceneRefs2D sceneRefs = RuntimeSceneRefs2D.Existing;
            if (sceneRefs != null)
            {
                groundContentController ??= sceneRefs.GroundContentController;
                groundScroller ??= sceneRefs.GroundScroller;
            }

            HideLegacyPieceMarker();
        }

        private static RectTransform FindChildRect(Transform root, string childName)
        {
            if (root == null)
            {
                return null;
            }

            if (root.name == childName)
            {
                return root as RectTransform;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                RectTransform found = FindChildRect(root.GetChild(i), childName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private void ApplyTuningConfig()
        {
            if (tuningConfig == null)
            {
                return;
            }

            itemScale = tuningConfig.itemScale;
            itemGap = tuningConfig.itemGap;
            boardPadding = tuningConfig.boardPadding;
            horizontalEdgePadding = tuningConfig.horizontalEdgePadding;
            stepMoveDuration = tuningConfig.stepMoveDuration;
            followStepDuration = tuningConfig.followStepDuration;
            boardTravelScrollSpeed = tuningConfig.boardTravelScrollSpeed;
            landedFlashDuration = tuningConfig.landedFlashDuration;
            landedFlashColor = tuningConfig.landedFlashColor;
        }

        private void ApplyTableConfig()
        {
            if (gridItems.Count == 0) return;

            UITableBoardTableResolver2D.ResolvedTable resolved = UITableBoardTableResolver2D.Resolve(
                cellPropertyTablePath,
                mapTablePaths,
                gridItemCount,
                shufflePool);

            if (!resolved.HasData)
            {
                Debug.LogWarning("UITableBoardPanel2D: map tables produced 0 definitions; cells stay at prefab defaults.");
                return;
            }

            List<MapCellDefinition> pool = resolved.ResolvedCells;
            cellDefinitions.Clear();
            for (int i = 0; i < gridItems.Count; i++)
            {
                cellDefinitions.Add(null);
            }

            int slotsToFill = Mathf.Min(pool.Count, gridItems.Count);
            if (pool.Count != gridItems.Count)
            {
                Debug.LogWarning($"UITableBoardPanel2D: pool size {pool.Count} != grid item count {gridItems.Count}; filling {slotsToFill} cells.");
            }

            for (int cellId = 0; cellId < slotsToFill; cellId++)
            {
                MapCellDefinition def = pool[cellId];
                if (def == null) continue;
                cellDefinitions[cellId] = def;
                ApplyCellDefinition(cellId, def);
            }
        }

        private void ApplyCellDefinition(int cellId, MapCellDefinition definition)
        {
            RectTransform item = gridItems[cellId];
            if (item == null)
            {
                return;
            }

            UITableBoardCellView2D view = item.GetComponent<UITableBoardCellView2D>();
            if (view == null)
            {
                Debug.LogWarning($"UITableBoardPanel2D: grid item '{item.name}' is missing UITableBoardCellView2D.");
                return;
            }

            view.Apply(definition);
        }

        private void BuildBoard()
        {
            if (gridContainer == null)
            {
                return;
            }

            gridItemCount = UITableBoardTableResolver2D.ResolveGridItemCount(gridItemCount, mapTablePaths);
            ClearGeneratedItems();
            gridItems.Clear();
            itemAnchors.Clear();

            List<Vector2> positions = UITableBoardLayout2D.BuildHorizontalLinePositions(gridItemCount, ResolveGridItemSize(), itemGap, itemScale);
            for (int i = 0; i < positions.Count; i++)
            {
                RectTransform item = CreateGridItem(i);
                if (item == null)
                {
                    continue;
                }

                item.SetParent(gridContainer, false);
                item.anchorMin = new Vector2(0.5f, 0.5f);
                item.anchorMax = new Vector2(0.5f, 0.5f);
                item.pivot = new Vector2(0.5f, 0.5f);
                item.anchoredPosition = positions[i];
                item.localScale = Vector3.one * itemScale;
                item.localRotation = Quaternion.identity;
                item.name = $"GridItem_{i:00}";

                DisableRaycastTargets(item);
                gridItems.Add(item);
                itemAnchors.Add(positions[i]);
            }

            position1MarkPointer ??= FindChildRect(chessboardPanel, "Position1MarkPointer");

            ApplyTableConfig();
            SyncGroundRouteSequence();

            ConfigureBoardViewport();
            if (!initialTileApplied)
            {
                CurrentTileIndex = ResolveInitialTileIndex();
                initialTileApplied = true;
            }
            else
            {
                CurrentTileIndex = Mathf.Clamp(CurrentTileIndex, 0, Mathf.Max(0, gridItems.Count - 1));
            }
            SyncBoardIndicator(CurrentTileIndex, true);
        }

        private int ResolveInitialTileIndex()
        {
            int maxIndex = Mathf.Max(0, gridItems.Count - 1);
            int requestedIndex = initialTileIndex >= 0 ? initialTileIndex : gridItems.Count / 2;
            return Mathf.Clamp(requestedIndex, 0, maxIndex);
        }

        private RectTransform CreateGridItem(int index)
        {
            if (gridItemPrefab != null)
            {
                return Instantiate(gridItemPrefab);
            }

            GameObject itemObject = new($"GridItem_{index:00}", typeof(RectTransform), typeof(Image));
            RectTransform rect = itemObject.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(216f, 272f);
            return rect;
        }

        private void ClearGeneratedItems()
        {
            if (gridContainer == null)
            {
                return;
            }

            for (int i = gridContainer.childCount - 1; i >= 0; i--)
            {
                Transform child = gridContainer.GetChild(i);
                if (child == pieceMarker || child == position1MarkPointer || !child.name.StartsWith("GridItem_", StringComparison.Ordinal))
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(child.gameObject);
                }
                else
                {
                    DestroyImmediate(child.gameObject);
                }
            }
        }

        private Sequence CreateSingleStepSequence(int targetIndex)
        {
            Sequence sequence = DOTween.Sequence();
            if (targetIndex < 0 || targetIndex >= itemAnchors.Count)
            {
                return sequence;
            }

            SyncGridItemHighlight(-1);
            Vector2 targetPosition = itemAnchors[targetIndex];
            Tween followTween = CreateFocusTween(targetPosition, Mathf.Max(stepMoveDuration, followStepDuration));
            if (followTween != null)
            {
                sequence.Append(followTween);
            }

            sequence.AppendCallback(() =>
            {
                CurrentTileIndex = targetIndex;
                SyncGridItemHighlight(targetIndex);
                PlayTileLandingFeedback(targetIndex);
                PlayPointerFeedback();
                TravelStepLanded?.Invoke(CurrentTileIndex, GetGridItem(CurrentTileIndex));
            });
            return sequence;
        }

        private void ConfigureBoardViewport()
        {
            if (chessboardPanel == null || gridContainer == null)
            {
                return;
            }

            Vector2 itemSize = ResolveGridItemSize() * itemScale;
            UITableBoardLayout2D.Bounds2D bounds = UITableBoardLayout2D.CalculateBounds(itemAnchors);
            Vector2 viewportSize = chessboardPanel.rect.size;
            float horizontalFocusPadding = viewportSize.x;
            float boardWidth = bounds.Size.x + itemSize.x + horizontalFocusPadding * 2f + horizontalEdgePadding * 2f;
            float boardHeight = bounds.Size.y + itemSize.y + itemGap.y * 0.5f + boardPadding.y * 2f;
            Vector2 contentSize = new(
                Mathf.Max(boardWidth, viewportSize.x),
                Mathf.Max(boardHeight, viewportSize.y));

            if (boardContent != null)
            {
                boardContent.sizeDelta = contentSize;
            }

            gridContainer.sizeDelta = new Vector2(boardWidth, boardHeight);

            if (dragViewport != null)
            {
                dragViewport.Configure(chessboardPanel, boardContent);
                dragViewport.SetContentSize(contentSize);
            }

            position1MarkPointer ??= FindChildRect(chessboardPanel, "Position1MarkPointer");
            SyncBoardIndicator(CurrentTileIndex, true);
        }

        private void SyncBoardIndicator(int index, bool instant)
        {
            HideLegacyPieceMarker();
            if (itemAnchors.Count == 0)
            {
                return;
            }

            int resolvedIndex = Mathf.Clamp(index, 0, itemAnchors.Count - 1);
            SyncGridItemHighlight(resolvedIndex);
            FocusOnCell(resolvedIndex, instant);
        }

        private RectTransform GetGridItem(int index)
        {
            return index >= 0 && index < gridItems.Count ? gridItems[index] : null;
        }

        private MapCellDefinition GetCellDefinition(int index)
        {
            return index >= 0 && index < cellDefinitions.Count ? cellDefinitions[index] : null;
        }

        public MapCellDefinition GetCellDefinitionAt(int index) => GetCellDefinition(index);

        private void PlayTileLandingFeedback(int index)
        {
            RectTransform item = GetGridItem(index);
            if (item == null)
            {
                return;
            }

            item.DOKill();
            item.localScale = Vector3.one * itemScale;
            item.localRotation = Quaternion.identity;

            Sequence sequence = DOTween.Sequence();
            sequence.Append(item.DOScale(itemScale * 1.06f, 0.08f).SetEase(Ease.OutCubic));
            sequence.Join(item.DORotate(new Vector3(0f, 0f, -2.5f), 0.08f).SetEase(Ease.OutCubic));
            sequence.Append(item.DOScale(itemScale, 0.14f).SetEase(Ease.OutBack));
            sequence.Join(item.DORotate(Vector3.zero, 0.14f).SetEase(Ease.OutBack));

            if (TryFindGraphic(item, "UIGrid", out Graphic gridGraphic))
            {
                Color baseColor = gridGraphic.color;
                sequence.Join(TweenGraphicColor(gridGraphic, landedFlashColor, landedFlashDuration * 0.4f).SetEase(Ease.OutQuad));
                sequence.Append(TweenGraphicColor(gridGraphic, baseColor, landedFlashDuration * 0.6f).SetEase(Ease.InQuad));
            }

            if (TryFindGraphic(item, "Icon", out Graphic iconGraphic))
            {
                RectTransform iconRect = iconGraphic.rectTransform;
                iconRect.DOKill();
                iconRect.localScale = Vector3.one;
                sequence.Join(iconRect.DOPunchScale(new Vector3(0.12f, 0.12f, 0f), 0.18f, 5, 0.5f));
            }

            if (TryFindTMP(item, "LocationText", out TMPro.TMP_Text label))
            {
                RectTransform labelRect = label.rectTransform;
                labelRect.DOKill();
                labelRect.localScale = Vector3.one;
                sequence.Join(labelRect.DOPunchScale(new Vector3(0.08f, 0.08f, 0f), 0.18f, 4, 0.45f));
            }
        }

        private void HideLegacyPieceMarker()
        {
            if (pieceMarker != null && pieceMarker.gameObject.activeSelf)
            {
                pieceMarker.gameObject.SetActive(false);
            }
        }

        private void PlayPointerFeedback()
        {
            if (position1MarkPointer == null)
            {
                return;
            }

            position1MarkPointer.DOKill();
            position1MarkPointer.localScale = Vector3.one;
            position1MarkPointer.localRotation = Quaternion.identity;
            Sequence sequence = DOTween.Sequence();
            sequence.Append(position1MarkPointer.DOPunchScale(new Vector3(0.18f, 0.18f, 0f), 0.16f, 5, 0.5f));
            sequence.Join(position1MarkPointer.DOPunchRotation(new Vector3(0f, 0f, 7f), 0.16f, 6, 0.55f));
        }

        private void BindLever()
        {
            if (lever == null)
            {
                return;
            }

            lever.Pulled -= HandleLeverPulled;
            lever.Pulled += HandleLeverPulled;
        }

        private void UnbindLever()
        {
            if (lever != null)
            {
                lever.Pulled -= HandleLeverPulled;
            }
        }

        private void HandleLeverPulled()
        {
            LeverPulled?.Invoke();
            RollAndMove();
        }

        private void KillTableSequence()
        {
            tableSequence?.Kill();
            tableSequence = null;
        }

        private void KillFollowSequence()
        {
            followSequence?.Kill();
            followSequence = null;
        }

        private Vector2 ResolveGridItemSize()
        {
            if (gridItemPrefab != null)
            {
                return gridItemPrefab.rect.size;
            }

            RectTransform existingItem = GetGridItem(0);
            if (existingItem != null)
            {
                return existingItem.rect.size;
            }

            return new Vector2(216f, 272f);
        }

        private void FocusOnCell(int index, bool instant)
        {
            if (dragViewport == null || index < 0 || index >= itemAnchors.Count)
            {
                return;
            }

            Vector2 gridPoint = itemAnchors[index];
            if (gridContainer == null || boardContent == null)
            {
                dragViewport.FocusOnHorizontalLocalPoint(gridPoint.x, instant);
                return;
            }

            Vector3 worldPoint = gridContainer.TransformPoint(gridPoint);
            Vector2 contentLocalPoint = boardContent.InverseTransformPoint(worldPoint);
            float pointerLocalX = ResolvePointerViewportLocalX();
            dragViewport.FocusOnHorizontalLocalPoint(contentLocalPoint.x - pointerLocalX, instant);
        }

        private Tween CreateFocusTween(Vector2 gridContainerLocalPoint, float duration)
        {
            if (dragViewport == null || gridContainer == null || boardContent == null)
            {
                return null;
            }

            Vector3 worldPoint = gridContainer.TransformPoint(gridContainerLocalPoint);
            Vector2 contentLocalPoint = boardContent.InverseTransformPoint(worldPoint);
            float pointerLocalX = ResolvePointerViewportLocalX();
            return dragViewport.CreateHorizontalFocusTween(contentLocalPoint.x - pointerLocalX, duration);
        }

        private float ResolvePointerViewportLocalX()
        {
            if (position1MarkPointer == null || chessboardPanel == null)
            {
                return 0f;
            }

            Vector3 pointerWorld = position1MarkPointer.TransformPoint(position1MarkPointer.rect.center);
            Vector2 pointerViewportLocal = chessboardPanel.InverseTransformPoint(pointerWorld);
            return pointerViewportLocal.x;
        }

        private void BindTrainScroller()
        {
            if (boundGroundScroller == groundScroller && boundGroundScroller != null)
            {
                return;
            }

            if (boundGroundScroller != null)
            {
                if (groundContentController != null)
                {
                    groundContentController.RouteCellEntered -= HandleRouteCellEntered;
                }
                boundGroundScroller.CenterReached -= HandleGroundCenterReached;
                boundGroundScroller = null;
            }

            ResolveReferences();
            if (groundScroller == null)
            {
                return;
            }

            if (groundContentController == null)
            {
                return;
            }

            groundContentController.RouteCellEntered -= HandleRouteCellEntered;
            groundContentController.RouteCellEntered += HandleRouteCellEntered;
            groundScroller.CenterReached -= HandleGroundCenterReached;
            groundScroller.CenterReached += HandleGroundCenterReached;
            boundGroundScroller = groundScroller;
        }

        private void UnbindTrainScroller()
        {
            if (boundGroundScroller == null)
            {
                return;
            }

            if (groundContentController != null)
            {
                groundContentController.RouteCellEntered -= HandleRouteCellEntered;
            }
            if (boundGroundScroller != null)
            {
                boundGroundScroller.CenterReached -= HandleGroundCenterReached;
            }
            boundGroundScroller = null;
        }

        private void HandleRouteCellEntered()
        {
            if (!IsBusy || waitingForCenterStop || pendingTravelSteps <= 0 || gridItems.Count == 0)
            {
                return;
            }

            if (routeStepInProgress)
            {
                return;
            }

            if (routeTravelActive && pendingRouteTileIndices.Count == 0)
            {
                CompleteTravel();
                return;
            }

            int targetIndex = pendingRouteTileIndices.Count > 0
                ? pendingRouteTileIndices.Dequeue()
                : Mathf.Min(CurrentTileIndex + 1, gridItems.Count - 1);
            bool finalRouteStep = routeTravelActive && pendingRouteTileIndices.Count == 0;
            if (targetIndex == CurrentTileIndex)
            {
                CompleteTravel();
                return;
            }

            routeStepInProgress = true;
            KillFollowSequence();
            followSequence = CreateSingleStepSequence(targetIndex);
            if (followSequence == null)
            {
                SyncGridItemHighlight(-1);
                CurrentTileIndex = targetIndex;
                SyncGridItemHighlight(targetIndex);
                PlayTileLandingFeedback(targetIndex);
                PlayPointerFeedback();
                pendingTravelSteps = Mathf.Max(0, pendingTravelSteps - 1);
                routeStepInProgress = false;
                if (pendingTravelSteps <= 0)
                {
                    CompleteTravel();
                }
                return;
            }

            followSequence.OnComplete(() =>
            {
                pendingTravelSteps = finalRouteStep
                    ? 0
                    : Mathf.Max(0, pendingTravelSteps - 1);
                routeStepInProgress = false;
                if (pendingTravelSteps <= 0)
                {
                    CompleteTravel();
                }
            });
        }

        private void BeginTravel(int steps)
        {
            ResolveReferences();
            BindTrainScroller();

            pendingTravelSteps = Mathf.Max(0, steps);
            waitingForCenterStop = false;
            if (pendingTravelSteps <= 0)
            {
                FinalizeTravel();
                return;
            }

            if (groundScroller != null)
            {
                groundScroller.CancelPauseAtCenterRequest();
                groundScroller.SetScrollSpeed(ResolveBoardTravelScrollSpeed());
                groundScroller.Resume();
                return;
            }

            FinalizeTravel();
        }

        private void CompleteTravel()
        {
            if (waitingForCenterStop)
            {
                return;
            }

            pendingTravelSteps = 0;
            pendingRouteTileIndices.Clear();
            routeStepInProgress = false;
            if (groundScroller != null)
            {
                waitingForCenterStop = true;
                groundScroller.RequestPauseAtCenter();
                return;
            }

            FinalizeTravel();
        }

        private void HandleGroundCenterReached()
        {
            if (!waitingForCenterStop)
            {
                return;
            }

            waitingForCenterStop = false;
            groundScroller?.CancelPauseAtCenterRequest();
            FinalizeTravel();
        }

        private float ResolveBoardTravelScrollSpeed()
        {
            if (boardTravelScrollSpeed > 0.001f)
            {
                return boardTravelScrollSpeed;
            }

            return groundScroller != null && groundScroller.ScrollSpeed > 0.001f
                ? groundScroller.ScrollSpeed
                : 6f;
        }

        private void FinalizeTravel()
        {
            pendingRouteTileIndices.Clear();
            routeTravelActive = false;
            routeStepInProgress = false;
            IsBusy = false;
            lever?.ReleaseToMin();
            lever?.SetInteractable(true);
            TileLanded?.Invoke(CurrentTileIndex, GetGridItem(CurrentTileIndex));
        }
        private static Tween TweenGraphicColor(Graphic target, Color endValue, float duration)
        {
            return DOTween.To(
                () => target != null ? target.color : endValue,
                value =>
                {
                    if (target != null)
                    {
                        target.color = value;
                    }
                },
                endValue,
                duration);
        }

        private static void DisableRaycastTargets(RectTransform root)
        {
            if (root == null)
            {
                return;
            }

            Graphic[] graphics = root.GetComponentsInChildren<Graphic>(true);
            for (int i = 0; i < graphics.Length; i++)
            {
                graphics[i].raycastTarget = false;
            }
        }

        private static bool TryFindGraphic(RectTransform root, string childName, out Graphic graphic)
        {
            graphic = null;
            Transform child = root.Find(childName);
            if (child == null)
            {
                return false;
            }

            graphic = child.GetComponent<Graphic>();
            return graphic != null;
        }

        private static bool TryFindTMP(RectTransform root, string childName, out TMPro.TMP_Text text)
        {
            text = null;
            Transform child = root.Find(childName);
            if (child == null)
            {
                return false;
            }

            text = child.GetComponent<TMPro.TMP_Text>();
            return text != null;
        }

        private void SyncGridItemHighlight(int activeIndex)
        {
            for (int i = 0; i < gridItems.Count; i++)
            {
                UIBloom2D bloom = FindGridItemBloom(GetGridItem(i));
                if (bloom != null)
                {
                    bloom.SetEmit(i == activeIndex);
                }
            }
        }

        private static UIBloom2D FindGridItemBloom(RectTransform item)
        {
            if (item == null)
            {
                return null;
            }

            Transform glowMask = item.Find("GlowMask");
            if (glowMask != null)
            {
                UIBloom2D glowBloom = glowMask.GetComponent<UIBloom2D>();
                if (glowBloom != null)
                {
                    return glowBloom;
                }
            }

            Transform background = item.Find("BackGround");
            if (background != null)
            {
                UIBloom2D backgroundBloom = background.GetComponent<UIBloom2D>();
                if (backgroundBloom != null)
                {
                    return backgroundBloom;
                }
            }

            return item.GetComponentInChildren<UIBloom2D>(true);
        }

        private void SyncGroundRouteSequence()
        {
            if (!Application.isPlaying || groundContentController == null)
            {
                return;
            }

            if (cellDefinitions.Count == 0)
            {
                groundContentController.StopRouteSequence();
                return;
            }

            groundContentController.StartRouteSequence(cellDefinitions);
        }
}
}
