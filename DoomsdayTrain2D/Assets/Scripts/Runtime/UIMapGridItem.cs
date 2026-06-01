using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UIMapGridItem : MonoBehaviour, IPointerClickHandler, ICanvasRaycastFilter
    {
        public enum State { Normal, Current, Fog, Route, ReachableFog, BlockedFog }

        [SerializeField] private Image iconImage;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image foregroundImage;
        [SerializeField] private Image routeFillImage;
        [SerializeField] private GameObject outlineObject;
        [SerializeField, Range(0.5f, 1f)] private float outlinedForegroundScale = 0.84f;
        [SerializeField, Range(0.2f, 1f)] private float routeFillScale = 0.72f;
        [SerializeField, Min(0f)] private float routeFillBloomIntensity = 2.5f;
        [SerializeField] private Color currentTint = new(1f, 0.85f, 0.2f, 1f);
        [SerializeField] private Color routeTint = new(0.95f, 0.70f, 0.22f, 1f);
        [SerializeField] private Color fogTint = new(0.22f, 0.22f, 0.22f, 1f);
        [SerializeField] private Color reachableFogTint = new(0.12f, 0.13f, 0.12f, 1f);
        [SerializeField] private Color blockedFogTint = new(0.34f, 0.34f, 0.38f, 1f);
        [SerializeField] private Color reachablePulseTint = new(1f, 0.78f, 0.22f, 1f);
        [SerializeField, Min(0f)] private float reachablePulseDuration = 0.42f;
        [SerializeField] private Color terrainTintA = new(169f / 255f, 176f / 255f, 103f / 255f, 1f);
        [SerializeField] private Color terrainTintB = new(174f / 255f, 182f / 255f, 106f / 255f, 1f);
        [SerializeField] private Color terrainTintC = new(179f / 255f, 188f / 255f, 109f / 255f, 1f);

        [Header("Hit Test")]
        [Tooltip("Optional rect used only for clicks. If empty, Background is used.")]
        [SerializeField] private RectTransform hitAreaRect;
        [Tooltip("The visible tile is a diamond inside a larger transparent image rect.")]
        [SerializeField, Range(0.1f, 1.5f)] private float diamondHitWidthScale = 1f;
        [SerializeField, Range(0.1f, 1.5f)] private float diamondHitHeightScale = 0.5f;

        private Color cachedNormalColor;
        private Graphic[] outlineGraphics;
        private UIBloom2D routeFillBloom;
        private Tween reachablePulseTween;
        private bool cached;
        private bool hasAppliedState;

        public event Action<UIMapGridItem> Clicked;
        public int CellIndex { get; private set; } = -1;
        public State CurrentState { get; private set; } = State.Normal;

        private void Awake()
        {
            CacheNormal();
            ConfigureRaycastTargets();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            Clicked?.Invoke(this);
        }

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            return IsScreenPointInsideDiamond(screenPoint, eventCamera);
        }

        public void Apply(MapCellDefinition definition, int cellIndex, State state)
        {
            bool stateChanged = !hasAppliedState || CurrentState != state || CellIndex != cellIndex;
            CellIndex = cellIndex;
            CurrentState = state;
            hasAppliedState = true;
            CacheNormal();

            Sprite icon = null;
            if (ShouldRevealContent(state) && definition != null && !string.IsNullOrWhiteSpace(definition.IconName))
            {
                icon = Resources.Load<Sprite>($"Sprites/Icon/{definition.IconName.Trim()}");
            }
            if (iconImage != null)
            {
                iconImage.sprite = icon;
                iconImage.enabled = icon != null;
            }

            if (backgroundImage != null)
            {
                Color targetColor = state switch
                {
                    State.Current => currentTint,
                    State.Fog => fogTint,
                    State.ReachableFog => reachableFogTint,
                    State.BlockedFog => blockedFogTint,
                    _ => ResolveNormalTint(definition, cellIndex),
                };

                if (state == State.ReachableFog && stateChanged)
                {
                    PlayReachablePulse(targetColor);
                }
                else
                {
                    reachablePulseTween?.Kill();
                    reachablePulseTween = null;
                    ApplyTileColor(targetColor);
                }
            }

            SetRouteFillVisible(state == State.Route);
            SetOutlineVisible(state == State.ReachableFog);
        }

        public void SetReachableOutlineVisible(bool visible)
        {
            SetOutlineVisible(visible);
        }

        public void SetRoutePreviewVisible(bool visible)
        {
            SetRouteFillVisible(visible);
        }

        public void Apply(MapCellDefinition definition) => Apply(definition, CellIndex, State.Normal);

        private static bool ShouldRevealContent(State state)
        {
            return state is State.Normal or State.Current or State.Route;
        }

        private void CacheNormal()
        {
            if (cached || backgroundImage == null) return;
            cachedNormalColor = backgroundImage.color;
            cached = true;
        }

        private void ConfigureRaycastTargets()
        {
            if (backgroundImage != null)
            {
                backgroundImage.raycastTarget = true;
            }

            if (iconImage != null)
            {
                iconImage.raycastTarget = false;
            }

            if (foregroundImage != null)
            {
                foregroundImage.raycastTarget = false;
            }

            EnsureRouteFill();
            if (routeFillImage != null)
            {
                routeFillImage.raycastTarget = false;
            }

            if (outlineObject != null)
            {
                outlineGraphics = outlineObject.GetComponentsInChildren<Graphic>(true);
                ConfigureOutlineRaycast(outlineGraphics);
            }
        }

        private void PlayReachablePulse(Color targetColor)
        {
            if (backgroundImage == null)
            {
                return;
            }

            if (reachablePulseTween != null && reachablePulseTween.IsActive())
            {
                return;
            }

            ApplyTileColor(reachablePulseTint);
            reachablePulseTween = DOTween
                .To(
                    () => foregroundImage != null ? foregroundImage.color : targetColor,
                    value =>
                    {
                        ApplyTileColor(value);
                    },
                    targetColor,
                    reachablePulseDuration)
                .SetEase(Ease.OutQuad)
                .OnKill(() => reachablePulseTween = null);
        }

        private Color ResolveNormalTint(MapCellDefinition definition, int cellIndex)
        {
            int stableIndex = definition != null && definition.CellId >= 0 ? definition.CellId : cellIndex;
            return (Mathf.Abs(stableIndex) % 3) switch
            {
                0 => terrainTintA,
                1 => terrainTintB,
                _ => terrainTintC,
            };
        }

        private void ApplyTileColor(Color color)
        {
            if (backgroundImage != null)
            {
                backgroundImage.color = color;
            }

            if (foregroundImage != null)
            {
                foregroundImage.color = color;
            }
        }

        private void SetRouteFillVisible(bool visible)
        {
            EnsureRouteFill();
            if (routeFillImage == null)
            {
                return;
            }

            routeFillImage.enabled = visible;
            routeFillImage.color = routeTint;
            routeFillImage.rectTransform.localScale = Vector3.one * routeFillScale;
            if (routeFillBloom != null)
            {
                routeFillBloom.HdrColor = routeTint;
                routeFillBloom.EmitGraphicColor = routeTint;
                routeFillBloom.Intensity = routeFillBloomIntensity;
                routeFillBloom.FadeDuration = 0f;
                routeFillBloom.OverrideGraphicColorOnEmit = true;
                routeFillBloom.Emit = visible;
            }
        }

        private void EnsureRouteFill()
        {
            if (routeFillImage != null || backgroundImage == null)
            {
                return;
            }

            GameObject fillObject = new("RouteFill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(UIBloom2D));
            RectTransform fillRect = fillObject.GetComponent<RectTransform>();
            RectTransform backgroundRect = backgroundImage.rectTransform;
            fillRect.SetParent(transform, false);
            fillRect.anchorMin = backgroundRect.anchorMin;
            fillRect.anchorMax = backgroundRect.anchorMax;
            fillRect.pivot = backgroundRect.pivot;
            fillRect.anchoredPosition = backgroundRect.anchoredPosition;
            fillRect.sizeDelta = backgroundRect.sizeDelta;
            fillRect.localRotation = backgroundRect.localRotation;
            fillRect.localScale = Vector3.one * routeFillScale;

            routeFillImage = fillObject.GetComponent<Image>();
            routeFillImage.sprite = backgroundImage.sprite;
            routeFillImage.type = backgroundImage.type;
            routeFillImage.preserveAspect = backgroundImage.preserveAspect;
            routeFillImage.raycastTarget = false;
            routeFillImage.enabled = false;
            routeFillBloom = fillObject.GetComponent<UIBloom2D>();
            routeFillBloom.HdrColor = routeTint;
            routeFillBloom.EmitGraphicColor = routeTint;
            routeFillBloom.Intensity = routeFillBloomIntensity;
            routeFillBloom.FadeDuration = 0f;
            routeFillBloom.OverrideGraphicColorOnEmit = true;
            routeFillBloom.Emit = false;
            routeFillImage.transform.SetSiblingIndex(Mathf.Max(0, backgroundImage.transform.GetSiblingIndex() + 1));
        }

        private void SetOutlineVisible(bool visible)
        {
            SetOutlineObject(outlineObject, visible);

            if (outlineObject != null && visible)
            {
                EnsureOutlineRefs();
                for (int i = 0; i < outlineGraphics.Length; i++)
                {
                    Color color = outlineGraphics[i].color;
                    color.a = 1f;
                    outlineGraphics[i].color = color;
                }
            }

            ScaleForeground(visible);
        }

        private void ScaleForeground(bool outlined)
        {
            if (foregroundImage != null)
            {
                foregroundImage.rectTransform.localScale = outlined
                    ? Vector3.one * outlinedForegroundScale
                    : Vector3.one;
            }
        }

        private static void SetOutlineObject(GameObject outline, bool visible)
        {
            if (outline != null && outline.activeSelf != visible)
            {
                outline.SetActive(visible);
            }
        }

        private void EnsureOutlineRefs()
        {
            if (outlineObject == null)
            {
                return;
            }

            if (outlineGraphics == null || outlineGraphics.Length == 0)
            {
                outlineGraphics = outlineObject.GetComponentsInChildren<Graphic>(true);
                ConfigureOutlineRaycast(outlineGraphics);
            }

        }

        private static void ConfigureOutlineRaycast(Graphic[] graphics)
        {
            if (graphics == null)
            {
                return;
            }

            for (int i = 0; i < graphics.Length; i++)
            {
                if (graphics[i] != null)
                {
                    graphics[i].raycastTarget = false;
                }
            }
        }

        private bool IsScreenPointInsideDiamond(Vector2 screenPoint, Camera eventCamera)
        {
            RectTransform rect = ResolveHitAreaRect();
            if (rect == null)
            {
                return true;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screenPoint, eventCamera, out Vector2 localPoint))
            {
                return false;
            }

            Rect bounds = rect.rect;
            float widthScale = diamondHitWidthScale > 0.01f ? diamondHitWidthScale : 1f;
            float heightScale = diamondHitHeightScale > 0.01f ? diamondHitHeightScale : 0.5f;
            float halfWidth = Mathf.Max(0.001f, bounds.width * widthScale * 0.5f);
            float halfHeight = Mathf.Max(0.001f, bounds.height * heightScale * 0.5f);
            Vector2 centered = localPoint - bounds.center;
            return Mathf.Abs(centered.x) / halfWidth + Mathf.Abs(centered.y) / halfHeight <= 1f;
        }

        private RectTransform ResolveHitAreaRect()
        {
            if (hitAreaRect != null)
            {
                return hitAreaRect;
            }

            if (backgroundImage != null)
            {
                return backgroundImage.rectTransform;
            }

            return transform as RectTransform;
        }
    }
}
