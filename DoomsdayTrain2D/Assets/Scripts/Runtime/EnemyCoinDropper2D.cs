using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class EnemyCoinDropper2D : MonoBehaviour
    {
        private const string CoinGenerateResourcePath = "VFX/CoinGenerate";
        private const string CoinSpinAssetPath = "Sprites/UI/CoinSpin";
        private static GameObject cachedCoinGeneratePrefab;
        private static Sprite[] cachedCoinSpinSprites;

        [SerializeField, Range(0f, 1f)] private float dropChance = 0.5f;
        [SerializeField, Min(1)] private int coinsPerDrop = 1;
        [SerializeField, Min(0f)] private float coinSpawnInterval = 0.04f;
        [SerializeField] private CoinPickupFlyer2D coinFlyerPrefab;
        [SerializeField] private GameObject coinGeneratePrefab;
        [SerializeField] private Sprite[] coinSpinSprites;

        private EnemyRuntimeState2D runtimeState;

        public float DropChance
        {
            get => dropChance;
            set => dropChance = Mathf.Clamp01(value);
        }

        public int CoinsPerDrop
        {
            get => coinsPerDrop;
            set => coinsPerDrop = Mathf.Max(1, value);
        }

        private void Reset()
        {
            runtimeState = GetComponent<EnemyRuntimeState2D>();
        }

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            ResolveReferences();
            if (runtimeState != null)
            {
                runtimeState.RuntimeEvent -= HandleRuntimeEvent;
                runtimeState.RuntimeEvent += HandleRuntimeEvent;
            }
        }

        private void OnDisable()
        {
            if (runtimeState != null)
            {
                runtimeState.RuntimeEvent -= HandleRuntimeEvent;
            }
        }

        private void OnValidate()
        {
            dropChance = Mathf.Clamp01(dropChance);
            coinsPerDrop = Mathf.Max(1, coinsPerDrop);
            coinSpawnInterval = Mathf.Max(0f, coinSpawnInterval);
        }

        private void HandleRuntimeEvent(EnemyRuntimeEvent2D runtimeEvent)
        {
            if (runtimeEvent.Type != EnemyRuntimeEventType2D.Died)
            {
                return;
            }

            if (Random.value > dropChance)
            {
                return;
            }

            EnsureAssets();
            CoinDropRuntime2D.Instance.SpawnDrop(
                transform.position,
                Mathf.Max(1, coinsPerDrop),
                coinSpawnInterval,
                coinFlyerPrefab,
                coinGeneratePrefab,
                coinSpinSprites);
        }

        private void EnsureAssets()
        {
            if (coinGeneratePrefab == null)
            {
                cachedCoinGeneratePrefab ??= Resources.Load<GameObject>(CoinGenerateResourcePath);
                coinGeneratePrefab = cachedCoinGeneratePrefab;
            }

            if (coinSpinSprites == null || coinSpinSprites.Length == 0)
            {
                if (cachedCoinSpinSprites == null || cachedCoinSpinSprites.Length == 0)
                {
                    cachedCoinSpinSprites = Resources.LoadAll<Sprite>(CoinSpinAssetPath);
                }

                coinSpinSprites = cachedCoinSpinSprites;
            }
        }

        private void ResolveReferences()
        {
            if (runtimeState == null)
            {
                runtimeState = GetComponent<EnemyRuntimeState2D>();
            }
        }
    }
}
