using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class MapPanelView2D : MonoBehaviour
    {
        [SerializeField] private Button closeButton;
        [SerializeField] private Button[] locationButtons = new Button[3];

        public Button CloseButton => closeButton;
        public Button[] LocationButtons => locationButtons;

        private void Reset()
        {
            AutoBind();
        }

        private void OnValidate()
        {
            AutoBind();
        }

        public void SetLocationsInteractable(bool interactable)
        {
            if (locationButtons == null)
            {
                return;
            }

            for (int i = 0; i < locationButtons.Length; i++)
            {
                Button button = locationButtons[i];
                if (button == null)
                {
                    continue;
                }

                button.interactable = interactable;
                button.onClick.RemoveAllListeners();
            }
        }

        private void AutoBind()
        {
            closeButton ??= transform.Find("ExitBtn")?.GetComponent<Button>();

            EnsureLocationButtonSlot(0, "Location1");
            EnsureLocationButtonSlot(1, "Location2");
            EnsureLocationButtonSlot(2, "Location3");
        }

        private void EnsureLocationButtonSlot(int index, string childName)
        {
            if (locationButtons == null || index < 0 || index >= locationButtons.Length || locationButtons[index] != null)
            {
                return;
            }

            locationButtons[index] = transform.Find(childName)?.GetComponent<Button>();
        }
    }
}
