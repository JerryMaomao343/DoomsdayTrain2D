using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UIMainBottomChrome2D : MonoBehaviour
    {
        private UIMainBottomView2D view;
        private UIStationDockController2D stationDock;

        public void Configure(UIMainBottomView2D sourceView, UIStationDockController2D sourceStationDock)
        {
            view = sourceView;
            stationDock = sourceStationDock;
        }

        public void SetRootButtonsVisible(bool visible, bool pilotOpen)
        {
            if (view == null)
            {
                return;
            }

            UITransitionUtility2D.SetCanvasGroupVisible(view.PilotButtonCanvasGroup, visible && !pilotOpen);
            UITransitionUtility2D.SetCanvasGroupVisible(view.ViewButtonCanvasGroup, visible);
        }

        public void SetBackdropVisible(bool visible)
        {
            if (view?.BackdropButton == null)
            {
                return;
            }

            view.BackdropButton.gameObject.SetActive(visible);
            if (visible)
            {
                view.BackdropButton.transform.SetAsFirstSibling();
            }
        }
    }
}
