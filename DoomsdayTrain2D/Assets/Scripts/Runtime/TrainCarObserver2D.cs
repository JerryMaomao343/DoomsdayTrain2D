using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class TrainCarObserver2D : MonoBehaviour
    {
        private static readonly string[] DefaultHideTargetNames = { "Top", "Left", "Front" };

        [SerializeField] private Transform[] hideTargets = Array.Empty<Transform>();
        [SerializeField] private Transform[] extraHideTargets = Array.Empty<Transform>();

        private readonly List<Transform> resolvedTargets = new();
        private readonly List<bool> originalActiveStates = new();

        public bool IsTransparent { get; private set; }

        private void Reset()
        {
            AutoBindHideTargets();
        }

        private void OnValidate()
        {
            AutoBindHideTargets();
        }

        private void Awake()
        {
            ResolveTargets();
            CacheActiveStates();
        }

        public void ToggleTransparency()
        {
            if (IsTransparent)
            {
                SetOpaque();
            }
            else
            {
                SetTransparent();
            }
        }

        public void SetTransparent()
        {
            ResolveTargets();
            if (resolvedTargets.Count == 0)
            {
                return;
            }

            if (originalActiveStates.Count != resolvedTargets.Count)
            {
                CacheActiveStates();
            }

            IsTransparent = true;
            for (int i = 0; i < resolvedTargets.Count; i++)
            {
                Transform target = resolvedTargets[i];
                if (target != null)
                {
                    target.gameObject.SetActive(false);
                }
            }
        }

        public void SetOpaque()
        {
            ResolveTargets();
            for (int i = 0; i < resolvedTargets.Count; i++)
            {
                Transform target = resolvedTargets[i];
                if (target == null)
                {
                    continue;
                }

                bool shouldBeActive = i < originalActiveStates.Count && originalActiveStates[i];
                target.gameObject.SetActive(shouldBeActive);
            }

            IsTransparent = false;
        }

        private void AutoBindHideTargets()
        {
            if (hideTargets != null && hideTargets.Length > 0)
            {
                return;
            }

            List<Transform> matches = new();
            for (int i = 0; i < DefaultHideTargetNames.Length; i++)
            {
                Transform child = transform.Find(DefaultHideTargetNames[i]);
                if (child != null)
                {
                    matches.Add(child);
                }
            }

            hideTargets = matches.ToArray();
        }

        private void ResolveTargets()
        {
            AutoBindHideTargets();

            resolvedTargets.Clear();
            AddTargets(hideTargets);
            AddTargets(extraHideTargets);
        }

        private void AddTargets(Transform[] targets)
        {
            if (targets == null)
            {
                return;
            }

            for (int i = 0; i < targets.Length; i++)
            {
                Transform target = targets[i];
                if (target != null && !resolvedTargets.Contains(target))
                {
                    resolvedTargets.Add(target);
                }
            }
        }

        private void CacheActiveStates()
        {
            originalActiveStates.Clear();
            for (int i = 0; i < resolvedTargets.Count; i++)
            {
                Transform target = resolvedTargets[i];
                originalActiveStates.Add(target != null && target.gameObject.activeSelf);
            }
        }
    }
}
