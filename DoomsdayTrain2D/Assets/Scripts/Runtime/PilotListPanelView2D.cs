using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    public sealed class PilotListPanelView2D : MonoBehaviour
    {
        [SerializeField] private Button brakeButton;
        [SerializeField] private Button mapButton;
        [SerializeField] private Button continueButton;

        public Button BrakeButton => brakeButton;
        public Button MapButton => mapButton;
        public Button ContinueButton => continueButton;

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

        private void AutoBind()
        {
            brakeButton = FindButton(brakeButton, "BreakBtn");
            mapButton = FindButton(mapButton, "MapBtn");
            continueButton = FindButton(continueButton, "ContinueBtn");
        }

        private Button FindButton(Button existingButton, string childName)
        {
            if (existingButton != null)
            {
                return existingButton;
            }

            Transform child = transform.Find(childName);
            if (child == null)
            {
                return null;
            }

            return child.GetComponent<Button>();
        }
    }
}
