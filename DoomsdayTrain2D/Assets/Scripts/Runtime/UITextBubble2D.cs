using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UITextBubble2D : MonoBehaviour, IPooledRuntimeObject2D
    {
        [SerializeField] private TMP_Text labelText;
        [SerializeField] private Image bubbleBackground;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform targetPoint;
        [SerializeField, Min(0.05f)] private float riseDistance = 44f;
        [SerializeField, Min(0f)] private float slamDropDistance = 90f;
        [SerializeField, Min(0f)] private float slamBounceDistance = 14f;
        [SerializeField, Min(0.05f)] private float lifeTime = 0.78f;
        [SerializeField] private Vector3 impactSquashScale = new(1.22f, 0.72f, 1f);
        [SerializeField] private Vector3 impactStretchScale = new(0.92f, 1.18f, 1f);
        [SerializeField] private Vector3 settleScale = Vector3.one;
        [SerializeField] private Vector3 wobbleRotation = new(0f, 0f, 9f);
        [SerializeField] private Color bubbleColor = new(1f, 1f, 1f, 0f);
        [SerializeField] private Color textColor = Color.white;

        private RectTransform rectTransform;
        private Sequence sequence;
        private float defaultFontSize;
        private bool hasDefaultFontSize;

        private void Awake()
        {
            AutoBind();
        }

        private void OnValidate()
        {
            AutoBind();
        }

        private void OnDisable()
        {
            KillTween();
        }

        private void OnDestroy()
        {
            KillTween();
        }

        public void Play(RectTransform anchor, string text, Canvas canvasOverride = null, Camera cameraOverride = null, float duration = -1f, Vector2 impactOffset = default)
        {
            Play(anchor, text, canvasOverride, cameraOverride, duration, impactOffset, 0f);
        }

        public void Play(RectTransform anchor, string text, Canvas canvasOverride, Camera cameraOverride, float duration, Vector2 impactOffset, float fontSizeOverride)
        {
            AutoBind();
            KillTween();

            if (rectTransform == null)
            {
                return;
            }

            Canvas ownerCanvas = canvasOverride != null ? canvasOverride : GetComponentInParent<Canvas>();
            RectTransform canvasRect = ownerCanvas != null ? ownerCanvas.transform as RectTransform : null;
            if (canvasRect == null)
            {
                return;
            }

            Camera uiCamera = ownerCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? (cameraOverride != null ? cameraOverride : ownerCanvas.worldCamera)
                : null;

            Vector2 anchorPoint = ResolveAnchorPoint(anchor, uiCamera, canvasRect);
            Vector2 offset = targetPoint != null ? targetPoint.anchoredPosition : Vector2.zero;

            ApplyLabelVisual(text, fontSizeOverride);

            if (bubbleBackground != null)
            {
                bubbleBackground.color = bubbleColor;
            }

            rectTransform.SetParent(canvasRect, false);
            Vector2 impactPoint = anchorPoint - offset + impactOffset;
            rectTransform.anchoredPosition = impactPoint + new Vector2(0f, slamDropDistance);
            rectTransform.localScale = impactStretchScale;
            rectTransform.localRotation = Quaternion.Euler(0f, 0f, -wobbleRotation.z);

            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
            }

            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            float runDuration = duration > 0f ? duration : lifeTime;
            float driftDuration = Mathf.Max(0.18f, runDuration - 0.36f);
            sequence = DOTween.Sequence();
            sequence.Append(DOTween.To(() => canvasGroup.alpha, value => canvasGroup.alpha = value, 1f, 0.04f).SetEase(Ease.OutQuad));
            sequence.Join(TweenAnchoredPosition(impactPoint, 0.13f).SetEase(Ease.InQuad));
            sequence.Join(rectTransform.DOScale(impactSquashScale, 0.13f).SetEase(Ease.InQuad));
            sequence.Join(rectTransform.DORotate(wobbleRotation, 0.13f, RotateMode.FastBeyond360).SetEase(Ease.InQuad));
            sequence.Append(TweenAnchoredPosition(impactPoint + new Vector2(0f, slamBounceDistance), 0.08f).SetEase(Ease.OutQuad));
            sequence.Join(rectTransform.DOScale(impactStretchScale, 0.08f).SetEase(Ease.OutQuad));
            sequence.Append(TweenAnchoredPosition(impactPoint, 0.07f).SetEase(Ease.InQuad));
            sequence.Join(rectTransform.DOScale(settleScale * 1.08f, 0.07f).SetEase(Ease.OutBack));
            sequence.Append(rectTransform.DOScale(settleScale, 0.08f).SetEase(Ease.OutBack));
            sequence.Join(rectTransform.DORotate(Vector3.zero, 0.08f).SetEase(Ease.OutBack));
            sequence.Append(TweenAnchoredPosition(impactPoint + new Vector2(0f, riseDistance), driftDuration).SetEase(Ease.OutCubic));
            sequence.Join(DOTween.To(() => canvasGroup.alpha, value => canvasGroup.alpha = value, 0f, Mathf.Min(0.18f, driftDuration)).SetEase(Ease.InQuad).SetDelay(Mathf.Max(0f, driftDuration - 0.18f)));
            sequence.OnComplete(Release);
        }

        public void PlayAtWorldPosition(Vector3 worldPosition, string text, Canvas canvasOverride = null, Camera cameraOverride = null, float duration = -1f, Vector2 impactOffset = default)
        {
            PlayAtWorldPosition(worldPosition, text, canvasOverride, cameraOverride, duration, impactOffset, 0f);
        }

        public void PlayAtWorldPosition(Vector3 worldPosition, string text, Canvas canvasOverride, Camera cameraOverride, float duration, Vector2 impactOffset, float fontSizeOverride)
        {
            AutoBind();
            KillTween();

            if (rectTransform == null)
            {
                return;
            }

            Canvas ownerCanvas = canvasOverride != null ? canvasOverride : GetComponentInParent<Canvas>();
            RectTransform canvasRect = ownerCanvas != null ? ownerCanvas.transform as RectTransform : null;
            if (canvasRect == null)
            {
                return;
            }

            Camera uiCamera = ownerCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? (cameraOverride != null ? cameraOverride : ownerCanvas.worldCamera)
                : null;

            Vector2 anchorPoint = ResolveWorldAnchorPoint(worldPosition, uiCamera, canvasRect);
            Vector2 offset = targetPoint != null ? targetPoint.anchoredPosition : Vector2.zero;

            ApplyLabelVisual(text, fontSizeOverride);

            if (bubbleBackground != null)
            {
                bubbleBackground.color = bubbleColor;
            }

            rectTransform.SetParent(canvasRect, false);
            Vector2 impactPoint = anchorPoint - offset + impactOffset;
            rectTransform.anchoredPosition = impactPoint + new Vector2(0f, slamDropDistance);
            rectTransform.localScale = impactStretchScale;
            rectTransform.localRotation = Quaternion.Euler(0f, 0f, -wobbleRotation.z);

            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
            }

            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            float runDuration = duration > 0f ? duration : lifeTime;
            float driftDuration = Mathf.Max(0.18f, runDuration - 0.36f);
            sequence = DOTween.Sequence();
            sequence.Append(DOTween.To(() => canvasGroup.alpha, value => canvasGroup.alpha = value, 1f, 0.04f).SetEase(Ease.OutQuad));
            sequence.Join(TweenAnchoredPosition(impactPoint, 0.13f).SetEase(Ease.InQuad));
            sequence.Join(rectTransform.DOScale(impactSquashScale, 0.13f).SetEase(Ease.InQuad));
            sequence.Join(rectTransform.DORotate(wobbleRotation, 0.13f, RotateMode.FastBeyond360).SetEase(Ease.InQuad));
            sequence.Append(TweenAnchoredPosition(impactPoint + new Vector2(0f, slamBounceDistance), 0.08f).SetEase(Ease.OutQuad));
            sequence.Join(rectTransform.DOScale(impactStretchScale, 0.08f).SetEase(Ease.OutQuad));
            sequence.Append(TweenAnchoredPosition(impactPoint, 0.07f).SetEase(Ease.InQuad));
            sequence.Join(rectTransform.DOScale(settleScale * 1.08f, 0.07f).SetEase(Ease.OutBack));
            sequence.Append(rectTransform.DOScale(settleScale, 0.08f).SetEase(Ease.OutBack));
            sequence.Join(rectTransform.DORotate(Vector3.zero, 0.08f).SetEase(Ease.OutBack));
            sequence.Append(TweenAnchoredPosition(impactPoint + new Vector2(0f, riseDistance), driftDuration).SetEase(Ease.OutCubic));
            sequence.Join(DOTween.To(() => canvasGroup.alpha, value => canvasGroup.alpha = value, 0f, Mathf.Min(0.18f, driftDuration)).SetEase(Ease.InQuad).SetDelay(Mathf.Max(0f, driftDuration - 0.18f)));
            sequence.OnComplete(Release);
        }

        public void OnBeforeReturnToPool()
        {
            KillTween();
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
            }
        }

        public void OnAfterTakeFromPool()
        {
            AutoBind();
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
            }

            RestoreDefaultFontSize();
        }

        private void ApplyLabelVisual(string text, float fontSizeOverride)
        {
            if (labelText == null)
            {
                return;
            }

            if (!hasDefaultFontSize)
            {
                defaultFontSize = labelText.fontSize;
                hasDefaultFontSize = true;
            }

            labelText.text = text ?? string.Empty;
            labelText.color = textColor;
            labelText.fontSize = fontSizeOverride > 0f ? fontSizeOverride : defaultFontSize;
        }

        private Vector2 ResolveAnchorPoint(RectTransform anchor, Camera uiCamera, RectTransform canvasRect)
        {
            if (anchor == null || canvasRect == null)
            {
                return Vector2.zero;
            }

            Vector3 worldPoint = anchor.TransformPoint(anchor.rect.center);
            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(uiCamera, worldPoint);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, uiCamera, out Vector2 localPoint);
            return localPoint;
        }

        private Vector2 ResolveWorldAnchorPoint(Vector3 worldPosition, Camera uiCamera, RectTransform canvasRect)
        {
            Camera sourceCamera = RuntimeSceneRefs2D.Existing != null ? RuntimeSceneRefs2D.Existing.MainCamera : Camera.main;
            if (sourceCamera == null || canvasRect == null)
            {
                return Vector2.zero;
            }

            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(sourceCamera, worldPosition);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, uiCamera, out Vector2 localPoint);
            return localPoint;
        }

        private Tween TweenAnchoredPosition(Vector2 target, float duration)
        {
            return DOTween.To(
                () => rectTransform.anchoredPosition,
                value => rectTransform.anchoredPosition = value,
                target,
                duration);
        }

        private void AutoBind()
        {
            if (rectTransform == null)
            {
                rectTransform = transform as RectTransform;
            }

            if (labelText == null)
            {
                labelText = transform.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            }

            if (labelText != null && !hasDefaultFontSize)
            {
                defaultFontSize = labelText.fontSize;
                hasDefaultFontSize = true;
            }

            if (bubbleBackground == null)
            {
                bubbleBackground = GetComponent<Image>();
            }

            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }

            if (targetPoint == null)
            {
                targetPoint = transform.Find("TargetPoint") as RectTransform;
            }
        }

        private void KillTween()
        {
            sequence?.Kill();
            sequence = null;
        }

        private void RestoreDefaultFontSize()
        {
            if (labelText != null && hasDefaultFontSize)
            {
                labelText.fontSize = defaultFontSize;
            }
        }

        private void Release()
        {
            if (!RuntimeObjectPool2D.Release(this))
            {
                Destroy(gameObject);
            }
        }
    }
}
