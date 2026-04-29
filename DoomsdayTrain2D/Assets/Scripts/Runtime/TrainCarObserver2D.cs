using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteFadeGroup2D))]
    public sealed class TrainCarObserver2D : MonoBehaviour
    {
        private static readonly string[] DefaultHideTargetNames = { "Top", "Left", "Front" };

        [SerializeField] private Transform[] hideTargets = Array.Empty<Transform>();
        [SerializeField] private Transform[] extraHideTargets = Array.Empty<Transform>();
        [SerializeField] private SpriteFadeGroup2D fadeGroup;

        private readonly List<Transform> resolvedTargets = new();
        private readonly List<bool> originalActiveStates = new();

        public bool IsTransparent { get; private set; }

        private void Reset()
        {
            AutoBind();
        }

        private void OnValidate()
        {
            AutoBind();
        }

        private void Awake()
        {
            AutoBind();
            RebuildResolvedTargets();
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
            RebuildResolvedTargets();
            if (resolvedTargets.Count == 0 || fadeGroup == null)
            {
                return;
            }

            IsTransparent = true;
            fadeGroup.FadeOutTargets(resolvedTargets);
        }

        public void SetOpaque()
        {
            if (resolvedTargets.Count == 0)
            {
                RebuildResolvedTargets();
            }

            if (resolvedTargets.Count == 0 || fadeGroup == null)
            {
                IsTransparent = false;
                return;
            }

            fadeGroup.FadeInTargets(resolvedTargets, originalActiveStates);
            IsTransparent = false;
        }

        private void AutoBind()
        {
            fadeGroup ??= GetComponent<SpriteFadeGroup2D>();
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

        private void RebuildResolvedTargets()
        {
            resolvedTargets.Clear();
            originalActiveStates.Clear();

            AddTargets(hideTargets);
            AddTargets(extraHideTargets);

            for (int i = 0; i < resolvedTargets.Count; i++)
            {
                Transform target = resolvedTargets[i];
                originalActiveStates.Add(target != null && target.gameObject.activeSelf);
            }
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
    }
}
