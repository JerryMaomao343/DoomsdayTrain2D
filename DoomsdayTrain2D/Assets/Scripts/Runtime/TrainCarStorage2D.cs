using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class TrainCarStorage2D : MonoBehaviour
    {
        [SerializeField] private Vector2Int storageSize = new(4, 3);

        public Vector2Int StorageSize => new(Mathf.Max(1, storageSize.x), Mathf.Max(1, storageSize.y));
    }
}
