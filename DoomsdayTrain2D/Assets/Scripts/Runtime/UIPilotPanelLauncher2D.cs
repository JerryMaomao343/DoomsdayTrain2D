using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UIPilotPanelLauncher2D : MonoBehaviour
    {
        [SerializeField] private PilotListPanelView2D panelPrefab;
        [SerializeField] private PilotListPanelView2D embeddedPanel;
        [SerializeField] private Vector2 panelOffset = Vector2.zero;
        [SerializeField, Min(0.01f)] private float openDuration = 0.22f;
        [SerializeField, Min(0.01f)] private float closeDuration = 0.16f;

        private PilotListPanelView2D panel;
        private ExpandableButtonPanel2D expandablePanel;
        private UIRuntimePanelRegistry2D panelRegistry;
        private Tween tween;
        private UnityAction mapClicked;

        public bool IsOpen { get; private set; }
        public PilotListPanelView2D Panel => panel;

        private void OnDestroy()
        {
            tween?.Kill();
            DestroyRuntimePanel();
        }

        public void Configure(
            PilotListPanelView2D sourcePrefab,
            PilotListPanelView2D sourceEmbeddedPanel,
            Vector2 offset,
            float openSeconds,
            float closeSeconds,
            UnityAction onMapClicked)
        {
            panelPrefab = sourcePrefab;
            embeddedPanel = sourceEmbeddedPanel;
            panelOffset = offset;
            openDuration = Mathf.Max(0.01f, openSeconds);
            closeDuration = Mathf.Max(0.01f, closeSeconds);
            mapClicked = onMapClicked;

            if (embeddedPanel != null)
            {
                embeddedPanel.gameObject.SetActive(false);
            }
        }

        public void SetPanelRegistry(UIRuntimePanelRegistry2D registry)
        {
            panelRegistry = registry;
        }

        public void Open(RectTransform sourceButton, Canvas ownerCanvas, RectTransform host)
        {
            EnsurePanel(host);
            if (expandablePanel == null || sourceButton == null)
            {
                return;
            }

            tween?.Kill();
            expandablePanel.gameObject.SetActive(true);
            tween = expandablePanel.OpenFrom(
                sourceButton,
                ownerCanvas,
                panelOffset,
                openDuration,
                GetSourcePanelWidth())
                .OnKill(() => tween = null);
            IsOpen = true;
        }

        public void Close(bool instant, Action onClosed = null)
        {
            if (expandablePanel == null)
            {
                IsOpen = false;
                onClosed?.Invoke();
                return;
            }

            tween?.Kill();
            tween = expandablePanel.Close(instant, closeDuration, () =>
            {
                DestroyRuntimePanel();
                onClosed?.Invoke();
            });

            if (instant)
            {
                DestroyRuntimePanel();
                onClosed?.Invoke();
            }

            IsOpen = false;
        }

        private void EnsurePanel(RectTransform host)
        {
            if (panel != null && expandablePanel != null)
            {
                return;
            }

            PilotListPanelView2D sourcePanel = panelPrefab != null ? panelPrefab : embeddedPanel;
            if (sourcePanel == null || host == null)
            {
                panel = null;
                expandablePanel = null;
                return;
            }

            panel = panelRegistry != null
                ? panelRegistry.GetOrCreate("window:pilot-panel", sourcePanel, UILayer2D.Screen, "UIPilotListPanel_Runtime")
                : Instantiate(sourcePanel, host);

            if (panel == null)
            {
                expandablePanel = null;
                return;
            }

            if (panelRegistry == null)
            {
                panel.name = "UIPilotListPanel_Runtime";
            }

            expandablePanel = panel.GetComponent<ExpandableButtonPanel2D>();
            panel.gameObject.SetActive(false);
            ConfigureButtons(panel);
        }

        private void ConfigureButtons(PilotListPanelView2D targetPanel)
        {
            if (targetPanel == null)
            {
                return;
            }

            DisableButton(targetPanel.BrakeButton);
            DisableButton(targetPanel.ContinueButton);
            RebindButton(targetPanel.MapButton, mapClicked);
        }

        private void DestroyRuntimePanel()
        {
            if (panel != null && panelRegistry == null)
            {
                Destroy(panel.gameObject);
            }

            panel = null;
            expandablePanel = null;
        }

        private float GetSourcePanelWidth()
        {
            RectTransform sourceRect = null;
            if (panelPrefab != null)
            {
                sourceRect = panelPrefab.transform as RectTransform;
            }
            else if (embeddedPanel != null)
            {
                sourceRect = embeddedPanel.transform as RectTransform;
            }

            if (sourceRect == null)
            {
                return -1f;
            }

            return sourceRect.rect.width > 0f ? sourceRect.rect.width : sourceRect.sizeDelta.x;
        }

        private static void RebindButton(Button button, UnityAction action)
        {
            if (button == null)
            {
                return;
            }

            button.onClick.RemoveAllListeners();
            if (action != null)
            {
                button.onClick.AddListener(action);
            }
        }

        private static void DisableButton(Button button)
        {
            if (button == null)
            {
                return;
            }

            button.onClick.RemoveAllListeners();
            button.interactable = false;
            button.gameObject.SetActive(false);
        }
    }
}
