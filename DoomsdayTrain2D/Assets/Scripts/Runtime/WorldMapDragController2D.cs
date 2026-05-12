using UnityEngine;
using UnityEngine.EventSystems;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class WorldMapDragController2D : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private RectTransform viewport;
        [SerializeField] private RectTransform mapContent;
        [SerializeField, Min(0f)] private float edgePadding = 0f;
        [SerializeField, Min(0.1f)] private float dragSensitivity = 1f;
        [SerializeField] private bool clampOnEnable = false;

        private Vector2 dragStartPointerLocal;
        private Vector2 dragStartMapPosition;
        private bool dragging;

        private void Reset()
        {
            AutoBind();
        }

        private void Awake()
        {
            AutoBind();
        }

        private void OnEnable()
        {
            if (clampOnEnable)
            {
                ClampToBounds();
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled && dragging)
            {
                ClampToBounds();
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            AutoBind();
            if (viewport == null || mapContent == null)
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

            dragStartMapPosition = mapContent.anchoredPosition;
            dragging = true;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!dragging || viewport == null || mapContent == null)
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
            mapContent.anchoredPosition = ClampPosition(dragStartMapPosition + delta);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            dragging = false;
            ClampToBounds();
        }

        [ContextMenu("Clamp To Bounds")]
        public void ClampToBounds()
        {
            AutoBind();
            if (mapContent == null)
            {
                return;
            }

            mapContent.anchoredPosition = ClampPosition(mapContent.anchoredPosition);
        }

        private Vector2 ClampPosition(Vector2 position)
        {
            if (viewport == null || mapContent == null)
            {
                return position;
            }

            Rect viewportRect = viewport.rect;
            Rect mapRect = mapContent.rect;
            Vector2 viewportSize = viewportRect.size;
            Vector2 mapSize = Vector2.Scale(mapRect.size, mapContent.localScale);

            float horizontalLimit = Mathf.Max(0f, (mapSize.x - viewportSize.x) * 0.5f + edgePadding);
            float verticalLimit = Mathf.Max(0f, (mapSize.y - viewportSize.y) * 0.5f + edgePadding);

            return new Vector2(
                Mathf.Clamp(position.x, -horizontalLimit, horizontalLimit),
                Mathf.Clamp(position.y, -verticalLimit, verticalLimit));
        }

        private void AutoBind()
        {
            viewport ??= transform as RectTransform;
            mapContent ??= transform.Find("MapColor") as RectTransform;
            if (mapContent == null && transform is RectTransform rectTransform)
            {
                mapContent = rectTransform;
            }
        }
    }
}
