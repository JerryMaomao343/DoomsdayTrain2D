using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UIBottomNavigation2D : MonoBehaviour
    {
        [Serializable]
        private sealed class BottomItem
        {
            public UIMainBottomController2D.BottomPage page;
            public Button button;
            public Graphic selectedBackground;
            [NonSerialized] public Tween tween;
            [NonSerialized] public UnityEngine.Events.UnityAction clickAction;
        }

        [SerializeField] private BottomItem[] bottomItems = Array.Empty<BottomItem>();

        private float selectionFadeDuration = 0.16f;
        private Ease selectionFadeEase = Ease.OutCubic;

        public UIMainBottomController2D.BottomPage CurrentPage { get; private set; }
        public event Action<UIMainBottomController2D.BottomPage> PageClicked;
        public event Action<UIMainBottomController2D.BottomPage> PageSelected;

        private void OnDestroy()
        {
            Dispose();
        }

        public void Configure(float fadeDuration, Ease fadeEase)
        {
            selectionFadeDuration = Mathf.Max(0.01f, fadeDuration);
            selectionFadeEase = fadeEase;
        }

        public void Bind(Transform bottomBarRoot)
        {
            Unbind();
            AutoBindBottomItems(bottomBarRoot);
            for (int i = 0; i < bottomItems.Length; i++)
            {
                BottomItem item = bottomItems[i];
                if (item?.button == null)
                {
                    continue;
                }

                UIMainBottomController2D.BottomPage page = item.page;
                item.clickAction = () => PageClicked?.Invoke(page);
                item.button.onClick.RemoveListener(item.clickAction);
                item.button.onClick.AddListener(item.clickAction);
            }
        }

        public void SetSelectedPage(UIMainBottomController2D.BottomPage page, bool animate, bool notify)
        {
            CurrentPage = page;
            for (int i = 0; i < bottomItems.Length; i++)
            {
                BottomItem item = bottomItems[i];
                if (item == null)
                {
                    continue;
                }

                SetItemSelected(item, item.page == CurrentPage, animate);
            }

            if (notify)
            {
                PageSelected?.Invoke(CurrentPage);
            }
        }

        public void Dispose()
        {
            Unbind();
            KillTweens();
        }

        private void Unbind()
        {
            for (int i = 0; i < bottomItems.Length; i++)
            {
                BottomItem item = bottomItems[i];
                if (item?.button == null || item.clickAction == null)
                {
                    continue;
                }

                item.button.onClick.RemoveListener(item.clickAction);
                item.clickAction = null;
            }
        }

        private void AutoBindBottomItems(Transform bottomBar)
        {
            if (bottomBar == null)
            {
                bottomItems = Array.Empty<BottomItem>();
                return;
            }

            bottomItems = new[]
            {
                CreateBottomItem(bottomBar, UIMainBottomController2D.BottomPage.Warehouse, "BottomItemBtn_Warehouse"),
                CreateBottomItem(bottomBar, UIMainBottomController2D.BottomPage.Character, "BottomItemBtn_Character"),
                CreateBottomItem(bottomBar, UIMainBottomController2D.BottomPage.Journey, "BottomItemBtn_Journey"),
                CreateBottomItem(bottomBar, UIMainBottomController2D.BottomPage.Home, "BottomItemBtn_Home"),
                CreateBottomItem(bottomBar, UIMainBottomController2D.BottomPage.Map, "BottomItemBtn_Map")
            };
        }

        private static BottomItem CreateBottomItem(Transform bottomBar, UIMainBottomController2D.BottomPage page, string childName)
        {
            Transform child = bottomBar.Find(childName);
            if (child == null)
            {
                return new BottomItem { page = page };
            }

            return new BottomItem
            {
                page = page,
                button = child.GetComponent<Button>(),
                selectedBackground = ResolveSelectionGraphic(child)
            };
        }

        private static Graphic ResolveSelectionGraphic(Transform itemRoot)
        {
            Transform selectionTransform = itemRoot.Find("SelectedBackground");
            if (selectionTransform != null && selectionTransform.TryGetComponent(out Graphic selectionGraphic))
            {
                return selectionGraphic;
            }

            return itemRoot.GetComponent<Graphic>();
        }

        private void SetItemSelected(BottomItem item, bool selected, bool animate)
        {
            if (item.selectedBackground == null)
            {
                return;
            }

            item.tween?.Kill();
            float targetAlpha = selected ? 1f : 0f;
            if (!animate || !Application.isPlaying)
            {
                UITransitionUtility2D.SetGraphicAlpha(item.selectedBackground, targetAlpha);
                return;
            }

            Graphic selectedBackground = item.selectedBackground;
            item.tween = DOTween
                .To(
                    () => selectedBackground.color.a,
                    value => UITransitionUtility2D.SetGraphicAlpha(selectedBackground, value),
                    targetAlpha,
                    selectionFadeDuration)
                .SetEase(selectionFadeEase);
        }

        private void KillTweens()
        {
            for (int i = 0; i < bottomItems.Length; i++)
            {
                bottomItems[i]?.tween?.Kill();
            }
        }
    }
}
