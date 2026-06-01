using System;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [CreateAssetMenu(fileName = "WorldMapLocation", menuName = "Doomsday Train/World Map Location")]
    public sealed class WorldMapLocationDefinition2D : ScriptableObject
    {
        [Serializable]
        public struct Connection
        {
            [SerializeField] private WorldMapLocationDefinition2D location;
            [SerializeField, Min(0.05f)] private float moveDuration;
            [SerializeField] private GameObject routeChunkPrefab;

            public WorldMapLocationDefinition2D Location => location;
            public float MoveDuration => Mathf.Max(0.05f, moveDuration);
            public GameObject RouteChunkPrefab => routeChunkPrefab;
        }

        [SerializeField] private string displayName = "Location";
        [SerializeField] private Sprite icon;
        [SerializeField] private string biomeKey = "Grass";
        [SerializeField] private GameObject groundChunkPrefab;
        [SerializeField] private StationType2D stationType = StationType2D.None;
        [SerializeField] private string stationTitleOverride;
        [SerializeField, TextArea] private string stationSubtitle;
        [SerializeField] private bool initiallyUnlocked;
        [SerializeField] private bool initialCurrent;
        [SerializeField] private Connection[] connections = Array.Empty<Connection>();

        public string Id => name;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? Id : displayName;
        public Sprite Icon => icon;
        public string BiomeKey => biomeKey;
        public GameObject GroundChunkPrefab => groundChunkPrefab;
        public StationType2D StationType => stationType;
        public string StationTitleOverride => stationTitleOverride;
        public string StationSubtitle => stationSubtitle;
        public bool HasStation => stationType != StationType2D.None;
        public bool InitiallyUnlocked => initiallyUnlocked;
        public bool InitialCurrent => initialCurrent;
        public ReadOnlySpan<Connection> Connections => connections;
    }
}
