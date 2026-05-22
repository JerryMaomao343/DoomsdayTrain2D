using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [CreateAssetMenu(menuName = "Doomsday Train/Foil Definition", fileName = "Foil_New")]
    public sealed class FoilDefinition2D : ScriptableObject
    {
        [SerializeField] private GameObject prefab;
        [SerializeField, Min(0)] private int order = 0;

        public string Id => name;
        public GameObject Prefab => prefab;
        public int Order => order;
    }
}
