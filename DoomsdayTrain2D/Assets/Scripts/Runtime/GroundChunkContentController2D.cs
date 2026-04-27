using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class GroundChunkContentController2D : MonoBehaviour
    {
        private const string DefaultMainChunkPrefabPath = "Assets/Prefab/Ground/Ground_Grass_Main.prefab";

        [Serializable]
        private struct TransitionPrefabSlot
        {
            public string fromKey;
            public string toKey;
            public GameObject prefab;
        }

        [Header("References")]
        [SerializeField] private GroundChunkScroller2D scroller;

        [Header("Main Chunks")]
        [SerializeField] private GameObject mainChunkPrefab;
        [SerializeField] private GameObject sceneTemplateSource;

        [Header("Bootstrap")]
        [SerializeField] private bool autoBootstrapScene = true;
        [SerializeField] private string runtimeRootName = "GroundChunkRoot";
        [SerializeField] private string sceneTemplateName = "Ground_Grass_Main";

        [Header("Transition Chunks")]
        [Tooltip("Optional XX_to_XXX chunks. Leave empty until transition art is ready.")]
        [SerializeField] private TransitionPrefabSlot[] transitionChunkPrefabs = Array.Empty<TransitionPrefabSlot>();

        [Header("State")]
        [SerializeField] private string currentBiomeKey = "Grass";

        private readonly Queue<ChunkContentRequest> pendingChunkQueue = new();
        private static bool hasBootstrappedScene;

        private sealed class ChunkContentRequest
        {
            public GameObject prefab;
            public string biomeKey;
        }

        private void Reset()
        {
            if (scroller == null)
            {
                scroller = GetComponent<GroundChunkScroller2D>();
            }

            EnsureMainChunkPrefabLoaded();
        }

        private void Awake()
        {
            EnsureMainChunkPrefabLoaded();

            if (autoBootstrapScene)
            {
                BootstrapSceneIfNeeded();
            }

            if (scroller == null)
            {
                scroller = GetComponent<GroundChunkScroller2D>();
            }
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
            BootstrapVisibleChunks();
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
            GameObject template = ResolveRuntimeTemplatePrefab();
            if (scroller == null || template == null)
            {
                return;
            }

            if (!scroller.TryAutoConfigureSpacingFromReference(template))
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
            GameObject template = ResolveRuntimeTemplatePrefab();
            if (template == null || string.IsNullOrWhiteSpace(toBiomeKey))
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
                prefab = template,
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

            ApplyChunkContent(chunk, ResolveRuntimeTemplatePrefab());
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

            GameObject content = UnityEngine.Object.Instantiate(prefab, chunk);
            content.name = prefab.name;
            content.SetActive(true);
            content.transform.localPosition = Vector3.zero;
            content.transform.localRotation = Quaternion.identity;
            content.transform.localScale = Vector3.one;
        }

        private void BootstrapSceneIfNeeded()
        {
            if (!Application.isPlaying || hasBootstrappedScene)
            {
                return;
            }

            if (scroller == null)
            {
                scroller = GetComponent<GroundChunkScroller2D>();
            }

            if (sceneTemplateSource == null)
            {
                sceneTemplateSource = FindRootObject(gameObject.scene, sceneTemplateName);
            }

            if (mainChunkPrefab == null && sceneTemplateSource != null)
            {
                mainChunkPrefab = sceneTemplateSource;
            }

            EnsureMainChunkPrefabLoaded();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeGroundLoop()
        {
            if (hasBootstrappedScene)
            {
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                return;
            }

            GroundChunkContentController2D existingController = UnityEngine.Object.FindObjectOfType<GroundChunkContentController2D>(true);
            GameObject templateObject = FindRootObject(activeScene, existingController != null ? existingController.sceneTemplateName : "Ground_Grass_Main");
            GameObject runtimeRoot = existingController != null
                ? existingController.gameObject
                : FindRootObject(activeScene, "GroundChunkRoot");

            if (runtimeRoot == null)
            {
                runtimeRoot = new GameObject("GroundChunkRoot");
                SceneManager.MoveGameObjectToScene(runtimeRoot, activeScene);
            }

            runtimeRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            runtimeRoot.transform.localScale = Vector3.one;

            Transform back = EnsureChunk(runtimeRoot.transform, "Chunk_Back");
            Transform middle = EnsureChunk(runtimeRoot.transform, "Chunk_Middle");
            Transform front = EnsureChunk(runtimeRoot.transform, "Chunk_Front");

            GroundChunkScroller2D scroller = runtimeRoot.GetComponent<GroundChunkScroller2D>();
            if (scroller == null)
            {
                scroller = runtimeRoot.AddComponent<GroundChunkScroller2D>();
            }

            GroundChunkContentController2D controller = runtimeRoot.GetComponent<GroundChunkContentController2D>();
            if (controller == null)
            {
                controller = runtimeRoot.AddComponent<GroundChunkContentController2D>();
            }

            controller.autoBootstrapScene = true;
            controller.scroller = scroller;
            controller.sceneTemplateSource = templateObject;
            controller.EnsureMainChunkPrefabLoaded();

            scroller.Configure(back, middle, front, new Vector3(0.8660254f, 0.5f, 0f), 6f);

            scroller.SnapChunks();
            controller.BootstrapVisibleChunks();

            if (templateObject != null)
            {
                templateObject.SetActive(false);
            }

            hasBootstrappedScene = true;
        }

        private static Transform EnsureChunk(Transform parent, string chunkName)
        {
            Transform chunk = parent.Find(chunkName);
            if (chunk != null)
            {
                return chunk;
            }

            GameObject chunkObject = new(chunkName);
            chunkObject.transform.SetParent(parent, false);
            return chunkObject.transform;
        }

        private static GameObject FindRootObject(Scene scene, string objectName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (string.Equals(roots[i].name, objectName, StringComparison.Ordinal))
                {
                    return roots[i];
                }
            }

            return null;
        }

        private GameObject ResolveRuntimeTemplatePrefab()
        {
            EnsureMainChunkPrefabLoaded();

            if (mainChunkPrefab != null)
            {
                return mainChunkPrefab;
            }

            if (sceneTemplateSource != null)
            {
                return sceneTemplateSource;
            }

            return mainChunkPrefab;
        }

        private void EnsureMainChunkPrefabLoaded()
        {
            if (mainChunkPrefab != null)
            {
                return;
            }

#if UNITY_EDITOR
            mainChunkPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultMainChunkPrefabPath);
#endif
        }
    }
}
