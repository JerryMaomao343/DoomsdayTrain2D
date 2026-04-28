using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class ExpandableButtonPanel2D : MonoBehaviour
    {
        [SerializeField] private RectTransform alignmentAnchor;
        [SerializeField, Min(0f)] private float collapsedWidthPadding = 0f;

        private RectTransform panelRect;
        private float expandedWidth;
        private float collapsedWidth;
        private float panelHeight;
        private float alignmentOffsetFromLeft;
        private Tween activeTween;

        public RectTransform PanelRect => panelRect != null ? panelRect : panelRect = transform as RectTransform;

        private void Reset()
        {
            AutoBind();
            InitializeLayout();
        }

        private void Awake()
        {
            AutoBind();
            InitializeLayout();
        }

        private void OnValidate()
        {
            AutoBind();
            InitializeLayout();
        }

        public Tween OpenFrom(
            RectTransform sourceButtonRect,
            Canvas ownerCanvas,
            Vector2 offset,
            float duration,
            float targetExpandedWidth = -1f)
        {
            InitializeLayout();
            if (targetExpandedWidth > 0f)
            {
                expandedWidth = Mathf.Max(targetExpandedWidth, 1f);
            }

            PositionAt(sourceButtonRect, ownerCanvas, offset);
            gameObject.SetActive(true);
            PanelRect.localScale = Vector3.one;
            PanelRect.SetAsLastSibling();
            collapsedWidth = ResolveCollapsedWidth(sourceButtonRect);
            SetWidth(collapsedWidth);
            activeTween?.Kill();
            activeTween = DOTween.To(GetWidth, SetWidth, expandedWidth, duration).SetEase(Ease.OutCubic);
            return activeTween;
        }

        public Tween Close(bool instant, float duration, Action onClosed)
        {
            activeTween?.Kill();
            if (instant)
            {
                SetWidth(collapsedWidth);
                gameObject.SetActive(false);
                onClosed?.Invoke();
                return null;
            }

            activeTween = DOTween.To(GetWidth, SetWidth, collapsedWidth, duration)
                .SetEase(Ease.InCubic)
                .OnComplete(() =>
                {
                    gameObject.SetActive(false);
                    onClosed?.Invoke();
                });

            return activeTween;
        }

        private void AutoBind()
        {
            alignmentAnchor ??= transform.Find("ExtendCenterPoint") as RectTransform;
            alignmentAnchor ??= transform.Find("PilotPanelHeaderVisual/ExtendCenterPoint") as RectTransform;
            alignmentAnchor ??= transform.Find("PilotPanelHeaderVisual") as RectTransform;
            panelRect ??= transform as RectTransform;
        }

        private void InitializeLayout()
        {
            if (PanelRect == null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();

            expandedWidth = Mathf.Max(1f, PanelRect.rect.width > 0f ? PanelRect.rect.width : PanelRect.sizeDelta.x);
            panelHeight = Mathf.Max(1f, PanelRect.rect.height > 0f ? PanelRect.rect.height : PanelRect.sizeDelta.y);
            alignmentOffsetFromLeft = ResolveAlignmentOffsetFromLeft();
            PanelRect.pivot = new Vector2(0f, 0.5f);
            PanelRect.localScale = Vector3.one;
            collapsedWidth = Mathf.Clamp(Mathf.Max(1f, alignmentOffsetFromLeft * 2f), 1f, expandedWidth);
            SetWidth(Mathf.Clamp(GetWidth(), collapsedWidth, expandedWidth));
        }

        private void PositionAt(RectTransform sourceButtonRect, Canvas ownerCanvas, Vector2 offset)
        {
            if (sourceButtonRect == null || PanelRect.parent is not RectTransform parentRect)
            {
                return;
            }

            Vector3 buttonAnchorWorldPoint = sourceButtonRect.TransformPoint(sourceButtonRect.rect.center);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parentRect,
                RectTransformUtility.WorldToScreenPoint(ownerCanvas != null ? ownerCanvas.worldCamera : null, buttonAnchorWorldPoint),
                ownerCanvas != null ? ownerCanvas.worldCamera : null,
                out Vector2 localPoint);

            if (alignmentAnchor == null)
            {
                PanelRect.anchoredPosition = localPoint + offset;
                return;
            }

            PanelRect.anchoredPosition = localPoint - new Vector2(alignmentOffsetFromLeft, 0f) + offset;
        }

        private float GetWidth()
        {
            return PanelRect != null ? PanelRect.sizeDelta.x : 0f;
        }

        private void SetWidth(float width)
        {
            if (PanelRect == null)
            {
                return;
            }

            PanelRect.sizeDelta = new Vector2(width, panelHeight);
        }

        private float ResolveAlignmentOffsetFromLeft()
        {
            if (alignmentAnchor == null)
            {
                return expandedWidth * 0.5f;
            }

            float anchorReferenceX = expandedWidth * alignmentAnchor.anchorMin.x;
            float anchorOffset = anchorReferenceX + alignmentAnchor.anchoredPosition.x;
            return Mathf.Clamp(anchorOffset, 0f, expandedWidth);
        }

        private float ResolveCollapsedWidth(RectTransform sourceButtonRect)
        {
            float buttonWidth = sourceButtonRect != null ? sourceButtonRect.rect.width : 0f;
            float preferredWidth = Mathf.Max(buttonWidth, alignmentOffsetFromLeft * 2f) + collapsedWidthPadding;
            return Mathf.Clamp(preferredWidth, 1f, expandedWidth);
        }

        private void OnDestroy()
        {
            activeTween?.Kill();
        }
    }
}
