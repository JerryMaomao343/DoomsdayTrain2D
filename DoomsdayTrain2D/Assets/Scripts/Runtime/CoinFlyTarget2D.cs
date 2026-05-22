using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class CoinFlyTarget2D : MonoBehaviour
    {
        public static CoinFlyTarget2D Instance { get; private set; }

        private RectTransform cachedRect;

        public RectTransform Target => cachedRect != null ? cachedRect : (cachedRect = transform as RectTransform);

        private void OnEnable()
        {
            Instance = this;
            cachedRect = transform as RectTransform;
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
        }
    }
}
