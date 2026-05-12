using System;
using System.Collections.Generic;
using UnityEngine;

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
            public bool commitBiome;
            public bool isDestinationArrival;
        }

        [Header("References")]
        [SerializeField] private GroundChunkScroller2D scroller;
        [SerializeField] private GameObject mainChunkPrefab;
        [SerializeField] private GameObject initialLocationPrefab;
        [SerializeField] private GameObject initialRoutePrefab;
        [SerializeField] private GameObject spacingReferencePrefab;
        [SerializeField] private bool bootstrapOnStart = true;
        [SerializeField] private bool autoConfigureSpacing = true;

        [Header("Biome Main Chunks")]
        [SerializeField] private BiomePrefabSlot[] biomeMainPrefabs = Array.Empty<BiomePrefabSlot>();

        [Header("Transition Chunks")]
        [Tooltip("Optional XX_to_XXX chunks. Leave empty until transition art is ready.")]
        [SerializeField] private TransitionPrefabSlot[] transitionChunkPrefabs = Array.Empty<TransitionPrefabSlot>();

        [Header("State")]
        [SerializeField] private string currentBiomeKey = "Grass";

        private readonly Queue<ChunkContentRequest> pendingChunkQueue = new();
        private string pendingBiomeKey;
        private GameObject currentLocationPrefab;
        private Transform lastAppliedDestinationChunk;
        private GameObject lastAppliedDestinationContent;
        private string lastAppliedDestinationDisplayName;

        public event Action TravelStateChanged;
        public event Action DestinationChunkApplied;

        public string CurrentBiomeKey => NormalizeBiomeKey(currentBiomeKey);
        public string PendingBiomeKey => string.IsNullOrWhiteSpace(pendingBiomeKey) ? CurrentBiomeKey : NormalizeBiomeKey(pendingBiomeKey);
        public bool IsTravelTransitionActive => pendingChunkQueue.Count > 0;
        public Transform LastAppliedDestinationChunk => lastAppliedDestinationChunk;
        public GameObject LastAppliedDestinationContent => lastAppliedDestinationContent;
        public string LastAppliedDestinationDisplayName => lastAppliedDestinationDisplayName;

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
                scroller.FrontChunkRecycled += HandleChunkRecycled;
            }
        }

        private void Start()
        {
            if (bootstrapOnStart)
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

            GameObject spacingReference = spacingReferencePrefab != null ? spacingReferencePrefab : routePrefab;
            if (autoConfigureSpacing && !scroller.TryAutoConfigureSpacingFromReference(spacingReference))
            {
                ApplyChunkContent(scroller.MiddleChunk, routePrefab);
                scroller.TryAutoConfigureSpacingFromChunk(scroller.MiddleChunk);
            }

            scroller.SnapChunks();
            ApplyChunkContent(scroller.BackChunk, routePrefab);
            ApplyChunkContent(scroller.MiddleChunk, locationPrefab);
            ApplyChunkContent(scroller.FrontChunk, routePrefab);
            pendingChunkQueue.Clear();
            pendingBiomeKey = null;
            lastAppliedDestinationChunk = null;
            lastAppliedDestinationContent = null;
            lastAppliedDestinationDisplayName = null;
            TravelStateChanged?.Invoke();
        }

        public void SetMainChunkPrefab(GameObject prefab)
        {
            mainChunkPrefab = prefab;
        }

        public void SetArrivedDestination(string destinationDisplayName)
        {
            lastAppliedDestinationDisplayName = destinationDisplayName;
            lastAppliedDestinationContent = null;
            lastAppliedDestinationChunk = null;
        }

        public bool SetCurrentLocationChunk(GameObject prefab, string biomeKey = null)
        {
            if (prefab == null)
            {
                return false;
            }

            currentBiomeKey = NormalizeBiomeKey(biomeKey);
            currentLocationPrefab = prefab;
            pendingChunkQueue.Clear();
            pendingBiomeKey = null;

            if (scroller != null)
            {
                ApplyChunkContent(scroller.MiddleChunk, prefab);
            }

            TravelStateChanged?.Invoke();
            return true;
        }

        public bool SetNextMainChunk(GameObject prefab, string biomeKey = null, string destinationDisplayName = null)
        {
            if (prefab == null)
            {
                return false;
            }

            pendingChunkQueue.Clear();
            pendingBiomeKey = null;
            pendingChunkQueue.Enqueue(new ChunkContentRequest
            {
                prefab = prefab,
                biomeKey = biomeKey,
                destinationDisplayName = destinationDisplayName,
                commitBiome = true,
                isDestinationArrival = true
            });
            pendingBiomeKey = NormalizeBiomeKey(biomeKey);

            TravelStateChanged?.Invoke();
            return true;
        }

        public bool SetRouteChunk(GameObject prefab)
        {
            if (prefab == null)
            {
                return false;
            }

            pendingChunkQueue.Clear();
            pendingBiomeKey = null;
            mainChunkPrefab = prefab;
            if (scroller != null)
            {
                ApplyChunkContent(scroller.BackChunk, prefab);
                ApplyChunkContent(scroller.FrontChunk, prefab);
            }

            TravelStateChanged?.Invoke();
            return true;
        }

        public void SetBiome(string biomeKey)
        {
            if (!string.IsNullOrWhiteSpace(biomeKey))
            {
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

        private void HandleChunkRecycled(Transform chunk)
        {
            if (chunk == null)
            {
                return;
            }

            if (pendingChunkQueue.Count > 0)
            {
                ChunkContentRequest request = pendingChunkQueue.Dequeue();
                GameObject content = ApplyChunkContent(chunk, request.prefab, request.destinationDisplayName);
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
                    DestinationChunkApplied?.Invoke();
                }
                return;
            }

            ApplyChunkContent(chunk, mainChunkPrefab);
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
                    if (string.Equals(slot.key, biomeKey, StringComparison.OrdinalIgnoreCase))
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

        private static GameObject ApplyChunkContent(Transform chunk, GameObject prefab, string destinationDisplayName = null)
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
            GroundChunkTravelBanner2D.ConfigureContent(content, destinationDisplayName);

            SceneYSortBootstrap2D bootstrap = FindObjectOfType<SceneYSortBootstrap2D>(true);
            bootstrap?.ApplyToScene();
            return content;
        }
    }
}
