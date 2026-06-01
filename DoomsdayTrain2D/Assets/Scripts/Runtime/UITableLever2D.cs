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
        [SerializeField] private RectTransform minPoint;
        [SerializeField] private RectTransform maxPoint;
        [SerializeField, Min(0.01f)] private float returnDuration = 0.18f;
        [SerializeField, Min(0.01f)] private float latchDuration = 0.08f;
        [SerializeField, Min(0f)] private float latchScale = 1.06f;

        private RectTransform leverRoot;
        private RectTransform leverParent;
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
            AnimateLeverTo(GetMinLocalPosition(), returnDuration);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!interactable)
            {
                return;
            }

            RuntimeAudioSystem2D.PlayTableLeverTouch();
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
            if (!TryGetLocalPointerInParent(eventData, out Vector2 localPointer))
            {
                return;
            }

            Vector2 minLocal = GetMinLocalPosition();
            Vector2 maxLocal = GetMaxLocalPosition();
            Vector2 axis = maxLocal - minLocal;
            float axisLengthSqr = axis.sqrMagnitude;
            if (axisLengthSqr <= Mathf.Epsilon)
            {
                SetLeverLocalPosition(minLocal);
                return;
            }

            float t = Mathf.Clamp01(Vector2.Dot(localPointer - minLocal, axis) / axisLengthSqr);
            Vector2 headPosition = Vector2.LerpUnclamped(minLocal, maxLocal, t);
            SetLeverLocalPosition(headPosition);

            if (!pulled && t >= 0.999f)
            {
                pulled = true;
                dragging = false;
                RuntimeAudioSystem2D.PlayTableLeverTouch();
                PlayLatchAnimation(maxLocal);
                Pulled?.Invoke();
            }
        }

        private void ResolveReferences()
        {
            if (leverRoot == null) leverRoot = transform as RectTransform;
            if (leverParent == null && leverRoot != null) leverParent = leverRoot.parent as RectTransform;
            if (ownerCanvas == null) ownerCanvas = GetComponentInParent<Canvas>();
            if (ownerCanvas != null)
            {
                eventCamera = ownerCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : ownerCanvas.worldCamera;
            }

            if (minPoint == null && leverParent != null) minPoint = leverParent.Find("Pivot/Min") as RectTransform;
            if (maxPoint == null && leverParent != null) maxPoint = leverParent.Find("Pivot/Max") as RectTransform;
        }

        private bool IsReady()
        {
            return leverRoot != null && leverParent != null && minPoint != null && maxPoint != null;
        }

        private Vector2 GetMinLocalPosition()
        {
            return leverParent.InverseTransformPoint(minPoint.position);
        }

        private Vector2 GetMaxLocalPosition()
        {
            return leverParent.InverseTransformPoint(maxPoint.position);
        }

        private void SnapToMinImmediate()
        {
            if (!IsReady())
            {
                return;
            }

            SetLeverLocalPosition(GetMinLocalPosition());
        }

        private void AnimateLeverTo(Vector2 parentLocal, float duration)
        {
            KillTweens();
            if (!IsReady())
            {
                return;
            }

            if (duration <= 0f)
            {
                SetLeverLocalPosition(parentLocal);
                return;
            }

            var rt = leverRoot;
            Vector2 start = rt.localPosition;
            moveTween = DOTween
                .To(() => start, v =>
                {
                    if (rt != null)
                    {
                        rt.localPosition = new Vector3(v.x, v.y, rt.localPosition.z);
                    }
                    start = v;
                }, parentLocal, duration)
                .SetEase(Ease.OutCubic);
        }

        private void PlayLatchAnimation(Vector2 maxLocal)
        {
            KillTweens();
            SetLeverLocalPosition(maxLocal);
            latchSequence = DOTween.Sequence();
            latchSequence.Append(leverRoot.DOScale(latchScale, latchDuration * 0.5f).SetEase(Ease.OutCubic));
            latchSequence.Append(leverRoot.DOScale(1f, latchDuration * 0.5f).SetEase(Ease.OutBack));
        }

        private bool TryGetLocalPointerInParent(PointerEventData eventData, out Vector2 localPoint)
        {
            if (leverParent == null)
            {
                localPoint = Vector2.zero;
                return false;
            }

            return RectTransformUtility.ScreenPointToLocalPointInRectangle(
                leverParent,
                eventData.position,
                eventData.pressEventCamera != null ? eventData.pressEventCamera : eventCamera,
                out localPoint);
        }

        private void SetLeverLocalPosition(Vector2 parentLocal)
        {
            Vector3 lp = leverRoot.localPosition;
            leverRoot.localPosition = new Vector3(parentLocal.x, parentLocal.y, lp.z);
        }

        private void RestoreScale()
        {
            if (leverRoot != null)
            {
                leverRoot.localScale = Vector3.one;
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
