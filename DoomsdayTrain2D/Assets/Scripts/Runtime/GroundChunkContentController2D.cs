using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class GroundChunkContentController2D : MonoBehaviour
    {
        [Serializable]
        private struct BiomePrefabSlot
        {
            public string key;
            public GameObject mainPrefab;
        }

        [Serializable]
        private struct TransitionPrefabSlot
        {
            public string fromKey;
            public string toKey;
            public GameObject prefab;
        }

        private sealed class ChunkContentRequest
        {
            public GameObject prefab;
            public string biomeKey;
            public string destinationDisplayName;
            public WorldMapLocationDefinition2D destinationLocationDefinition;
            public bool commitBiome;
            public bool isDestinationArrival;
            public bool? enemySpawningEnabled;
        }

        [Header("References")]
        [SerializeField] private GroundChunkScroller2D scroller;
        [SerializeField] private GameObject mainChunkPrefab;
        [SerializeField] private GameObject initialLocationPrefab;
        [SerializeField] private GameObject initialRoutePrefab;
        [SerializeField] private bool bootstrapOnStart = true;

        [Header("Biome Main Chunks")]
        [SerializeField] private BiomePrefabSlot[] biomeMainPrefabs = Array.Empty<BiomePrefabSlot>();

        [Header("Transition Chunks")]
        [Tooltip("Optional XX_to_XXX chunks. Leave empty until transition art is ready.")]
        [SerializeField] private TransitionPrefabSlot[] transitionChunkPrefabs = Array.Empty<TransitionPrefabSlot>();

        [Header("State")]
        [SerializeField] private string currentBiomeKey = "Grass";

        private readonly Queue<ChunkContentRequest> pendingChunkQueue = new();
        private readonly List<MapCellDefinition> routeCells = new();
        private readonly List<GameObject> routeSequenceInstances = new();
        private string pendingBiomeKey;
        private GameObject currentLocationPrefab;
        private Transform lastAppliedDestinationChunk;
        private GameObject lastAppliedDestinationContent;
        private string lastAppliedDestinationDisplayName;
        private WorldMapLocationDefinition2D lastAppliedDestinationLocationDefinition;
        private int routeCellIndex;
        private bool routeSequenceEnabled;
        private Transform routeSequenceRoot;
        private Transform lastEnteredChunk;
        private int lastEnteredRouteIndex = -1;

        public event Action TravelStateChanged;
        public event Action DestinationChunkApplied;
        public event Action RouteCellEntered;

        public string CurrentBiomeKey => NormalizeBiomeKey(currentBiomeKey);
        public string PendingBiomeKey => string.IsNullOrWhiteSpace(pendingBiomeKey) ? CurrentBiomeKey : NormalizeBiomeKey(pendingBiomeKey);
        public bool IsTravelTransitionActive => pendingChunkQueue.Count > 0;
        public bool IsRouteSequenceActive => routeSequenceEnabled && routeCells.Count > 0;
        public Transform LastAppliedDestinationChunk => lastAppliedDestinationChunk;
        public GameObject LastAppliedDestinationContent => lastAppliedDestinationContent;
        public string LastAppliedDestinationDisplayName => lastAppliedDestinationDisplayName;
        public WorldMapLocationDefinition2D LastAppliedDestinationLocationDefinition => lastAppliedDestinationLocationDefinition;
        public int CurrentRouteCellIndex => routeCellIndex;

        private void Reset()
        {
            scroller ??= GetComponent<GroundChunkScroller2D>();
        }

        private void Awake()
        {
            RuntimeSceneRefs2D.Register(this);
            scroller ??= GetComponent<GroundChunkScroller2D>();
        }

        private void OnEnable()
        {
            if (scroller != null)
            {
                scroller.FrontChunkRecycled -= HandleChunkRecycled;
                scroller.FrontChunkRecycled += HandleChunkRecycled;
            }
        }

        private void Start()
        {
            if (bootstrapOnStart && !IsRouteSequenceActive)
            {
                BootstrapVisibleChunks();
            }
        }

        private void OnDisable()
        {
            if (scroller != null)
            {
                scroller.FrontChunkRecycled -= HandleChunkRecycled;
            }
        }

        [ContextMenu("Bootstrap Visible Chunks")]
        public void BootstrapVisibleChunks()
        {
            if (scroller == null)
            {
                return;
            }

            GameObject routePrefab = initialRoutePrefab != null
                ? initialRoutePrefab
                : mainChunkPrefab != null ? mainChunkPrefab : ResolveMainPrefab(CurrentBiomeKey);
            GameObject locationPrefab = currentLocationPrefab != null
                ? currentLocationPrefab
                : initialLocationPrefab != null ? initialLocationPrefab : routePrefab;
            if (routePrefab == null || locationPrefab == null)
            {
                return;
            }

            currentLocationPrefab = locationPrefab;
            mainChunkPrefab = routePrefab;

            ApplyChunkContent(this, scroller.BackChunk, routePrefab);
            ApplyChunkContent(this, scroller.MiddleChunk, locationPrefab);
            ApplyChunkContent(this, scroller.FrontChunk, routePrefab);
            pendingChunkQueue.Clear();
            pendingBiomeKey = null;
            ClearRouteSequenceState();
            lastAppliedDestinationChunk = null;
            lastAppliedDestinationContent = null;
            lastAppliedDestinationDisplayName = null;
            lastAppliedDestinationLocationDefinition = null;
            TravelStateChanged?.Invoke();
        }

        public void SetMainChunkPrefab(GameObject prefab)
        {
            mainChunkPrefab = prefab;
        }

        public void SetArrivedDestination(string destinationDisplayName, WorldMapLocationDefinition2D destinationLocationDefinition = null)
        {
            lastAppliedDestinationDisplayName = destinationDisplayName;
            lastAppliedDestinationLocationDefinition = destinationLocationDefinition;
            lastAppliedDestinationContent = null;
            lastAppliedDestinationChunk = null;
        }

        public bool SetCurrentLocationChunk(GameObject prefab, string biomeKey = null, bool? enemySpawningEnabled = null)
        {
            if (prefab == null)
            {
                return false;
            }

            ClearRouteSequenceState();
            pendingChunkQueue.Clear();
            currentBiomeKey = NormalizeBiomeKey(biomeKey);
            mainChunkPrefab = prefab;
            currentLocationPrefab = prefab;
            pendingBiomeKey = null;

            if (scroller != null)
            {
                ApplyChunkContent(this, scroller.MiddleChunk, prefab, null, enemySpawningEnabled);
            }

            TravelStateChanged?.Invoke();
            return true;
        }

        public bool SetCurrentLocationBiome(string biomeKey, bool? enemySpawningEnabled = null)
        {
            string normalizedBiomeKey = NormalizeBiomeKey(biomeKey);
            GameObject prefab = ResolveMainPrefab(normalizedBiomeKey);
            if (prefab == null)
            {
                return false;
            }

            return SetCurrentLocationChunk(prefab, normalizedBiomeKey, enemySpawningEnabled);
        }

        public GameObject ResolveGroundPrefab(string groundKey)
        {
            if (string.IsNullOrWhiteSpace(groundKey))
            {
                return null;
            }

            string normalizedGroundKey = groundKey.Trim();
            GameObject prefab = ResolveMainPrefab(normalizedGroundKey);
            if (prefab != null)
            {
                return prefab;
            }

            if (mainChunkPrefab != null && string.Equals(mainChunkPrefab.name, normalizedGroundKey, StringComparison.OrdinalIgnoreCase))
            {
                return mainChunkPrefab;
            }

            if (currentLocationPrefab != null && string.Equals(currentLocationPrefab.name, normalizedGroundKey, StringComparison.OrdinalIgnoreCase))
            {
                return currentLocationPrefab;
            }

            if (initialLocationPrefab != null && string.Equals(initialLocationPrefab.name, normalizedGroundKey, StringComparison.OrdinalIgnoreCase))
            {
                return initialLocationPrefab;
            }

            if (initialRoutePrefab != null && string.Equals(initialRoutePrefab.name, normalizedGroundKey, StringComparison.OrdinalIgnoreCase))
            {
                return initialRoutePrefab;
            }

            if (biomeMainPrefabs != null)
            {
                for (int i = 0; i < biomeMainPrefabs.Length; i++)
                {
                    BiomePrefabSlot slot = biomeMainPrefabs[i];
                    if (slot.mainPrefab != null && string.Equals(slot.mainPrefab.name, normalizedGroundKey, StringComparison.OrdinalIgnoreCase))
                    {
                        return slot.mainPrefab;
                    }
                }
            }

#if UNITY_EDITOR
            GameObject editorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefab/Ground/Square/{normalizedGroundKey}.prefab");
            if (editorPrefab != null)
            {
                return editorPrefab;
            }

            editorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefab/Ground/{normalizedGroundKey}.prefab");
            if (editorPrefab != null)
            {
                return editorPrefab;
            }
#endif

            return null;
        }

        public bool SetNextMainChunk(
            GameObject prefab,
            string biomeKey = null,
            string destinationDisplayName = null,
            WorldMapLocationDefinition2D destinationLocationDefinition = null,
            bool? enemySpawningEnabled = null)
        {
            if (prefab == null)
            {
                return false;
            }

            ClearRouteSequenceState();
            pendingChunkQueue.Clear();
            pendingBiomeKey = null;
            pendingChunkQueue.Enqueue(new ChunkContentRequest
            {
                prefab = prefab,
                biomeKey = biomeKey,
                destinationDisplayName = destinationDisplayName,
                destinationLocationDefinition = destinationLocationDefinition,
                commitBiome = true,
                isDestinationArrival = true,
                enemySpawningEnabled = enemySpawningEnabled
            });
            pendingBiomeKey = NormalizeBiomeKey(biomeKey);

            TravelStateChanged?.Invoke();
            return true;
        }

        public bool SetRouteChunk(GameObject prefab, bool? enemySpawningEnabled = null)
        {
            if (prefab == null)
            {
                return false;
            }

            ClearRouteSequenceState();
            pendingChunkQueue.Clear();
            pendingBiomeKey = null;
            mainChunkPrefab = prefab;
            if (scroller != null)
            {
                ApplyChunkContent(this, scroller.BackChunk, prefab, null, enemySpawningEnabled);
                ApplyChunkContent(this, scroller.FrontChunk, prefab, null, enemySpawningEnabled);
            }

            TravelStateChanged?.Invoke();
            return true;
        }

        public void SetBiome(string biomeKey)
        {
            if (!string.IsNullOrWhiteSpace(biomeKey))
            {
                ClearRouteSequenceState();
                currentBiomeKey = NormalizeBiomeKey(biomeKey);
                pendingBiomeKey = null;
                GameObject biomePrefab = ResolveMainPrefab(currentBiomeKey);
                if (biomePrefab != null)
                {
                    mainChunkPrefab = biomePrefab;
                }

                TravelStateChanged?.Invoke();
            }
        }

        public bool QueueTransition(string toBiomeKey)
        {
            string destinationBiomeKey = NormalizeBiomeKey(toBiomeKey);
            if (string.IsNullOrWhiteSpace(destinationBiomeKey))
            {
                return false;
            }

            string fromBiomeKey = CurrentBiomeKey;
            if (string.Equals(fromBiomeKey, destinationBiomeKey, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            GameObject destinationMainPrefab = ResolveMainPrefab(destinationBiomeKey);
            if (destinationMainPrefab == null)
            {
                return false;
            }

            ClearRouteSequenceState();
            GameObject transitionPrefab = FindTransitionPrefab(fromBiomeKey, destinationBiomeKey);
            pendingChunkQueue.Clear();
            if (transitionPrefab != null)
            {
                pendingChunkQueue.Enqueue(new ChunkContentRequest
                {
                    prefab = transitionPrefab,
                    biomeKey = destinationBiomeKey,
                    commitBiome = false,
                    isDestinationArrival = false
                });
            }

            pendingChunkQueue.Enqueue(new ChunkContentRequest
            {
                prefab = destinationMainPrefab,
                biomeKey = destinationBiomeKey,
                commitBiome = true,
                isDestinationArrival = false
            });

            pendingBiomeKey = destinationBiomeKey;
            TravelStateChanged?.Invoke();
            return true;
        }

        public bool StartRouteSequence(IReadOnlyList<MapCellDefinition> cells)
        {
            if (cells == null || cells.Count == 0 || scroller == null)
            {
                return false;
            }

            ClearRouteSequenceState();
            pendingChunkQueue.Clear();
            pendingBiomeKey = null;
            routeCells.Clear();
            for (int i = 0; i < cells.Count; i++)
            {
                MapCellDefinition cell = cells[i];
                if (cell != null)
                {
                    routeCells.Add(cell);
                }
            }

            if (routeCells.Count == 0)
            {
                return false;
            }

            routeCellIndex = 0;
            routeSequenceEnabled = true;
            BuildFullRouteSequence();
            TravelStateChanged?.Invoke();
            return true;
        }

        public void StopRouteSequence()
        {
            ClearRouteSequenceState();
            TravelStateChanged?.Invoke();
        }

        private void HandleChunkRecycled(Transform chunk)
        {
            if (chunk == null)
            {
                return;
            }

            if (IsRouteSequenceActive)
            {
                return;
            }

            if (pendingChunkQueue.Count > 0)
            {
                ChunkContentRequest request = pendingChunkQueue.Dequeue();
                GameObject content = ApplyChunkContent(this, chunk, request.prefab, request.destinationDisplayName, request.enemySpawningEnabled);
                if (request.commitBiome)
                {
                    currentBiomeKey = NormalizeBiomeKey(request.biomeKey);
                    if (!request.isDestinationArrival)
                    {
                        mainChunkPrefab = request.prefab;
                    }

                    currentLocationPrefab = request.isDestinationArrival ? request.prefab : currentLocationPrefab;
                    pendingBiomeKey = null;
                }

                TravelStateChanged?.Invoke();
                if (request.isDestinationArrival)
                {
                    lastAppliedDestinationChunk = chunk;
                    lastAppliedDestinationContent = content;
                    lastAppliedDestinationDisplayName = request.destinationDisplayName;
                    lastAppliedDestinationLocationDefinition = request.destinationLocationDefinition;
                    DestinationChunkApplied?.Invoke();
                }
                return;
            }

            ApplyChunkContent(this, chunk, mainChunkPrefab);
        }

        public void NotifyGroundTrigger(
            GroundChunkRouteTrigger2D.TriggerKind triggerKind,
            Transform chunk,
            string groundName,
            string colliderName)
        {
            if (!IsRouteSequenceActive
                || routeCells.Count == 0
                || triggerKind != GroundChunkRouteTrigger2D.TriggerKind.Enter
                || scroller == null
                || chunk == null)
            {
                return;
            }

            if (chunk == lastEnteredChunk && routeCellIndex == lastEnteredRouteIndex)
            {
                return;
            }

            lastEnteredChunk = chunk;
            Debug.Log($"GroundChunkContentController2D: enter ground='{groundName}' chunk='{chunk.name}' collider='{colliderName}'.");
            routeCellIndex = WrapIndex(routeCellIndex + 1, routeCells.Count);
            lastEnteredRouteIndex = routeCellIndex;
            UpdateRouteVisibilityWindow();
            RouteCellEntered?.Invoke();
            TravelStateChanged?.Invoke();
        }

        private void ClearRouteSequenceState()
        {
            ClearRouteSequenceVisuals();
            routeSequenceEnabled = false;
            routeCellIndex = 0;
            routeCells.Clear();
            routeSequenceInstances.Clear();
            routeSequenceRoot = null;
            lastEnteredChunk = null;
            lastEnteredRouteIndex = -1;
        }

        private void BuildFullRouteSequence()
        {
            if (!IsRouteSequenceActive || scroller == null || routeCells.Count == 0)
            {
                return;
            }

            ClearRouteSequenceVisuals();
            ClearChunkContents(scroller.BackChunk);
            ClearChunkContents(scroller.MiddleChunk);
            ClearChunkContents(scroller.FrontChunk);

            routeSequenceRoot = new GameObject("RouteSequenceRoot").transform;
            Transform parent = scroller.transform.parent;
            routeSequenceRoot.SetParent(parent, false);
            routeSequenceRoot.position = scroller.MiddleAnchorPosition;
            routeSequenceRoot.localRotation = Quaternion.identity;
            routeSequenceRoot.localScale = Vector3.one;
            if (routeSequenceRoot.GetComponent<GroundMotionFollower2D>() == null)
            {
                routeSequenceRoot.gameObject.AddComponent<GroundMotionFollower2D>();
            }

            Vector3 axis = scroller.ScrollDirection.sqrMagnitude < 0.0001f ? Vector3.left : scroller.ScrollDirection.normalized;
            float spacing = Mathf.Max(0.01f, scroller.ChunkSpacing);
            for (int i = 0; i < routeCells.Count; i++)
            {
                MapCellDefinition cell = routeCells[i];
                if (cell == null)
                {
                    continue;
                }

                string groundKey = ResolveGroundKey(cell);
                GameObject prefab = ResolveGroundPrefab(groundKey);
                if (prefab == null)
                {
                    routeSequenceInstances.Add(null);
                    continue;
                }

                bool enemyEnabled = HasFoil(cell, "Foil_Enemy");
                Transform cellRoot = new GameObject($"RouteCell_{i:00}").transform;
                cellRoot.SetParent(routeSequenceRoot, false);
                cellRoot.localPosition = -axis * spacing * i;
                cellRoot.localRotation = Quaternion.identity;
                cellRoot.localScale = Vector3.one;

                GameObject content = Instantiate(prefab, cellRoot);
                content.name = prefab.name;
                content.SetActive(true);
                content.transform.localRotation = Quaternion.identity;
                content.transform.localScale = Vector3.one;
                ConfigureEnemySpawners(content, enemyEnabled);
                ConfigureGroundTriggers(this, cellRoot, content, prefab.name);
                routeSequenceInstances.Add(content);
                currentBiomeKey = NormalizeBiomeKey(ResolveRouteBiomeKey(cell));
            }

            UpdateRouteVisibilityWindow();

            SceneYSortBootstrap2D.Existing?.ApplyToScene();
        }

        private void UpdateRouteVisibilityWindow()
        {
            if (!IsRouteSequenceActive || routeSequenceInstances.Count == 0)
            {
                return;
            }

            int visibleStart = WrapIndex(routeCellIndex - 1, routeSequenceInstances.Count);
            int visibleMiddle = WrapIndex(routeCellIndex, routeSequenceInstances.Count);
            int visibleEnd = WrapIndex(routeCellIndex + 1, routeSequenceInstances.Count);

            for (int i = 0; i < routeSequenceInstances.Count; i++)
            {
                GameObject content = routeSequenceInstances[i];
                if (content == null)
                {
                    continue;
                }

                bool visible = i == visibleStart || i == visibleMiddle || i == visibleEnd;
                if (content.activeSelf != visible)
                {
                    content.SetActive(visible);
                }
            }
        }

        private void ClearRouteSequenceVisuals()
        {
            if (routeSequenceRoot != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(routeSequenceRoot.gameObject);
                }
                else
                {
                    DestroyImmediate(routeSequenceRoot.gameObject);
                }
                routeSequenceRoot = null;
            }

            routeSequenceInstances.Clear();
        }

        private static void ClearChunkContents(Transform chunk)
        {
            if (chunk == null)
            {
                return;
            }

            for (int i = chunk.childCount - 1; i >= 0; i--)
            {
                ReleaseOrDestroy(chunk.GetChild(i).gameObject);
            }
        }

        private GameObject FindTransitionPrefab(string fromBiomeKey, string toBiomeKey)
        {
            for (int i = 0; i < transitionChunkPrefabs.Length; i++)
            {
                TransitionPrefabSlot slot = transitionChunkPrefabs[i];
                if (string.Equals(slot.fromKey, fromBiomeKey, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(slot.toKey, toBiomeKey, StringComparison.OrdinalIgnoreCase))
                {
                    return slot.prefab;
                }
            }

            return null;
        }

        private GameObject ResolveMainPrefab(string biomeKey)
        {
            if (biomeMainPrefabs != null)
            {
                for (int i = 0; i < biomeMainPrefabs.Length; i++)
                {
                    BiomePrefabSlot slot = biomeMainPrefabs[i];
                    if (string.Equals(slot.key, biomeKey, StringComparison.OrdinalIgnoreCase)
                        || (slot.mainPrefab != null && string.Equals(slot.mainPrefab.name, biomeKey, StringComparison.OrdinalIgnoreCase)))
                    {
                        return slot.mainPrefab;
                    }
                }
            }

            if (string.Equals(CurrentBiomeKey, biomeKey, StringComparison.OrdinalIgnoreCase))
            {
                return mainChunkPrefab;
            }

            return null;
        }

        private static string NormalizeBiomeKey(string biomeKey)
        {
            return string.IsNullOrWhiteSpace(biomeKey) ? "Grass" : biomeKey.Trim();
        }

        private static string ResolveGroundKey(MapCellDefinition definition)
        {
            if (definition == null)
            {
                return "Ground_Grass";
            }

            if (!string.IsNullOrWhiteSpace(definition.GroundKey))
            {
                return definition.GroundKey.Trim();
            }

            string typeKey = definition.TypeKey;
            if (string.Equals(typeKey, "shelter", StringComparison.OrdinalIgnoreCase)
                || string.Equals(typeKey, "city", StringComparison.OrdinalIgnoreCase))
            {
                return "Ground_City";
            }

            if (string.Equals(typeKey, "camp", StringComparison.OrdinalIgnoreCase))
            {
                return "Ground_Camp";
            }

            return "Ground_Grass";
        }

        private static bool HasFoil(MapCellDefinition definition, string foilId)
        {
            if (definition == null || definition.FoilIds == null || definition.FoilIds.Length == 0 || string.IsNullOrWhiteSpace(foilId))
            {
                return false;
            }

            for (int i = 0; i < definition.FoilIds.Length; i++)
            {
                if (string.Equals(definition.FoilIds[i], foilId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static string ResolveRouteBiomeKey(MapCellDefinition definition)
        {
            if (definition == null)
            {
                return "Grass";
            }

            string typeKey = definition.TypeKey;
            if (string.Equals(typeKey, "shelter", StringComparison.OrdinalIgnoreCase)
                || string.Equals(typeKey, "city", StringComparison.OrdinalIgnoreCase))
            {
                return "City";
            }

            return "Grass";
        }

        private static GameObject ApplyChunkContent(
            GroundChunkContentController2D owner,
            Transform chunk,
            GameObject prefab,
            string destinationDisplayName = null,
            bool? enemySpawningEnabled = null)
        {
            if (chunk == null)
            {
                return null;
            }

            for (int i = chunk.childCount - 1; i >= 0; i--)
            {
                GameObject child = chunk.GetChild(i).gameObject;
#if UNITY_EDITOR
                if (!Application.isPlaying)
                {
                    UnityEngine.Object.DestroyImmediate(child);
                }
                else
                {
                    UnityEngine.Object.Destroy(child);
                }
#else
                UnityEngine.Object.Destroy(child);
#endif
            }

            if (prefab == null)
            {
                return null;
            }

            GameObject content = Instantiate(prefab, chunk);
            content.name = prefab.name;
            content.SetActive(true);
            content.transform.localPosition = Vector3.zero;
            content.transform.localRotation = Quaternion.identity;
            content.transform.localScale = Vector3.one;
            ConfigureEnemySpawners(content, enemySpawningEnabled);
            ConfigureGroundTriggers(owner, chunk, content, prefab.name);

            SceneYSortBootstrap2D.Existing?.ApplyToScene();
            return content;
        }

        private static void ReleaseOrDestroy(GameObject target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying && RuntimeObjectPool2D.Release(target))
            {
                return;
            }

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEngine.Object.DestroyImmediate(target);
            }
            else
            {
                UnityEngine.Object.Destroy(target);
            }
#else
            UnityEngine.Object.Destroy(target);
#endif
        }

        private static void ConfigureGroundTriggers(
            GroundChunkContentController2D owner,
            Transform chunk,
            GameObject content,
            string groundName)
        {
            if (owner == null || chunk == null || content == null)
            {
                return;
            }

            Transform triggerRoot = content.transform.Find("GroundTriggers");
            if (triggerRoot == null)
            {
                Debug.LogWarning($"GroundChunkContentController2D: ground '{groundName}' has no GroundTriggers root.");
                return;
            }

            GroundChunkTriggerRelay2D relay = triggerRoot.GetComponent<GroundChunkTriggerRelay2D>();
            if (relay == null)
            {
                Debug.LogWarning($"GroundChunkContentController2D: ground '{groundName}' GroundTriggers is missing GroundChunkTriggerRelay2D.");
                return;
            }

            relay.Configure(owner, chunk, groundName);

            Collider2D[] colliders = triggerRoot.GetComponentsInChildren<Collider2D>(true);
            if (colliders.Length == 0)
            {
                Debug.LogWarning($"GroundChunkContentController2D: ground '{groundName}' GroundTriggers has no Collider2D.");
                return;
            }

            for (int i = 0; i < colliders.Length; i++)
            {
                Collider2D triggerCollider = colliders[i];
                if (triggerCollider == null)
                {
                    continue;
                }

                triggerCollider.isTrigger = true;
                GroundChunkRouteTrigger2D trigger = triggerCollider.GetComponent<GroundChunkRouteTrigger2D>();
                if (trigger == null)
                {
                    Debug.LogWarning($"GroundChunkContentController2D: trigger '{triggerCollider.name}' on ground '{groundName}' is missing GroundChunkRouteTrigger2D.");
                    continue;
                }

                trigger.Configure(relay, ResolveGroundTriggerKind(triggerCollider.name));
            }
        }

        private static GroundChunkRouteTrigger2D.TriggerKind ResolveGroundTriggerKind(string triggerName)
        {
            if (string.IsNullOrWhiteSpace(triggerName))
            {
                return GroundChunkRouteTrigger2D.TriggerKind.Enter;
            }

            return triggerName.IndexOf("exit", StringComparison.OrdinalIgnoreCase) >= 0
                || triggerName.IndexOf("leave", StringComparison.OrdinalIgnoreCase) >= 0
                || triggerName.IndexOf("out", StringComparison.OrdinalIgnoreCase) >= 0
                || triggerName.Contains("出")
                || triggerName.Contains("离")
                    ? GroundChunkRouteTrigger2D.TriggerKind.Exit
                    : GroundChunkRouteTrigger2D.TriggerKind.Enter;
        }

        private static void ConfigureEnemySpawners(GameObject content, bool? enabled)
        {
            if (content == null || !enabled.HasValue)
            {
                return;
            }

            EnemySpawner2D[] spawners = content.GetComponentsInChildren<EnemySpawner2D>(true);
            for (int i = 0; i < spawners.Length; i++)
            {
                if (spawners[i] != null)
                {
                    spawners[i].enabled = enabled.Value;
                }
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
    }
}
