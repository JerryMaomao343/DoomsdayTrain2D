using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UITableBoardDragViewport2D : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private RectTransform viewport;
        [SerializeField] private RectTransform content;
        [SerializeField, Min(0.1f)] private float dragSensitivity = 1f;
        [SerializeField, Min(0f)] private float edgePadding = 0f;
        [SerializeField, Min(0.01f)] private float focusDuration = 0.22f;
        [SerializeField] private Ease focusEase = Ease.OutCubic;
        [SerializeField] private bool addRectMask = true;

        private Vector2 dragStartPointerLocal;
        private Vector2 dragStartContentPosition;
        private Tween focusTween;
        private bool dragging;

        public bool IsDragging => dragging;
        public RectTransform Content => content;

        private void Reset()
        {
            AutoBind();
        }

        private void Awake()
        {
            AutoBind();
            EnsureViewportMask();
        }

        private void OnEnable()
        {
            AutoBind();
            EnsureViewportMask();
            ClampHorizontally();
        }

        private void OnDisable()
        {
            dragging = false;
            KillFocusTween();
        }

        private void OnDestroy()
        {
            KillFocusTween();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            ClampHorizontally();
        }

        public void Configure(RectTransform viewportRect, RectTransform contentRect)
        {
            viewport = viewportRect;
            content = contentRect;
            EnsureViewportMask();
            ClampHorizontally();
        }

        public void SetContentSize(Vector2 size)
        {
            AutoBind();
            if (content == null)
            {
                return;
            }

            content.sizeDelta = new Vector2(Mathf.Max(1f, size.x), Mathf.Max(1f, size.y));
            ClampHorizontally();
        }

        public void FocusOn(RectTransform target, bool instant)
        {
            if (target == null || content == null)
            {
                return;
            }

            Vector2 localPoint = content.InverseTransformPoint(target.TransformPoint(target.rect.center));
            FocusOnLocalPoint(localPoint, instant);
        }

        public void FocusOnLocalPoint(Vector2 contentLocalPoint, bool instant)
        {
            Tween tween = CreateFocusTween(contentLocalPoint, instant ? 0f : focusDuration, focusEase);
            if (tween == null)
            {
                return;
            }

            KillFocusTween();
            if (instant || focusDuration <= 0f)
            {
                tween.Complete();
                tween.Kill();
                return;
            }

            focusTween = tween;
        }

        public Tween CreateFocusTween(Vector2 contentLocalPoint, float duration)
        {
            return CreateFocusTween(contentLocalPoint, duration, focusEase);
        }

        public void FocusOnHorizontalLocalPoint(float contentLocalX, bool instant)
        {
            Tween tween = CreateHorizontalFocusTween(contentLocalX, instant ? 0f : focusDuration, focusEase);
            if (tween == null)
            {
                return;
            }

            KillFocusTween();
            if (instant || focusDuration <= 0f)
            {
                tween.Complete();
                tween.Kill();
                return;
            }

            focusTween = tween;
        }

        public Tween CreateHorizontalFocusTween(float contentLocalX, float duration)
        {
            return CreateHorizontalFocusTween(contentLocalX, duration, focusEase);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            AutoBind();
            if (viewport == null || content == null)
            {
                return;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    viewport,
                    eventData.position,
                    eventData.pressEventCamera,
                    out dragStartPointerLocal))
            {
                return;
            }

            KillFocusTween();
            dragStartContentPosition = content.anchoredPosition;
            dragging = true;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!dragging || viewport == null || content == null)
            {
                return;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    viewport,
                    eventData.position,
                    eventData.pressEventCamera,
                    out Vector2 pointerLocal))
            {
                return;
            }

            Vector2 delta = (pointerLocal - dragStartPointerLocal) * dragSensitivity;
            content.anchoredPosition = new Vector2(
                ClampHorizontal(dragStartContentPosition.x + delta.x),
                dragStartContentPosition.y);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            dragging = false;
            ClampHorizontally();
        }

        [ContextMenu("Clamp To Bounds")]
        public void ClampToBounds()
        {
            AutoBind();
            if (content == null)
            {
                return;
            }

            content.anchoredPosition = ClampPosition(content.anchoredPosition);
        }

        public void CenterHorizontally()
        {
            AutoBind();
            if (content == null)
            {
                return;
            }

            Vector2 position = content.anchoredPosition;
            position.x = ClampHorizontal(0f);
            content.anchoredPosition = position;
        }

        public void ClampHorizontally()
        {
            AutoBind();
            if (content == null)
            {
                return;
            }

            Vector2 position = content.anchoredPosition;
            position.x = ClampHorizontal(position.x);
            content.anchoredPosition = position;
        }

        private Tween CreateFocusTween(Vector2 contentLocalPoint, float duration, Ease ease)
        {
            AutoBind();
            if (content == null)
            {
                return null;
            }

            Vector2 desiredPosition = ClampPosition(-Vector2.Scale(contentLocalPoint, content.localScale));
            if (duration <= 0f || !Application.isPlaying)
            {
                content.anchoredPosition = desiredPosition;
                return null;
            }

            return TweenAnchorPosition(content, desiredPosition, duration).SetEase(ease);
        }

        private Tween CreateHorizontalFocusTween(float contentLocalX, float duration, Ease ease)
        {
            AutoBind();
            if (content == null)
            {
                return null;
            }

            Vector2 currentPosition = content.anchoredPosition;
            Vector2 desiredPosition = new(ClampHorizontal(-contentLocalX * content.localScale.x), currentPosition.y);
            if (duration <= 0f || !Application.isPlaying)
            {
                content.anchoredPosition = desiredPosition;
                return null;
            }

            return TweenAnchorPosition(content, desiredPosition, duration).SetEase(ease);
        }

        private Vector2 ClampPosition(Vector2 position)
        {
            AutoBind();
            if (viewport == null || content == null)
            {
                return position;
            }

            Vector2 viewportSize = viewport.rect.size;
            Vector2 contentSize = Vector2.Scale(content.rect.size, content.localScale);
            float horizontalLimit = Mathf.Max(0f, (contentSize.x - viewportSize.x) * 0.5f + edgePadding);
            float verticalLimit = Mathf.Max(0f, (contentSize.y - viewportSize.y) * 0.5f + edgePadding);

            return new Vector2(
                Mathf.Clamp(position.x, -horizontalLimit, horizontalLimit),
                Mathf.Clamp(position.y, -verticalLimit, verticalLimit));
        }

        private float ClampHorizontal(float x)
        {
            AutoBind();
            if (viewport == null || content == null)
            {
                return x;
            }

            Vector2 viewportSize = viewport.rect.size;
            Vector2 contentSize = Vector2.Scale(content.rect.size, content.localScale);
            float horizontalLimit = Mathf.Max(0f, (contentSize.x - viewportSize.x) * 0.5f + edgePadding);
            return Mathf.Clamp(x, -horizontalLimit, horizontalLimit);
        }

        private void AutoBind()
        {
            viewport ??= transform as RectTransform;
            if (content == null && transform.childCount > 0)
            {
                content = transform.GetChild(0) as RectTransform;
            }
        }

        private void EnsureViewportMask()
        {
            if (!addRectMask || viewport == null)
            {
                return;
            }

            if (viewport.GetComponent<RectMask2D>() == null)
            {
                viewport.gameObject.AddComponent<RectMask2D>();
            }
        }

        private void KillFocusTween()
        {
            focusTween?.Kill();
            focusTween = null;
        }

        private static Tween TweenAnchorPosition(RectTransform target, Vector2 endValue, float duration)
        {
            return DOTween.To(
                () => target != null ? target.anchoredPosition : endValue,
                value =>
                {
                    if (target != null)
                    {
                        target.anchoredPosition = value;
                    }
                },
                endValue,
                duration);
        }
    }
}
