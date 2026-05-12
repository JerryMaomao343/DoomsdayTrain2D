using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class UIOverflowPortrait2D : MonoBehaviour
    {
        [Header("Images")]
        [SerializeField] private Image sourceImage;
        [SerializeField] private Image overflowImage;
        [SerializeField] private Image clippedImage;

        [Header("Clipping")]
        [SerializeField] private RectTransform clippingRoot;
        [SerializeField] private bool addRectMaskToClippingRoot = true;
        [SerializeField] private bool hideSourceImage = true;

        [Header("Sync")]
        [SerializeField] private bool syncEveryFrame;

        private Sprite lastSprite;
        private RectTransform sourceRect;
        private RectTransform overflowRect;
        private RectTransform clippedRect;

        private void Reset()
        {
            AutoBind();
            SyncNow();
        }

        private void OnValidate()
        {
            AutoBind();
            SyncNow();
        }

        private void Awake()
        {
            AutoBind();
            SyncNow();
        }

        private void LateUpdate()
        {
            if (!syncEveryFrame && sourceImage != null && sourceImage.sprite == lastSprite)
            {
                return;
            }

            SyncNow();
        }

        [ContextMenu("Sync Now")]
        public void SyncNow()
        {
            if (sourceImage == null || overflowImage == null || clippedImage == null)
            {
                return;
            }

            CacheRects();
            SyncImage(sourceImage, overflowImage);
            SyncImage(sourceImage, clippedImage);
            SyncRect(sourceRect, overflowRect);
            SyncRect(sourceRect, clippedRect);

            if (hideSourceImage)
            {
                sourceImage.enabled = false;
            }

            if (addRectMaskToClippingRoot && clippingRoot != null && clippingRoot.GetComponent<RectMask2D>() == null)
            {
                clippingRoot.gameObject.AddComponent<RectMask2D>();
            }

            overflowImage.raycastTarget = false;
            clippedImage.raycastTarget = false;
            lastSprite = sourceImage.sprite;
        }

        private void AutoBind()
        {
            sourceImage ??= GetComponent<Image>();
            if (clippingRoot == null)
            {
                Transform foundClip = transform.Find("PortraitClip") ?? transform.Find("Clip") ?? transform.Find("PortraitVisible");
                clippingRoot = foundClip as RectTransform;
            }
        }

        private void CacheRects()
        {
            sourceRect = sourceImage != null ? sourceImage.rectTransform : null;
            overflowRect = overflowImage != null ? overflowImage.rectTransform : null;
            clippedRect = clippedImage != null ? clippedImage.rectTransform : null;
        }

        private static void SyncImage(Image from, Image to)
        {
            if (from == null || to == null)
            {
                return;
            }

            to.sprite = from.sprite;
            to.overrideSprite = from.overrideSprite;
            to.type = from.type;
            to.preserveAspect = from.preserveAspect;
            to.fillCenter = from.fillCenter;
            to.fillMethod = from.fillMethod;
            to.fillAmount = from.fillAmount;
            to.fillClockwise = from.fillClockwise;
            to.fillOrigin = from.fillOrigin;
            to.material = from.material;
            to.color = from.color;
        }

        private static void SyncRect(RectTransform from, RectTransform to)
        {
            if (from == null || to == null)
            {
                return;
            }

            to.anchorMin = from.anchorMin;
            to.anchorMax = from.anchorMax;
            to.anchoredPosition = from.anchoredPosition;
            to.sizeDelta = from.sizeDelta;
            to.pivot = from.pivot;
            to.localRotation = from.localRotation;
            to.localScale = from.localScale;
        }
    }
}
