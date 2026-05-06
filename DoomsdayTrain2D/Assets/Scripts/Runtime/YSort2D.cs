using UnityEngine;
using UnityEngine.Rendering;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class YSort2D : MonoBehaviour
    {
        [SerializeField] private Transform anchor;
        [SerializeField] private SortingGroup sortingGroup;
        [SerializeField] private Renderer sortingLayerSource;
        [SerializeField] private string sortingLayerName = "TrainExterior";
        [SerializeField, Min(1f)] private float orderScale = 100f;
        [SerializeField] private int orderOffset;
        [SerializeField] private bool updateEveryFrame = true;
        [SerializeField] private bool inheritSortingLayer;

        public Transform Anchor => anchor != null ? anchor : transform;
        public int SortingOrder => CalculateSortingOrder();

        private int lastSortingOrder = int.MinValue;
        private int lastSortingLayerId = int.MinValue;
        private string lastSortingLayerName;

        private void Reset()
        {
            AutoBind();
        }

        private void Awake()
        {
            AutoBind();
            Apply();
        }

        private void LateUpdate()
        {
            if (updateEveryFrame)
            {
                Apply();
            }
        }

        private void OnValidate()
        {
            orderScale = Mathf.Max(1f, orderScale);
            AutoBind();
        }

        public void Configure(Transform sortAnchor, int offset, bool dynamicSort = true, string layerName = null)
        {
            anchor = sortAnchor != null ? sortAnchor : transform;
            orderOffset = offset;
            updateEveryFrame = dynamicSort;
            if (!string.IsNullOrWhiteSpace(layerName))
            {
                sortingLayerName = layerName;
                inheritSortingLayer = false;
            }

            AutoBind();
            Apply();
        }

        public void Apply()
        {
            AutoBind();
            if (sortingGroup != null)
            {
                ApplySortingLayerIfChanged();

                int sortingOrder = CalculateSortingOrder();
                if (sortingOrder != lastSortingOrder || sortingGroup.sortingOrder != sortingOrder)
                {
                    sortingGroup.sortingOrder = sortingOrder;
                    lastSortingOrder = sortingOrder;
                }
            }
        }

        private int CalculateSortingOrder()
        {
            Transform sortAnchor = Anchor;
            return Mathf.RoundToInt(-sortAnchor.position.y * orderScale) + orderOffset;
        }

        private void AutoBind()
        {
            if (anchor == null)
            {
                anchor = transform;
            }

            if (sortingGroup == null)
            {
                sortingGroup = GetComponent<SortingGroup>();
            }

            if (sortingGroup == null)
            {
                sortingGroup = gameObject.AddComponent<SortingGroup>();
            }

            if (sortingLayerSource == null)
            {
                sortingLayerSource = FindSortingLayerSource();
            }
        }

        private void ApplySortingLayerIfChanged()
        {
            if (sortingGroup == null)
            {
                return;
            }

            if (inheritSortingLayer && sortingLayerSource != null)
            {
                int nextLayerId = sortingLayerSource.sortingLayerID;
                if (nextLayerId != lastSortingLayerId || sortingGroup.sortingLayerID != nextLayerId)
                {
                    sortingGroup.sortingLayerID = nextLayerId;
                    lastSortingLayerId = nextLayerId;
                    lastSortingLayerName = null;
                }
            }
            else if (!string.IsNullOrWhiteSpace(sortingLayerName))
            {
                if (sortingLayerName != lastSortingLayerName || sortingGroup.sortingLayerName != sortingLayerName)
                {
                    sortingGroup.sortingLayerName = sortingLayerName;
                    lastSortingLayerName = sortingLayerName;
                    lastSortingLayerId = sortingGroup.sortingLayerID;
                }
            }
        }

        private Renderer FindSortingLayerSource()
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer candidate = renderers[i];
                if (candidate != null && !IsShadow(candidate.gameObject.name))
                {
                    return candidate;
                }
            }

            return renderers.Length > 0 ? renderers[0] : null;
        }

        private static bool IsShadow(string objectName)
        {
            return objectName.IndexOf("Shadow", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
