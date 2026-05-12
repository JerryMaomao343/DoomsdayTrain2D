using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class WorldMapPanel2D : MonoBehaviour
    {
        private sealed class MarkerBinding
        {
            public WorldMapLocationNode2D node;
            public RectTransform rectTransform;
            public Button button;
            public CanvasGroup canvasGroup;
            public Image buttonImage;
            public Image edgeBackgroundImage;
            public Image iconImage;
            public Sprite defaultIcon;
            public Sprite displayedIcon;
            public Tween iconTween;
            public Tween clickTween;
            public TMP_Text label;
            public UnityAction clickAction;
        }

        private readonly struct MapConnection : IWorldMapConnection2D
        {
            private readonly WorldMapLocationNode2D from;
            private readonly WorldMapLocationNode2D to;
            private readonly float moveDuration;
            private readonly GameObject routeChunkPrefab;

            public MapConnection(WorldMapLocationNode2D from, WorldMapLocationNode2D to, float moveDuration, GameObject routeChunkPrefab)
            {
                this.from = from;
                this.to = to;
                this.moveDuration = Mathf.Max(0.05f, moveDuration);
                this.routeChunkPrefab = routeChunkPrefab;
            }

            public float MoveDuration => moveDuration;
            public GameObject RouteChunkPrefab => routeChunkPrefab;

            public WorldMapLocationNode2D GetOther(WorldMapLocationNode2D node)
            {
                if (node == null)
                {
                    return null;
                }

                if (node == from)
                {
                    return to;
                }

                return node == to ? from : null;
            }

            public bool Matches(WorldMapLocationNode2D a, WorldMapLocationNode2D b)
            {
                return a != null
                    && b != null
                    && (a == from && b == to || a == to && b == from);
            }

            public bool MatchesDirection(WorldMapLocationNode2D a, WorldMapLocationNode2D b)
            {
                return a != null && b != null && a == from && b == to;
            }
        }

        [Header("References")]
        [SerializeField] private GroundChunkContentController2D groundContentController;
        [SerializeField] private TrainRuntimeController2D trainController;
        [SerializeField] private UIInformationBanner2D informationBanner;
        [SerializeField] private UILocationConfirmPanel2D locationConfirmPanel;
        [SerializeField] private RectTransform mapRoot;
        [SerializeField] private RectTransform trainMarkerPrefab;

        [Header("Marker Visuals")]
        [SerializeField] private Sprite lockedIcon;
        [FormerlySerializedAs("visitedButtonColor")]
        [SerializeField] private Color unlockedButtonColor = FromRgb(0xB2, 0xB2, 0xB2);
        [SerializeField] private Color lockedButtonColor = FromRgb(0x4D, 0x4D, 0x4D);
        [FormerlySerializedAs("reachableEdgeColor")]
        [SerializeField] private Color visitedEdgeColor = Color.white;
        [SerializeField] private Color currentEdgeColor = FromRgb(0xFF, 0xC5, 0x2D);
        [SerializeField, Min(0.01f)] private float currentMarkerScale = 1.12f;
        [SerializeField, Min(0f)] private float iconFadeDuration = 0.15f;
        [SerializeField, Min(1f)] private float markerClickBounceScale = 1.08f;
        [SerializeField, Min(0.01f)] private float markerClickBounceUpDuration = 0.08f;
        [SerializeField, Min(0.01f)] private float markerClickBounceDownDuration = 0.12f;

        private readonly Dictionary<WorldMapLocationNode2D, MarkerBinding> markerByNode = new();
        private readonly List<MapConnection> connections = new();
        private readonly HashSet<WorldMapLocationNode2D> unlockedLocations = new();
        private readonly HashSet<WorldMapLocationNode2D> visitedLocations = new();
        private RectTransform trainMarker;
        private WorldMapLocationNode2D currentLocation;
        private WorldMapLocationNode2D pendingTargetLocation;
        private Sequence trainMoveSequence;
        private bool built;
        private bool routeMoving;

        public string CurrentLocationId => currentLocation != null ? currentLocation.Id : string.Empty;
        public bool IsRouteMoving => routeMoving;

        private static Color FromRgb(byte r, byte g, byte b)
        {
            return new Color32(r, g, b, 255);
        }

        private void Reset()
        {
            AutoBind();
        }

        private void Awake()
        {
            AutoBind();
            Build();
        }

        private void OnEnable()
        {
            Build();
            RefreshVisuals();
        }

        private void OnDestroy()
        {
            trainMoveSequence?.Kill();
            KillIconTweens();
        }

        public void SetTravelController(GroundChunkContentController2D controller)
        {
            groundContentController = controller;
        }

        public void SetTrainController(TrainRuntimeController2D controller)
        {
            trainController = controller;
        }

        public void SetInformationBanner(UIInformationBanner2D banner)
        {
            informationBanner = banner;
        }

        public void SetLocationConfirmPanel(UILocationConfirmPanel2D panel)
        {
            locationConfirmPanel = panel;
        }

        public void Refresh()
        {
            Build();
            RefreshVisuals();
        }

        public void HideLocationConfirm()
        {
            if (locationConfirmPanel != null)
            {
                locationConfirmPanel.Hide();
            }

            pendingTargetLocation = null;
        }

        public void Build()
        {
            if (built)
            {
                return;
            }

            AutoBind();
            if (mapRoot == null)
            {
                mapRoot = transform as RectTransform;
            }

            ClearRuntimeObjects();
            KillIconTweens();
            markerByNode.Clear();
            connections.Clear();
            unlockedLocations.Clear();
            visitedLocations.Clear();
            pendingTargetLocation = null;

            WorldMapLocationNode2D[] nodes = mapRoot.GetComponentsInChildren<WorldMapLocationNode2D>(true);

            currentLocation = ResolveInitialLocation(nodes);
            for (int i = 0; i < nodes.Length; i++)
            {
                WorldMapLocationNode2D node = nodes[i];
                if (node == null || string.IsNullOrWhiteSpace(node.Id))
                {
                    continue;
                }

                if (node.InitiallyUnlocked || node == currentLocation)
                {
                    unlockedLocations.Add(node);
                }

                BindMarker(node);
            }

            BuildConnections(nodes);

            if (currentLocation != null)
            {
                unlockedLocations.Add(currentLocation);
                visitedLocations.Add(currentLocation);
                UnlockAdjacent(currentLocation);
                ApplyCurrentLocationGround(currentLocation);
            }

            CreateTrainMarker();
            RefreshVisuals();
            built = true;
        }

        private WorldMapLocationNode2D ResolveInitialLocation(WorldMapLocationNode2D[] nodes)
        {
            if (nodes == null || nodes.Length == 0)
            {
                return null;
            }

            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] != null && nodes[i].InitialCurrent)
                {
                    return nodes[i];
                }
            }

            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] != null && nodes[i].InitiallyUnlocked)
                {
                    return nodes[i];
                }
            }

            return nodes[0];
        }

        private void BindMarker(WorldMapLocationNode2D node)
        {
            RectTransform marker = node.RectTransform;
            if (marker == null)
            {
                return;
            }

            MarkerBinding binding = new()
            {
                node = node,
                rectTransform = marker,
                button = marker.GetComponent<Button>() ?? marker.gameObject.AddComponent<Button>(),
                canvasGroup = marker.GetComponent<CanvasGroup>() ?? marker.gameObject.AddComponent<CanvasGroup>(),
                buttonImage = marker.Find("Btn")?.GetComponent<Image>(),
                edgeBackgroundImage = marker.Find("EdgeBackground")?.GetComponent<Image>(),
                iconImage = marker.Find("Icon")?.GetComponent<Image>(),
                label = marker.GetComponentInChildren<TMP_Text>(true)
            };

            WorldMapLocationNode2D capturedNode = node;
            binding.clickAction = () => HandleLocationClicked(capturedNode);
            binding.button.onClick.RemoveListener(binding.clickAction);
            binding.button.onClick.AddListener(binding.clickAction);

            if (binding.label != null)
            {
                binding.label.text = node.DisplayName;
            }

            if (binding.iconImage != null && node.Icon != null)
            {
                binding.iconImage.sprite = node.Icon;
            }

            binding.defaultIcon = binding.iconImage != null ? binding.iconImage.sprite : null;
            binding.displayedIcon = binding.defaultIcon;
            markerByNode[node] = binding;
        }

        private void HandleLocationClicked(WorldMapLocationNode2D target)
        {
            if (routeMoving
                || target == null
                || !unlockedLocations.Contains(target)
                || target == currentLocation)
            {
                return;
            }

            List<WorldMapLocationNode2D> route = FindUnlockedRoute(currentLocation, target);
            if (route == null || route.Count < 2)
            {
                return;
            }

            RuntimeAudioSystem2D.PlayUiClick();
            pendingTargetLocation = target;
            if (markerByNode.TryGetValue(target, out MarkerBinding binding) && binding.rectTransform != null)
            {
                PlayMarkerClickBounce(binding, () => ShowLocationConfirm(route));
            }
            else
            {
                ShowLocationConfirm(route);
            }
        }

        private void ShowLocationConfirm(List<WorldMapLocationNode2D> route)
        {
            UILocationConfirmPanel2D panel = ResolveLocationConfirmPanel();
            if (panel == null)
            {
                Debug.LogWarning("UILocationConfirmPanel2D is missing, travel was blocked.");
                return;
            }

            WorldMapLocationNode2D target = pendingTargetLocation;
            string fromName = currentLocation != null ? currentLocation.DisplayName : string.Empty;
            string toName = target != null ? target.DisplayName : string.Empty;
            float totalDuration = CalculateRouteDuration(route);
            panel.Show(fromName, toName, $"\u65f6\u95f4\uff1a{FormatTravelTime(totalDuration)}", () =>
            {
                if (pendingTargetLocation == null)
                {
                    return;
                }

                WorldMapLocationNode2D confirmedTarget = pendingTargetLocation;
                pendingTargetLocation = null;
                List<WorldMapLocationNode2D> confirmedRoute = FindUnlockedRoute(currentLocation, confirmedTarget);
                if (confirmedRoute != null && confirmedRoute.Count >= 2)
                {
                    MoveAlongRoute(confirmedRoute);
                }
            });
        }

        private void MoveAlongRoute(List<WorldMapLocationNode2D> route)
        {
            trainMoveSequence?.Kill();
            routeMoving = true;
            ResolveTrainController()?.StartTravel();
            trainMoveSequence = DOTween.Sequence();

            for (int i = 0; i < route.Count - 1; i++)
            {
                WorldMapLocationNode2D from = route[i];
                WorldMapLocationNode2D to = route[i + 1];
                bool finalStop = i == route.Count - 2;
                if (!TryFindConnection(from, to, out MapConnection connection))
                {
                    continue;
                }

                trainMoveSequence.AppendCallback(() => ApplyRouteGround(connection));
                trainMoveSequence.Append(CreateTrainMoveTween(to.AnchoredPosition, connection.MoveDuration).SetEase(Ease.Linear));
                trainMoveSequence.AppendCallback(() => ArriveAtLocation(to, finalStop));
            }

            trainMoveSequence.OnComplete(() =>
            {
                routeMoving = false;
                RefreshVisuals();
            });
        }

        private void ArriveAtLocation(WorldMapLocationNode2D location, bool finalStop)
        {
            currentLocation = location;
            if (location == null)
            {
                return;
            }

            visitedLocations.Add(location);
            UnlockAdjacent(location);
            RefreshVisuals();
            if (finalStop)
            {
                ApplyDestinationGround(location);
                TrainRuntimeController2D resolvedTrainController = ResolveTrainController();
                if (resolvedTrainController != null)
                {
                    resolvedTrainController.BeginDestinationArrival(() =>
                    {
                        ResolveInformationBanner()?.ShowMessage($"\u5df2\u62b5\u8fbe\uff1a{location.DisplayName}");
                    });
                }
                else
                {
                    ResolveInformationBanner()?.ShowMessage($"\u5df2\u62b5\u8fbe\uff1a{location.DisplayName}");
                }
            }
        }

        private void ApplyCurrentLocationGround(WorldMapLocationNode2D location)
        {
            if (location == null || location.GroundChunkPrefab == null)
            {
                return;
            }

            if (groundContentController == null)
            {
                RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
                groundContentController = refs != null && refs.GroundContentController != null
                    ? refs.GroundContentController
                    : FindObjectOfType<GroundChunkContentController2D>(true);
            }

            groundContentController?.SetCurrentLocationChunk(location.GroundChunkPrefab, location.BiomeKey);
        }

        private void ApplyRouteGround(MapConnection connection)
        {
            if (connection.RouteChunkPrefab == null)
            {
                return;
            }

            if (groundContentController == null)
            {
                RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
                groundContentController = refs != null && refs.GroundContentController != null
                    ? refs.GroundContentController
                    : FindObjectOfType<GroundChunkContentController2D>(true);
            }

            groundContentController?.SetRouteChunk(connection.RouteChunkPrefab);
        }

        private void ApplyDestinationGround(WorldMapLocationNode2D location)
        {
            if (location == null || location.GroundChunkPrefab == null)
            {
                return;
            }

            if (groundContentController == null)
            {
                RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
                groundContentController = refs != null && refs.GroundContentController != null
                    ? refs.GroundContentController
                    : FindObjectOfType<GroundChunkContentController2D>(true);
            }

            groundContentController?.SetNextMainChunk(location.GroundChunkPrefab, location.BiomeKey, location.DisplayName);
        }

        private Tween CreateTrainMoveTween(Vector2 targetPosition, float duration)
        {
            return DOTween.To(
                () => trainMarker != null ? trainMarker.anchoredPosition : targetPosition,
                value =>
                {
                    if (trainMarker != null)
                    {
                        trainMarker.anchoredPosition = value;
                    }
                },
                targetPosition,
                duration);
        }

        private float CalculateRouteDuration(List<WorldMapLocationNode2D> route)
        {
            if (route == null || route.Count < 2)
            {
                return 0f;
            }

            float total = 0f;
            for (int i = 0; i < route.Count - 1; i++)
            {
                if (TryFindConnection(route[i], route[i + 1], out MapConnection connection))
                {
                    total += connection.MoveDuration;
                }
            }

            return total;
        }

        private static string FormatTravelTime(float totalDuration)
        {
            int seconds = Mathf.CeilToInt(Mathf.Max(0f, totalDuration));
            int minutes = seconds / 60;
            int remainder = seconds % 60;
            return minutes > 0 ? $"{minutes:0}:{remainder:00}" : $"{seconds:0}s";
        }

        private List<WorldMapLocationNode2D> FindUnlockedRoute(WorldMapLocationNode2D start, WorldMapLocationNode2D target)
        {
            return WorldMapRouteUtility2D.FindUnlockedRoute(start, target, connections, unlockedLocations);
        }

        private void BuildConnections(WorldMapLocationNode2D[] nodes)
        {
            if (nodes == null)
            {
                return;
            }

            Dictionary<WorldMapLocationDefinition2D, WorldMapLocationNode2D> nodeByDefinition = new();
            for (int i = 0; i < nodes.Length; i++)
            {
                WorldMapLocationNode2D node = nodes[i];
                if (node != null && node.Definition != null && !nodeByDefinition.ContainsKey(node.Definition))
                {
                    nodeByDefinition.Add(node.Definition, node);
                }
            }

            for (int i = 0; i < nodes.Length; i++)
            {
                WorldMapLocationNode2D from = nodes[i];
                if (from == null || from.Definition == null)
                {
                    continue;
                }

                ReadOnlySpan<WorldMapLocationDefinition2D.Connection> definitionConnections = from.Definition.Connections;
                for (int j = 0; j < definitionConnections.Length; j++)
                {
                    WorldMapLocationDefinition2D.Connection definitionConnection = definitionConnections[j];
                    WorldMapLocationDefinition2D toDefinition = definitionConnection.Location;
                    if (toDefinition == null || !nodeByDefinition.TryGetValue(toDefinition, out WorldMapLocationNode2D to))
                    {
                        continue;
                    }

                    AddConnection(from, to, definitionConnection.MoveDuration, definitionConnection.RouteChunkPrefab);
                }
            }

        }

        private void AddConnection(WorldMapLocationNode2D from, WorldMapLocationNode2D to, float moveDuration, GameObject routeChunkPrefab = null)
        {
            if (from == null || to == null || from == to)
            {
                return;
            }

            for (int i = 0; i < connections.Count; i++)
            {
                if (connections[i].MatchesDirection(from, to))
                {
                    return;
                }
            }

            connections.Add(new MapConnection(from, to, moveDuration, routeChunkPrefab));
        }

        private void UnlockAdjacent(WorldMapLocationNode2D location)
        {
            if (location == null)
            {
                return;
            }

            for (int i = 0; i < connections.Count; i++)
            {
                WorldMapLocationNode2D adjacent = connections[i].GetOther(location);
                if (adjacent != null)
                {
                    unlockedLocations.Add(adjacent);
                }
            }
        }

        private bool TryFindConnection(WorldMapLocationNode2D from, WorldMapLocationNode2D to, out MapConnection connection)
        {
            for (int i = 0; i < connections.Count; i++)
            {
                MapConnection candidate = connections[i];
                if (candidate.MatchesDirection(from, to))
                {
                    connection = candidate;
                    return true;
                }
            }

            for (int i = 0; i < connections.Count; i++)
            {
                MapConnection candidate = connections[i];
                if (candidate.Matches(from, to))
                {
                    connection = candidate;
                    return true;
                }
            }

            connection = default;
            return false;
        }

        private void CreateTrainMarker()
        {
            if (trainMarkerPrefab == null || currentLocation == null)
            {
                return;
            }

            trainMarker = Instantiate(trainMarkerPrefab, mapRoot);
            trainMarker.name = "TrainMarker_Runtime";
            trainMarker.anchoredPosition = currentLocation.AnchoredPosition;
            trainMarker.SetAsLastSibling();
        }

        private void RefreshVisuals()
        {
            foreach (KeyValuePair<WorldMapLocationNode2D, MarkerBinding> pair in markerByNode)
            {
                WorldMapLocationNode2D node = pair.Key;
                MarkerBinding marker = pair.Value;
                bool unlocked = unlockedLocations.Contains(node);
                bool visited = visitedLocations.Contains(node);
                bool current = node == currentLocation;
                bool reachable = visited || IsAdjacentToCurrent(node);
                if (marker.button != null)
                {
                    marker.button.interactable = unlocked && !current && !routeMoving;
                }

                if (marker.canvasGroup != null)
                {
                    marker.canvasGroup.alpha = 1f;
                }

                if (marker.buttonImage != null)
                {
                    marker.buttonImage.color = ResolveButtonColor(visited);
                }

                if (marker.iconImage != null)
                {
                    Sprite targetIcon = unlocked
                        ? marker.defaultIcon
                        : lockedIcon != null ? lockedIcon : marker.defaultIcon;
                    SetIcon(marker, targetIcon, animate: built);
                }

                if (marker.edgeBackgroundImage != null)
                {
                    marker.edgeBackgroundImage.gameObject.SetActive(reachable);
                    marker.edgeBackgroundImage.color = current ? currentEdgeColor : visitedEdgeColor;
                }

                if (marker.rectTransform != null)
                {
                    marker.rectTransform.localScale = Vector3.one * (current ? currentMarkerScale : 1f);
                }
            }
        }

        private Color ResolveButtonColor(bool visited)
        {
            if (!visited)
            {
                return lockedButtonColor;
            }

            return unlockedButtonColor;
        }

        private bool IsAdjacentToCurrent(WorldMapLocationNode2D node)
        {
            return node != null
                && currentLocation != null
                && node != currentLocation
                && TryFindConnection(currentLocation, node, out _);
        }

        private void SetIcon(MarkerBinding marker, Sprite targetIcon, bool animate)
        {
            if (marker == null || marker.iconImage == null || marker.displayedIcon == targetIcon)
            {
                return;
            }

            marker.iconTween?.Kill();
            marker.displayedIcon = targetIcon;
            if (!animate || iconFadeDuration <= 0f)
            {
                marker.iconImage.sprite = targetIcon;
                marker.iconImage.color = Color.white;
                return;
            }

            marker.iconTween = DOTween.Sequence()
                .Append(FadeIcon(marker.iconImage, 0f))
                .AppendCallback(() => marker.iconImage.sprite = targetIcon)
                .Append(FadeIcon(marker.iconImage, 1f))
                .OnKill(() => marker.iconTween = null);
        }

        private Tween FadeIcon(Image image, float targetAlpha)
        {
            return DOTween.To(
                () => image != null ? image.color.a : targetAlpha,
                alpha =>
                {
                    if (image == null)
                    {
                        return;
                    }

                    Color color = image.color;
                    color.a = alpha;
                    image.color = color;
                },
                targetAlpha,
                iconFadeDuration);
        }

        private void KillIconTweens()
        {
            foreach (KeyValuePair<WorldMapLocationNode2D, MarkerBinding> pair in markerByNode)
            {
                pair.Value?.iconTween?.Kill();
                pair.Value?.clickTween?.Kill();
            }
        }

        private void PlayMarkerClickBounce(MarkerBinding marker, UnityAction onComplete)
        {
            RectTransform markerRect = marker.rectTransform;
            Vector3 baseScale = markerRect.localScale;
            marker.clickTween?.Kill();
            marker.clickTween = DOTween.Sequence()
                .Append(markerRect.DOScale(baseScale * markerClickBounceScale, markerClickBounceUpDuration).SetEase(Ease.OutBack))
                .Append(markerRect.DOScale(baseScale, markerClickBounceDownDuration).SetEase(Ease.OutCubic))
                .OnComplete(() => onComplete?.Invoke())
                .OnKill(() => marker.clickTween = null);
        }

        private void ClearRuntimeObjects()
        {
            if (mapRoot == null)
            {
                return;
            }

            Transform existingTrainMarker = mapRoot.Find("TrainMarker_Runtime");
            if (existingTrainMarker != null)
            {
                Destroy(existingTrainMarker.gameObject);
            }
        }

        private void AutoBind()
        {
            RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
            mapRoot ??= transform.Find("MapColor") as RectTransform;
            groundContentController ??= refs != null && refs.GroundContentController != null
                ? refs.GroundContentController
                : FindObjectOfType<GroundChunkContentController2D>(true);
            trainController ??= refs != null && refs.TrainController != null
                ? refs.TrainController
                : FindObjectOfType<TrainRuntimeController2D>(true);
        }

        private TrainRuntimeController2D ResolveTrainController()
        {
            if (trainController == null)
            {
                RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
                trainController = refs != null && refs.TrainController != null
                    ? refs.TrainController
                    : FindObjectOfType<TrainRuntimeController2D>(true);
            }

            return trainController;
        }

        private UIInformationBanner2D ResolveInformationBanner() => informationBanner;

        private UILocationConfirmPanel2D ResolveLocationConfirmPanel() => locationConfirmPanel;
    }
}
