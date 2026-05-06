using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class ProgressiveSpriteStack2D : MonoBehaviour
    {
        [SerializeField] private bool autoCollectOnValidate = true;
        [SerializeField] private bool includeInactiveChildren = true;
        [SerializeField] private bool cumulativeDisplay = true;
        [SerializeField] private SpriteRenderer[] levels = Array.Empty<SpriteRenderer>();
        [SerializeField, Range(0f, 1f)] private float previewProgress;

        public float Progress01 { get; private set; }
        public int LevelCount => levels?.Length ?? 0;

        private void Reset()
        {
            AutoCollectLevels();
            ApplyProgress(previewProgress);
        }

        private void Awake()
        {
            EnsureLevels();
            ApplyProgress(Progress01 > 0f ? Progress01 : previewProgress);
        }

        private void OnValidate()
        {
            previewProgress = Mathf.Clamp01(previewProgress);
            if (autoCollectOnValidate)
            {
                AutoCollectLevels();
            }

            ApplyProgress(previewProgress);
        }

        public void SetProgress01(float progress)
        {
            ApplyProgress(progress);
        }

        public void Clear()
        {
            ApplyProgress(0f);
        }

        private void EnsureLevels()
        {
            if (levels == null || levels.Length == 0)
            {
                AutoCollectLevels();
            }
        }

        private void AutoCollectLevels()
        {
            List<SpriteRenderer> collected = new();
            CollectChildRenderers(transform, collected);
            levels = collected.ToArray();
        }

        private void CollectChildRenderers(Transform root, List<SpriteRenderer> results)
        {
            if (root == null)
            {
                return;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child == null)
                {
                    continue;
                }

                SpriteRenderer spriteRenderer = child.GetComponent<SpriteRenderer>();
                if (spriteRenderer != null && (includeInactiveChildren || child.gameObject.activeInHierarchy))
                {
                    results.Add(spriteRenderer);
                }

                CollectChildRenderers(child, results);
            }
        }

        private void ApplyProgress(float progress)
        {
            Progress01 = Mathf.Clamp01(progress);
            if (levels == null || levels.Length == 0)
            {
                return;
            }

            int visibleCount = cumulativeDisplay
                ? Mathf.Clamp(Mathf.CeilToInt(Progress01 * levels.Length), 0, levels.Length)
                : (Progress01 <= 0f ? 0 : Mathf.Clamp(Mathf.CeilToInt(Progress01 * levels.Length), 1, levels.Length));

            for (int i = 0; i < levels.Length; i++)
            {
                SpriteRenderer level = levels[i];
                if (level == null)
                {
                    continue;
                }

                bool isVisible = cumulativeDisplay
                    ? i < visibleCount
                    : visibleCount > 0 && i == visibleCount - 1;

                if (level.enabled != isVisible)
                {
                    level.enabled = isVisible;
                }
            }
        }
    }
}
