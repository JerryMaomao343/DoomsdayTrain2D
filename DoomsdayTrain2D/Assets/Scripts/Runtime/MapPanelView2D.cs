using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    public sealed class MapPanelView2D : MonoBehaviour
    {
        [SerializeField] private Button closeButton;
        [SerializeField] private Button[] locationButtons;

        public Button CloseButton => closeButton;
        public Button[] LocationButtons => locationButtons;

        private void Awake()
        {
            AutoBind();
        }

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
                if (locationButtons[i] != null)
                {
                    locationButtons[i].interactable = interactable;
                    locationButtons[i].onClick.RemoveAllListeners();
                }
            }
        }

        private void AutoBind()
        {
            closeButton = FindButton(closeButton, "ExitBtn");
            locationButtons = new[]
            {
                FindButton(null, "Location1"),
                FindButton(null, "Location2"),
                FindButton(null, "Location3")
            };
        }

        private Button FindButton(Button existingButton, string childName)
        {
            if (existingButton != null)
            {
                return existingButton;
            }

            Transform child = FindChildRecursive(transform, childName);
            if (child == null)
            {
                return null;
            }

            return child.GetComponent<Button>();
        }

        private static Transform FindChildRecursive(Transform root, string childName)
        {
            if (root == null)
            {
                return null;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name.Equals(childName, System.StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }

                Transform nested = FindChildRecursive(child, childName);
                if (nested != null)
                {
                    return nested;
                }
            }

            return null;
        }
    }
}
