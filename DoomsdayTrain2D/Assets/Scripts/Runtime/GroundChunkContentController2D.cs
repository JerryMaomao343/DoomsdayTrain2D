using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class GroundChunkContentController2D : MonoBehaviour
    {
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
        }

        [Header("References")]
        [SerializeField] private GroundChunkScroller2D scroller;
        [SerializeField] private GameObject mainChunkPrefab;
        [SerializeField] private GameObject spacingReferencePrefab;
        [SerializeField] private bool bootstrapOnStart = true;

        [Header("Transition Chunks")]
        [Tooltip("Optional XX_to_XXX chunks. Leave empty until transition art is ready.")]
        [SerializeField] private TransitionPrefabSlot[] transitionChunkPrefabs = Array.Empty<TransitionPrefabSlot>();

        [Header("State")]
        [SerializeField] private string currentBiomeKey = "Grass";

        private readonly Queue<ChunkContentRequest> pendingChunkQueue = new();

        private void Reset()
        {
            scroller ??= GetComponent<GroundChunkScroller2D>();
        }

        private void Awake()
        {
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

            GameObject template = mainChunkPrefab;
            if (template == null)
            {
                return;
            }

            GameObject spacingReference = spacingReferencePrefab != null ? spacingReferencePrefab : template;
            if (!scroller.TryAutoConfigureSpacingFromReference(spacingReference))
            {
                ApplyChunkContent(scroller.MiddleChunk, template);
                scroller.TryAutoConfigureSpacingFromChunk(scroller.MiddleChunk);
            }

            scroller.SnapChunks();
            ApplyChunkContent(scroller.BackChunk, template);
            ApplyChunkContent(scroller.MiddleChunk, template);
            ApplyChunkContent(scroller.FrontChunk, template);
            pendingChunkQueue.Clear();
        }

        public void SetMainChunkPrefab(GameObject prefab)
        {
            mainChunkPrefab = prefab;
        }

        public void SetBiome(string biomeKey)
        {
            if (!string.IsNullOrWhiteSpace(biomeKey))
            {
                currentBiomeKey = biomeKey;
            }
        }

        public bool QueueTransition(string toBiomeKey)
        {
            if (mainChunkPrefab == null || string.IsNullOrWhiteSpace(toBiomeKey))
            {
                return false;
            }

            string fromBiomeKey = string.IsNullOrWhiteSpace(currentBiomeKey) ? "Grass" : currentBiomeKey;
            GameObject transitionPrefab = FindTransitionPrefab(fromBiomeKey, toBiomeKey);
            pendingChunkQueue.Clear();

            if (transitionPrefab != null)
            {
                pendingChunkQueue.Enqueue(new ChunkContentRequest
                {
                    prefab = transitionPrefab,
                    biomeKey = toBiomeKey
                });
            }

            pendingChunkQueue.Enqueue(new ChunkContentRequest
            {
                prefab = mainChunkPrefab,
                biomeKey = toBiomeKey
            });

            currentBiomeKey = toBiomeKey;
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
                ApplyChunkContent(chunk, request.prefab);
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

        private static void ApplyChunkContent(Transform chunk, GameObject prefab)
        {
            if (chunk == null)
            {
                return;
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
                return;
            }

            GameObject content = Instantiate(prefab, chunk);
            content.name = prefab.name;
            content.SetActive(true);
            content.transform.localPosition = Vector3.zero;
            content.transform.localRotation = Quaternion.identity;
            content.transform.localScale = Vector3.one;

            SceneYSortBootstrap2D bootstrap = FindObjectOfType<SceneYSortBootstrap2D>(true);
            bootstrap?.ApplyToScene();
        }
    }
}
