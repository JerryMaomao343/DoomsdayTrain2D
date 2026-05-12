using System.Collections.Generic;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UIWindowManager2D : MonoBehaviour
    {
        private readonly List<UIView2D> openWindows = new();

        public IReadOnlyList<UIView2D> OpenWindows => openWindows;

        public void Open(UIView2D view, bool exclusive = true, bool instant = false)
        {
            if (view == null)
            {
                return;
            }

            if (exclusive)
            {
                CloseAllExcept(view, instant);
            }

            if (!openWindows.Contains(view))
            {
                openWindows.Add(view);
            }

            view.MoveToLayer();
            view.Show(instant);
        }

        public void Close(UIView2D view, bool instant = false)
        {
            if (view == null)
            {
                return;
            }

            openWindows.Remove(view);
            view.Hide(instant);
        }

        public void CloseAll(bool instant = false)
        {
            for (int i = openWindows.Count - 1; i >= 0; i--)
            {
                UIView2D view = openWindows[i];
                if (view != null)
                {
                    view.Hide(instant);
                }
            }

            openWindows.Clear();
        }

        public void CloseAllExcept(UIView2D keepOpen, bool instant = false)
        {
            for (int i = openWindows.Count - 1; i >= 0; i--)
            {
                UIView2D view = openWindows[i];
                if (view == null || view == keepOpen)
                {
                    continue;
                }

                view.Hide(instant);
                openWindows.RemoveAt(i);
            }
        }
    }
}
