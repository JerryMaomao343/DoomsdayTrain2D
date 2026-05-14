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
        [SerializeField] private Vector3 landingPunchScale = new(0.12f, 0.12f, 0f);
        [SerializeField, Min(0f)] private float landedFlashDuration = 0.18f;
        [SerializeField] private Color landedFlashColor = new(1f, 0.96f, 0.72f, 1f);

        private readonly List<RectTransform> gridItems = new();
        private readonly List<Vector2> itemAnchors = new();
        private Sequence tableSequence;
        private Vector2 defaultPieceLiftPosition;
        private bool initialized;
        public event Action<int, RectTransform> TileLanded;
        public int CurrentTileIndex { get; private set; }
        public bool IsBusy { get; private set; }

        private void Awake()
        {
            Initialize();
        }

        private void OnEnable()
        {
            Initialize();
            BindLever();
            ConfigureBoardViewport();
        }

        private void Start()
        {
            Initialize();
            ConfigureBoardViewport();
            PlacePiece(CurrentTileIndex, true);
        }

        private void OnDisable()
        {
            KillTableSequence();
            UnbindLever();
            if (lever != null)
            {
                lever.SetInteractable(true);
            }

            IsBusy = false;
        }

        private void OnDestroy()
        {
            KillTableSequence();
            UnbindLever();
        }

        private void OnValidate()
        {
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!initialized)
            {
                return;
            }

            ConfigureBoardViewport();
            PlacePiece(CurrentTileIndex, true);
        }

        public void RollAndMove()
        {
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

            tableSequence = DOTween.Sequence();
            tableSequence.Append(slotEngine.PlayRoll(results));
            tableSequence.Append(CreateMoveSequence(steps));
            tableSequence.OnComplete(() =>
            {
                IsBusy = false;
                lever?.ReleaseToMin();
                lever?.SetInteractable(true);
                TileLanded?.Invoke(CurrentTileIndex, GetGridItem(CurrentTileIndex));
            });
            tableSequence.OnKill(() => tableSequence = null);
        }

        [ContextMenu("Refresh Board")]
        public void RefreshBoard()
        {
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

            ResolveReferences();
            BuildBoard();
            BindLever();
            initialized = true;
        }

        private void ResolveReferences()
        {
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
            lever ??= GetComponentInChildren<UITableLever2D>(true);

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

        private void BuildBoard()
        {
            if (gridContainer == null)
            {
                return;
            }

            ClearGeneratedItems();
            gridItems.Clear();
            itemAnchors.Clear();

            List<Vector2> positions = BuildLoopPositions();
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

        private List<Vector2> BuildLoopPositions()
        {
            List<Vector2> positions = new(Mathf.Max(8, gridItemCount));
            int targetCount = Mathf.Max(8, gridItemCount);
            Vector2 itemSize = ResolveGridItemSize() * itemScale;
            Vector2 verticalStep = new(itemSize.x + itemGap.x, 0f);
            Vector2 horizontalStep = new(0f, itemSize.y + itemGap.y);
            Vector2 origin = new(
                -((leftColumnCount - 1) * verticalStep.x) * 0.5f,
                -((topRowCount - 1) * horizontalStep.y) * 0.5f);

            AppendSegment(positions, origin, verticalStep, leftColumnCount, true, targetCount);
            AppendSegment(positions, origin + verticalStep * (leftColumnCount - 1), horizontalStep, topRowCount, false, targetCount);
            AppendSegment(positions, origin + verticalStep * (leftColumnCount - 1) + horizontalStep * (topRowCount - 1), -verticalStep, rightColumnCount, false, targetCount);
            AppendSegment(positions, origin + horizontalStep * (topRowCount - 1), -horizontalStep, bottomRowCount, false, targetCount);

            while (positions.Count < targetCount && positions.Count > 0)
            {
                positions.Add(positions[positions.Count % positions.Count]);
            }

            return CenterPositions(positions);
        }

        private static void AppendSegment(List<Vector2> positions, Vector2 start, Vector2 step, int count, bool includeFirst, int targetCount)
        {
            if (count <= 0 || positions.Count >= targetCount)
            {
                return;
            }

            int begin = includeFirst ? 0 : 1;
            for (int i = begin; i < count && positions.Count < targetCount; i++)
            {
                positions.Add(start + step * i);
            }
        }

        private static List<Vector2> CenterPositions(List<Vector2> positions)
        {
            if (positions.Count == 0)
            {
                return positions;
            }

            Vector2 min = positions[0];
            Vector2 max = positions[0];
            for (int i = 1; i < positions.Count; i++)
            {
                min = Vector2.Min(min, positions[i]);
                max = Vector2.Max(max, positions[i]);
            }

            Vector2 center = (min + max) * 0.5f;
            for (int i = 0; i < positions.Count; i++)
            {
                positions[i] -= center;
            }

            return positions;
        }

        private Sequence CreateMoveSequence(int steps)
        {
            Sequence sequence = DOTween.Sequence();
            for (int i = 0; i < steps; i++)
            {
                int targetIndex = gridItems.Count == 0
                    ? 0
                    : WrapIndex(CurrentTileIndex - i - 1, gridItems.Count);
                sequence.Append(CreateSingleStepSequence(targetIndex));
            }

            return sequence;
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
            Bounds2D bounds = CalculateLayoutBounds();
            float boardWidth = bounds.Size.x + itemSize.x + horizontalEdgePadding * 2f;
            float boardHeight = bounds.Size.y + itemSize.y + Mathf.Abs(pieceOffset.y) + liftDistance + boardPadding.y * 2f;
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

        private static int WrapIndex(int value, int count)
        {
            if (count <= 0)
            {
                return 0;
            }

            int wrapped = value % count;
            return wrapped < 0 ? wrapped + count : wrapped;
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

        private Bounds2D CalculateLayoutBounds()
        {
            if (itemAnchors.Count == 0)
            {
                return new Bounds2D(Vector2.zero, Vector2.zero);
            }

            Vector2 min = itemAnchors[0];
            Vector2 max = itemAnchors[0];
            for (int i = 1; i < itemAnchors.Count; i++)
            {
                min = Vector2.Min(min, itemAnchors[i]);
                max = Vector2.Max(max, itemAnchors[i]);
            }

            return new Bounds2D(min, max);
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

        private readonly struct Bounds2D
        {
            public Bounds2D(Vector2 min, Vector2 max)
            {
                Min = min;
                Max = max;
            }

            public Vector2 Min { get; }
            public Vector2 Max { get; }
            public Vector2 Size => Max - Min;
        }
    }
}
