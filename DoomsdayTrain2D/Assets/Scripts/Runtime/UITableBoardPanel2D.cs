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
        [SerializeField] private RectTransform pieceMarker;
        [SerializeField] private RectTransform pieceLiftRoot;
        [SerializeField] private UITableSlotEngineView2D slotEngine;
        [SerializeField] private UITableLever2D lever;

        [Header("Tuning")]
        [SerializeField] private UITableTuningConfig2D tuningConfig;

        [Header("Board")]
        [SerializeField, Min(8)] private int gridItemCount = 24;
        [SerializeField, Min(2)] private int leftColumnCount = 7;
        [SerializeField, Min(2)] private int topRowCount = 5;
        [SerializeField, Min(2)] private int rightColumnCount = 7;
        [SerializeField, Min(2)] private int bottomRowCount = 5;
        [SerializeField, Min(0.1f)] private float itemScale = 1f;
        [SerializeField] private Vector2 itemGap = new(64f, 64f);
        [SerializeField] private Vector2 pieceOffset = new(0f, 42f);
        [SerializeField, Min(0f)] private Vector2 boardPadding = new(260f, 260f);
        [SerializeField, Min(0f)] private float horizontalEdgePadding = 24f;

        [Header("Movement")]
        [SerializeField, Min(0.01f)] private float stepMoveDuration = 0.22f;
        [SerializeField, Min(0.01f)] private float stepLiftDuration = 0.075f;
        [SerializeField, Min(0f)] private float liftDistance = 24f;
        [SerializeField, Min(0f)] private float followStepDuration = 0.16f;
        [SerializeField, Min(0.01f)] private float boardTravelScrollSpeed = 10f;
        [SerializeField] private Vector3 landingPunchScale = new(0.12f, 0.12f, 0f);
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
        private Tween tableSequence;
        private Sequence followSequence;
        private int pendingTravelSteps;
        private bool waitingForCenterStop;
        private Vector2 defaultPieceLiftPosition;
        private bool initialized;
        private GroundChunkScroller2D groundScroller;
        private GroundChunkScroller2D boundGroundScroller;
        public event Action<int, RectTransform> TileLanded;
        public int CurrentTileIndex { get; private set; }
        public bool IsBusy { get; private set; }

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
        }

        private void Start()
        {
            ApplyTuningConfig();
            Initialize();
            ConfigureBoardViewport();
            PlacePiece(CurrentTileIndex, true);
        }

        private void OnDisable()
        {
            KillTableSequence();
            KillFollowSequence();
            UnbindLever();
            UnbindTrainScroller();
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
            pendingTravelSteps = 0;

            tableSequence = slotEngine.PlayRoll(results, () => BeginTravel(steps));
            tableSequence.OnKill(() => tableSequence = null);
        }

        [ContextMenu("Refresh Board")]
        public void RefreshBoard()
        {
            ApplyTuningConfig();
            ResolveReferences();
            BuildBoard();
            ConfigureBoardViewport();
            PlacePiece(CurrentTileIndex, true);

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
            pieceLiftRoot ??= FindChildRect(pieceMarker, "PieceVisual");
            pieceLiftRoot ??= pieceMarker;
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
            groundContentController ??= RuntimeSceneRefs2D.Existing != null && RuntimeSceneRefs2D.Existing.GroundContentController != null
                ? RuntimeSceneRefs2D.Existing.GroundContentController
                : FindObjectOfType<GroundChunkContentController2D>(true);
            groundScroller ??= RuntimeSceneRefs2D.Existing != null && RuntimeSceneRefs2D.Existing.GroundScroller != null
                ? RuntimeSceneRefs2D.Existing.GroundScroller
                : FindObjectOfType<GroundChunkScroller2D>(true);

            if (pieceLiftRoot != null)
            {
                defaultPieceLiftPosition = pieceLiftRoot.anchoredPosition;
            }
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
            pieceOffset = tuningConfig.pieceOffset;
            boardPadding = tuningConfig.boardPadding;
            horizontalEdgePadding = tuningConfig.horizontalEdgePadding;
            stepMoveDuration = tuningConfig.stepMoveDuration;
            stepLiftDuration = tuningConfig.stepLiftDuration;
            liftDistance = tuningConfig.liftDistance;
            followStepDuration = tuningConfig.followStepDuration;
            boardTravelScrollSpeed = tuningConfig.boardTravelScrollSpeed;
            landingPunchScale = tuningConfig.landingPunchScale;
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

            if (pieceMarker != null)
            {
                pieceMarker.SetAsLastSibling();
            }

            ApplyTableConfig();
            SyncGroundRouteSequence();

            ConfigureBoardViewport();
            CurrentTileIndex = Mathf.Clamp(CurrentTileIndex, 0, Mathf.Max(0, gridItems.Count - 1));
            PlacePiece(CurrentTileIndex, true);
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
                if (child == pieceMarker || !child.name.StartsWith("GridItem_", StringComparison.Ordinal))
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
            if (pieceMarker == null || targetIndex < 0 || targetIndex >= itemAnchors.Count)
            {
                return sequence;
            }

            Vector2 targetPosition = itemAnchors[targetIndex] + pieceOffset;
            sequence.Append(TweenAnchorPosition(pieceLiftRoot, defaultPieceLiftPosition + Vector2.up * liftDistance, stepLiftDuration).SetEase(Ease.OutCubic));
            sequence.Join(TweenAnchorPosition(pieceMarker, targetPosition, stepMoveDuration).SetEase(Ease.InOutSine));

            Tween followTween = CreateFocusTween(targetPosition, followStepDuration);
            if (followTween != null)
            {
                sequence.Join(followTween);
            }

            sequence.Append(TweenAnchorPosition(pieceLiftRoot, defaultPieceLiftPosition, stepLiftDuration).SetEase(Ease.InCubic));
            sequence.AppendCallback(() =>
            {
                CurrentTileIndex = targetIndex;
                PlayTileLandingFeedback(targetIndex);
            });
            sequence.Append(pieceMarker.DOPunchScale(landingPunchScale, 0.12f, 5, 0.45f));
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
            float boardWidth = bounds.Size.x + itemSize.x + horizontalEdgePadding * 2f;
            float boardHeight = bounds.Size.y + itemSize.y + itemGap.y * 0.5f + Mathf.Abs(pieceOffset.y) + liftDistance + boardPadding.y * 2f;
            Vector2 viewportSize = chessboardPanel.rect.size;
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
                dragViewport.CenterHorizontally();
            }
        }

        private void PlacePiece(int index, bool instant)
        {
            if (pieceMarker == null || itemAnchors.Count == 0)
            {
                return;
            }

            int resolvedIndex = Mathf.Clamp(index, 0, itemAnchors.Count - 1);
            pieceMarker.anchoredPosition = itemAnchors[resolvedIndex] + pieceOffset;
            pieceMarker.localScale = Vector3.one;
            if (pieceLiftRoot != null)
            {
                pieceLiftRoot.anchoredPosition = defaultPieceLiftPosition;
            }

            FocusOnPiece(instant);
        }

        private RectTransform GetGridItem(int index)
        {
            return index >= 0 && index < gridItems.Count ? gridItems[index] : null;
        }

        private MapCellDefinition GetCellDefinition(int index)
        {
            return index >= 0 && index < cellDefinitions.Count ? cellDefinitions[index] : null;
        }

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

        private void FocusOnPiece(bool instant)
        {
            if (dragViewport == null || pieceMarker == null)
            {
                return;
            }

            Vector3 worldPoint = pieceMarker.TransformPoint(pieceMarker.rect.center);
            Vector2 contentLocalPoint = boardContent != null
                ? boardContent.InverseTransformPoint(worldPoint)
                : (Vector2)pieceMarker.anchoredPosition;
            dragViewport.FocusOnHorizontalLocalPoint(contentLocalPoint.x, instant);
        }

        private Tween CreateFocusTween(Vector2 gridContainerLocalPoint, float duration)
        {
            if (dragViewport == null || gridContainer == null || boardContent == null)
            {
                return null;
            }

            Vector3 worldPoint = gridContainer.TransformPoint(gridContainerLocalPoint);
            Vector2 contentLocalPoint = boardContent.InverseTransformPoint(worldPoint);
            return dragViewport.CreateHorizontalFocusTween(contentLocalPoint.x, duration);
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
            if (!IsBusy || pendingTravelSteps <= 0 || gridItems.Count == 0)
            {
                return;
            }

            int targetIndex = Mathf.Min(CurrentTileIndex + 1, gridItems.Count - 1);
            if (targetIndex == CurrentTileIndex)
            {
                CompleteTravel();
                return;
            }

            KillFollowSequence();
            followSequence = CreateSingleStepSequence(targetIndex);
            if (followSequence == null)
            {
                CurrentTileIndex = targetIndex;
                pendingTravelSteps = Mathf.Max(0, pendingTravelSteps - 1);
                if (pendingTravelSteps <= 0)
                {
                    CompleteTravel();
                }
                return;
            }

            followSequence.OnComplete(() =>
            {
                pendingTravelSteps = Mathf.Max(0, pendingTravelSteps - 1);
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
                RuntimeAudioSystem2D.SetRailwayMoving(true);
                RuntimeAudioSystem2D.SetRailwaySpeed(1f);
                return;
            }

            FinalizeTravel();
        }

        private void CompleteTravel()
        {
            pendingTravelSteps = 0;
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
            RuntimeAudioSystem2D.SetRailwayMoving(false);
            RuntimeAudioSystem2D.SetRailwaySpeed(0f);
            IsBusy = false;
            lever?.ReleaseToMin();
            lever?.SetInteractable(true);
            TileLanded?.Invoke(CurrentTileIndex, GetGridItem(CurrentTileIndex));
        }









        private static Tween TweenAnchorPosition(RectTransform target, Vector2 endValue, float duration)
        {
            return DOTween.To(
                () => target != null ? target.anchoredPosition : endValue,
                value =>
                {
                    if (target != null)
                    {
                        target.anchoredPosition = value;
                    }
                },
                endValue,
                duration);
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
