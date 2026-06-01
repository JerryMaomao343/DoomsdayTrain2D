using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UIMainBottomView2D : MonoBehaviour
    {
        [SerializeField] private Button pilotButton;
        [SerializeField] private Button viewButton;
        [SerializeField] private Button mapButton;
        [SerializeField] private Image viewButtonIcon;
        [SerializeField] private TMP_Text viewButtonText;
        [SerializeField] private RectTransform panelHost;
        [SerializeField] private Button backdropButton;
        [SerializeField] private PilotListPanelView2D pilotPanelPrefab;
        [SerializeField] private ExpandableButtonPanel2D pilotExpandablePanel;
        [SerializeField] private PilotListPanelView2D pilotPanelView;
        [SerializeField] private WorldMapPanel2D worldMapPanelView;
        [SerializeField] private CanvasGroup pilotButtonCanvasGroup;
        [SerializeField] private CanvasGroup viewButtonCanvasGroup;
        [SerializeField] private CanvasGroup mapCanvasGroup;
        [SerializeField] private Sprite defaultViewIcon;
        [SerializeField] private Sprite overviewViewIcon;
        [SerializeField] private string observeLabel = "\u89c2\u5bdf";
        [SerializeField] private string overviewLabel = "\u603b\u89c8";

        public Button PilotButton => pilotButton;
        public Button ViewButton => viewButton;
        public Button MapButton => mapButton;
        public Image ViewButtonIcon => viewButtonIcon;
        public TMP_Text ViewButtonText => viewButtonText;
        public RectTransform PanelHost => panelHost;
        public Button BackdropButton => backdropButton;
        public PilotListPanelView2D PilotPanelPrefab => pilotPanelPrefab;
        public ExpandableButtonPanel2D PilotExpandablePanel => pilotExpandablePanel;
        public PilotListPanelView2D PilotPanelView => pilotPanelView;
        public WorldMapPanel2D WorldMapPanelView => worldMapPanelView;
        public CanvasGroup PilotButtonCanvasGroup => pilotButtonCanvasGroup;
        public CanvasGroup ViewButtonCanvasGroup => viewButtonCanvasGroup;
        public CanvasGroup MapCanvasGroup => mapCanvasGroup;
        public Sprite DefaultViewIcon => defaultViewIcon;
        public Sprite OverviewViewIcon => overviewViewIcon;
        public string ObserveLabel => observeLabel;
        public string OverviewLabel => overviewLabel;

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
            panelHost ??= transform as RectTransform;
            pilotButton ??= transform.Find("PilotBtn")?.GetComponent<Button>();
            viewButton ??= transform.Find("ViewBtn")?.GetComponent<Button>();
            mapButton ??= transform.Find("UIMapBtn")?.GetComponent<Button>();

            Graphic rootGraphic = GetComponent<Graphic>();
            if (rootGraphic != null)
            {
                rootGraphic.raycastTarget = false;
            }

            if (viewButton != null)
            {
                viewButtonIcon ??= viewButton.transform.Find("Image")?.GetComponent<Image>();
                viewButtonText ??= viewButton.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            }

            pilotPanelView ??= transform.Find("UIPilotListPanel")?.GetComponent<PilotListPanelView2D>();
            worldMapPanelView ??= transform.Find("UIWorldMapPanel")?.GetComponent<WorldMapPanel2D>();
            pilotExpandablePanel ??= pilotPanelView != null ? pilotPanelView.GetComponent<ExpandableButtonPanel2D>() : null;
            backdropButton ??= transform.Find("PanelBackdrop")?.GetComponent<Button>();

            pilotButtonCanvasGroup ??= pilotButton != null ? pilotButton.GetComponent<CanvasGroup>() : null;
            viewButtonCanvasGroup ??= viewButton != null ? viewButton.GetComponent<CanvasGroup>() : null;
            mapCanvasGroup ??= worldMapPanelView != null ? worldMapPanelView.GetComponent<CanvasGroup>() : null;

            if (defaultViewIcon == null && viewButtonIcon != null)
            {
                defaultViewIcon = viewButtonIcon.sprite;
            }

            if (string.IsNullOrWhiteSpace(observeLabel) && viewButtonText != null)
            {
                observeLabel = viewButtonText.text;
            }
        }
    }
}
