using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UITableLever2D : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private RectTransform movingAnchor;
        [SerializeField] private RectTransform minPoint;
        [SerializeField] private RectTransform maxPoint;
        [SerializeField, Min(0.01f)] private float returnDuration = 0.18f;
        [SerializeField, Min(0.01f)] private float latchDuration = 0.08f;
        [SerializeField, Min(0f)] private float latchScale = 1.06f;

        private RectTransform leverRoot;
        private Canvas ownerCanvas;
        private Camera eventCamera;
        private Tween moveTween;
        private Sequence latchSequence;
        private bool interactable = true;
        private bool dragging;
        private bool pulled;

        public event Action Pulled;
        public bool IsInteractable => interactable;

        private void Awake()
        {
            ResolveReferences();
            SnapToMinImmediate();
        }

        private void OnDisable()
        {
            dragging = false;
            pulled = false;
            KillTweens();
            RestoreScale();
        }

        private void OnDestroy()
        {
            KillTweens();
        }

        public void SetInteractable(bool value)
        {
            interactable = value;
            if (!value)
            {
                dragging = false;
            }
        }

        public void ReleaseToMin()
        {
            ResolveReferences();
            dragging = false;
            pulled = false;
            RestoreScale();
            AnimateHeadTo(GetMinLocalPosition(), returnDuration);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!interactable)
            {
                return;
            }

            ResolveReferences();
            if (!IsReady())
            {
                return;
            }

            dragging = true;
            pulled = false;
            KillTweens();
            RestoreScale();
            UpdateDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!dragging || !interactable)
            {
                return;
            }

            UpdateDrag(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!dragging)
            {
                return;
            }

            dragging = false;
            if (!pulled)
            {
                ReleaseToMin();
            }
        }

        private void UpdateDrag(PointerEventData eventData)
        {
            if (!TryGetLocalPointerOnLever(eventData, out Vector2 localPointer))
            {
                return;
            }

            Vector2 minLocal = GetMinLocalPosition();
            Vector2 maxLocal = GetMaxLocalPosition();
            Vector2 axis = maxLocal - minLocal;
            float axisLengthSqr = axis.sqrMagnitude;
            if (axisLengthSqr <= Mathf.Epsilon)
            {
                SetHeadPosition(minLocal);
                return;
            }

            float t = Mathf.Clamp01(Vector2.Dot(localPointer - minLocal, axis) / axisLengthSqr);
            Vector2 headPosition = Vector2.LerpUnclamped(minLocal, maxLocal, t);
            SetHeadPosition(headPosition);

            if (!pulled && t >= 0.999f)
            {
                pulled = true;
                dragging = false;
                PlayLatchAnimation(maxLocal);
                Pulled?.Invoke();
            }
        }

        private void ResolveReferences()
        {
            leverRoot ??= transform as RectTransform;
            ownerCanvas ??= GetComponentInParent<Canvas>();
            if (ownerCanvas != null)
            {
                eventCamera = ownerCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : ownerCanvas.worldCamera;
            }

            movingAnchor ??= transform.Find("Handle") as RectTransform;
            minPoint ??= transform.parent != null ? transform.parent.Find("Pivot/Min") as RectTransform : null;
            maxPoint ??= transform.parent != null ? transform.parent.Find("Pivot/Max") as RectTransform : null;
        }

        private bool IsReady()
        {
            return leverRoot != null && movingAnchor != null && minPoint != null && maxPoint != null;
        }

        private Vector2 GetMinLocalPosition()
        {
            return leverRoot.InverseTransformPoint(minPoint.position);
        }

        private Vector2 GetMaxLocalPosition()
        {
            return leverRoot.InverseTransformPoint(maxPoint.position);
        }

        private void SnapToMinImmediate()
        {
            if (!IsReady())
            {
                return;
            }

            SetHeadPosition(GetMinLocalPosition());
        }

        private void AnimateHeadTo(Vector2 localPosition, float duration)
        {
            KillTweens();
            if (!IsReady())
            {
                return;
            }

            if (duration <= 0f)
            {
                SetHeadPosition(localPosition);
                return;
            }

            var rt = movingAnchor;
            moveTween = DOTween.To(() => rt.anchoredPosition, v => rt.anchoredPosition = v, localPosition, duration).SetEase(Ease.OutCubic);
        }

        private void PlayLatchAnimation(Vector2 maxLocal)
        {
            KillTweens();
            SetHeadPosition(maxLocal);
            latchSequence = DOTween.Sequence();
            latchSequence.Append(movingAnchor.DOScale(latchScale, latchDuration * 0.5f).SetEase(Ease.OutCubic));
            latchSequence.Append(movingAnchor.DOScale(1f, latchDuration * 0.5f).SetEase(Ease.OutBack));
        }

        private bool TryGetLocalPointerOnLever(PointerEventData eventData, out Vector2 localPoint)
        {
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(
                leverRoot,
                eventData.position,
                eventData.pressEventCamera != null ? eventData.pressEventCamera : eventCamera,
                out localPoint);
        }

        private void SetHeadPosition(Vector2 localPosition)
        {
            movingAnchor.anchoredPosition = localPosition;
        }

        private void RestoreScale()
        {
            if (movingAnchor != null)
            {
                movingAnchor.localScale = Vector3.one;
            }
        }

        private void KillTweens()
        {
            moveTween?.Kill();
            moveTween = null;
            latchSequence?.Kill();
            latchSequence = null;
        }
    }
}
