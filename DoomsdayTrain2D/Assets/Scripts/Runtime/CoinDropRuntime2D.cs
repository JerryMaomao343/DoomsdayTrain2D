using System.Collections;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class CoinDropRuntime2D : MonoBehaviour
    {
        private static CoinDropRuntime2D instance;
        private Camera cachedMainCamera;

        public static CoinDropRuntime2D Instance
        {
            get
            {
                if (instance == null)
                {
                    RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
                    instance = refs != null ? refs.GetComponent<CoinDropRuntime2D>() : null;
                }

                if (instance == null)
                {
                    GameObject runtimeObject = new("CoinDropRuntime");
                    instance = runtimeObject.AddComponent<CoinDropRuntime2D>();
                }

                return instance;
            }
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            ResolveReferences();
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        public void SpawnDrop(
            Vector3 dropPosition,
            int coinCount,
            float coinSpawnInterval,
            CoinPickupFlyer2D coinFlyerPrefab,
            GameObject coinGeneratePrefab,
            Sprite[] coinSpinSprites)
        {
            if (coinCount <= 0)
            {
                return;
            }

            SpawnGenerateVfx(dropPosition, coinGeneratePrefab);
            RuntimeAudioSystem2D.PlayCoinDrop();
            StartCoroutine(SpawnCoinsRoutine(
                dropPosition,
                coinCount,
                Mathf.Max(0f, coinSpawnInterval),
                coinFlyerPrefab,
                coinSpinSprites));
        }

        private IEnumerator SpawnCoinsRoutine(
            Vector3 dropPosition,
            int coinCount,
            float coinSpawnInterval,
            CoinPickupFlyer2D coinFlyerPrefab,
            Sprite[] coinSpinSprites)
        {
            int count = Mathf.Max(1, coinCount);
            for (int i = 0; i < count; i++)
            {
                SpawnCoin(dropPosition, coinFlyerPrefab, coinSpinSprites);
                if (coinSpawnInterval > 0f && i + 1 < count)
                {
                    yield return new WaitForSeconds(coinSpawnInterval);
                }
            }
        }

        private void SpawnCoin(Vector3 dropPosition, CoinPickupFlyer2D coinFlyerPrefab, Sprite[] coinSpinSprites)
        {
            if (coinFlyerPrefab == null)
            {
                return;
            }

            CoinFlyTarget2D flyTarget = CoinFlyTarget2D.Instance;
            RectTransform targetRect = flyTarget != null ? flyTarget.Target : null;
            if (targetRect == null)
            {
                EconomyCoinBarView2D coinBar = EconomyCoinBarView2D.Instance;
                targetRect = coinBar != null ? coinBar.TargetRectTransform : null;
            }
            CoinPickupFlyer2D coin = RuntimeObjectPool2D.Spawn(coinFlyerPrefab, dropPosition, Quaternion.identity);
            coin.name = coinFlyerPrefab.name;
            coin.Initialize(dropPosition, targetRect, coinSpinSprites, EconomyWallet2D.Instance, cachedMainCamera);
        }

        private static void SpawnGenerateVfx(Vector3 position, GameObject coinGeneratePrefab)
        {
            if (coinGeneratePrefab == null)
            {
                return;
            }

            GameObject vfx = RuntimeObjectPool2D.Spawn(coinGeneratePrefab, position, Quaternion.identity);
            vfx.name = coinGeneratePrefab.name;
            TimedPoolRelease2D.ReleaseAfter(vfx, 2f);
        }

        private void ResolveReferences()
        {
            RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
            cachedMainCamera = refs != null ? refs.MainCamera : null;
        }
    }
}
