using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class WorldMapLocationNode2D : MonoBehaviour
    {
        [SerializeField] private WorldMapLocationDefinition2D definition;

        public WorldMapLocationDefinition2D Definition => definition;
        public string Id => definition != null ? definition.Id : name;
        public string DisplayName => definition != null ? definition.DisplayName : name;
        public Sprite Icon => definition != null ? definition.Icon : null;
        public string BiomeKey => definition != null ? definition.BiomeKey : string.Empty;
        public GameObject GroundChunkPrefab => definition != null ? definition.GroundChunkPrefab : null;
        public bool InitiallyUnlocked => definition != null && definition.InitiallyUnlocked;
        public bool InitialCurrent => definition != null && definition.InitialCurrent;
        public Vector2 AnchoredPosition => RectTransform != null ? RectTransform.anchoredPosition : Vector2.zero;
        public RectTransform RectTransform => transform as RectTransform;
    }
}
