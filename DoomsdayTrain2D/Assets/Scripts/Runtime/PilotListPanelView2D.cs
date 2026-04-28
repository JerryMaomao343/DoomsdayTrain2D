using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class PilotListPanelView2D : MonoBehaviour
    {
        [SerializeField] private Button brakeButton;
        [SerializeField] private Button mapButton;
        [SerializeField] private Button continueButton;
        [SerializeField] private RectTransform extendCenterPoint;

        public Button BrakeButton => brakeButton;
        public Button MapButton => mapButton;
        public Button ContinueButton => continueButton;
        public RectTransform ExtendCenterPoint => extendCenterPoint;

        private void Reset()
        {
            AutoBind();
        }

        private void Awake()
        {
            AutoBind();
        }

        private void OnValidate()
        {
            AutoBind();
        }

        private void AutoBind()
        {
            brakeButton ??= transform.Find("BreakBtn")?.GetComponent<Button>();
            mapButton ??= transform.Find("MapBtn")?.GetComponent<Button>();
            continueButton ??= transform.Find("ContinueBtn")?.GetComponent<Button>();
            extendCenterPoint ??= transform.Find("ExtendCenterPoint") as RectTransform;
            extendCenterPoint ??= transform.Find("PilotPanelHeaderVisual/ExtendCenterPoint") as RectTransform;
            extendCenterPoint ??= transform.Find("PilotPanelHeaderVisual") as RectTransform;
        }
    }
}
