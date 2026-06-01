using System;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [CreateAssetMenu(fileName = "StationLocationPanelDefinition", menuName = "Doomsday Train/UI/Station Location Panel Definition")]
    public sealed class StationLocationPanelDefinition2D : ScriptableObject
    {
        [Serializable]
        public struct ActionDefinition
        {
            [SerializeField] private string actionId;
            [SerializeField] private string title;
            [SerializeField] private string subtitle;
            [SerializeField] private Sprite icon;

            public string ActionId => string.IsNullOrWhiteSpace(actionId) ? title : actionId;
            public string Title => title;
            public string Subtitle => subtitle;
            public Sprite Icon => icon;
        }

        [Header("Type")]
        [SerializeField] private StationType2D stationType = StationType2D.None;

        [Header("Theme")]
        [SerializeField] private Sprite backgroundSprite;
        [SerializeField] private Sprite headerDecorationSprite;
        [SerializeField] private Sprite headerIcon;
        [SerializeField] private Color primaryColor = Color.white;
        [SerializeField] private Color secondaryColor = Color.white;

        [Header("Actions")]
        [SerializeField] private ActionDefinition[] actions = Array.Empty<ActionDefinition>();

        public StationType2D StationType => stationType;
        public Sprite BackgroundSprite => backgroundSprite;
        public Sprite HeaderDecorationSprite => headerDecorationSprite;
        public Sprite HeaderIcon => headerIcon;
        public Color PrimaryColor => primaryColor;
        public Color SecondaryColor => secondaryColor;
        public ReadOnlySpan<ActionDefinition> Actions => actions;
    }
}
