using System.Collections.Generic;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UIGridFoilHost2D : MonoBehaviour
    {
        public const int MaxSlots = 4;

        [SerializeField] private RectTransform foilContainer;
        [SerializeField] private FoilDefinition2D[] initialFoils;
        [SerializeField] private bool showFoilVisuals = true;

        [Header("Layout")]
        [SerializeField, Min(0f)] private float barSpacing = 0f;
        [SerializeField, Min(0f)] private float topPadding = 0f;
        [SerializeField, Min(0f)] private float horizontalInset = 0f;

        private readonly List<FoilDefinition2D> activeDefs = new();
        private readonly List<RectTransform> activeInstances = new();
        private readonly List<float> instanceHeights = new();

        public int Count => activeDefs.Count;
        public IReadOnlyList<FoilDefinition2D> ActiveFoils => activeDefs;
        public IReadOnlyList<RectTransform> ActiveInstances => activeInstances;
        public RectTransform Container => foilContainer;

        private void Awake()
        {
            ResolveContainer();
            UIGridFoilDriver2D.EnsureInstance(transform.parent != null ? transform.parent : transform);
            RefreshVisualState();
            if (initialFoils != null && initialFoils.Length > 0)
            {
                Apply(initialFoils);
            }
        }

        private void OnValidate()
        {
            ResolveContainer();
            RefreshVisualState();
        }

        public void Apply(IReadOnlyList<FoilDefinition2D> foils)
        {
            Clear();
            if (foils == null) return;
            for (int i = 0; i < foils.Count && Count < MaxSlots; i++)
            {
                Add(foils[i]);
            }
        }

        public bool Add(FoilDefinition2D foil)
        {
            ResolveContainer();
            if (foil == null || foil.Prefab == null) return false;
            if (Count >= MaxSlots) return false;
            if (foilContainer == null) return false;

            float prefabHeight = ReadPrefabBarHeight(foil.Prefab);

            GameObject instance = Instantiate(foil.Prefab, foilContainer);
            RectTransform rt = instance.transform as RectTransform;
            if (rt == null)
            {
                DestroyInstance(instance);
                return false;
            }

            activeDefs.Add(foil);
            activeInstances.Add(rt);
            instanceHeights.Add(prefabHeight);
            SortAndLayout();
            return true;
        }

        public bool Remove(FoilDefinition2D foil)
        {
            if (foil == null) return false;
            int index = activeDefs.IndexOf(foil);
            if (index < 0) return false;
            DestroyInstance(activeInstances[index].gameObject);
            activeDefs.RemoveAt(index);
            activeInstances.RemoveAt(index);
            instanceHeights.RemoveAt(index);
            SortAndLayout();
            return true;
        }

        public void Clear()
        {
            for (int i = 0; i < activeInstances.Count; i++)
            {
                if (activeInstances[i] != null)
                {
                    DestroyInstance(activeInstances[i].gameObject);
                }
            }
            activeDefs.Clear();
            activeInstances.Clear();
            instanceHeights.Clear();
            RefreshVisualState();
        }

        private void ResolveContainer()
        {
            if (foilContainer != null) return;
            Transform list = FindDeepChild(transform, "FoilList");
            if (list != null)
            {
                foilContainer = list as RectTransform;
                return;
            }
            Transform grid = transform.Find("UIGrid");
            foilContainer = (grid != null ? grid : transform) as RectTransform;
        }

        private void RefreshVisualState()
        {
            if (foilContainer == null)
            {
                return;
            }

            if (foilContainer.gameObject.activeSelf != showFoilVisuals)
            {
                foilContainer.gameObject.SetActive(showFoilVisuals);
            }
        }

        private static Transform FindDeepChild(Transform root, string childName)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == childName) return child;
                Transform found = FindDeepChild(child, childName);
                if (found != null) return found;
            }
            return null;
        }

        private void SortAndLayout()
        {
            if (foilContainer == null || activeInstances.Count == 0) return;

            int[] sortedIndices = new int[activeDefs.Count];
            for (int i = 0; i < sortedIndices.Length; i++) sortedIndices[i] = i;

            System.Array.Sort(sortedIndices, (a, b) =>
            {
                int orderA = activeDefs[a] != null ? activeDefs[a].Order : 0;
                int orderB = activeDefs[b] != null ? activeDefs[b].Order : 0;
                int cmp = orderA.CompareTo(orderB);
                return cmp != 0 ? cmp : a.CompareTo(b);
            });

            int nonFoilChildren = foilContainer.childCount - activeInstances.Count;
            float yCursor = -topPadding;

            for (int rank = 0; rank < sortedIndices.Length; rank++)
            {
                int idx = sortedIndices[rank];
                RectTransform rt = activeInstances[idx];
                if (rt == null) continue;

                rt.SetSiblingIndex(nonFoilChildren + rank);
                float barHeight = instanceHeights[idx];
                LayoutBar(rt, yCursor, barHeight);
                yCursor -= barHeight + barSpacing;
            }
        }

        private void LayoutBar(RectTransform rt, float topY, float barHeight)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            float horizontalShrink = -2f * horizontalInset;
            rt.sizeDelta = new Vector2(horizontalShrink, barHeight);
            rt.anchoredPosition = new Vector2(0f, topY);
        }

        private static float ReadPrefabBarHeight(GameObject prefab)
        {
            if (prefab == null) return 24f;
            RectTransform prefabRt = prefab.transform as RectTransform;
            if (prefabRt == null) return 24f;
            float h = prefabRt.sizeDelta.y;
            if (h <= 0f) h = prefabRt.rect.height;
            return h > 0f ? h : 24f;
        }

        private static void DestroyInstance(GameObject go)
        {
            if (go == null) return;
            go.transform.SetParent(null, false);
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }
    }
}
