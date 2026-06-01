using System.Collections;
using TMPro;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class CoinDropRuntime2D : MonoBehaviour
    {
        private const float RewardBubbleFontSize = 42f;

        private static CoinDropRuntime2D instance;
        private Camera cachedMainCamera;

        public static CoinDropRuntime2D Instance
        {
            get
            {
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
            int baseCoinCount,
            float coinSpawnInterval,
            CoinPickupFlyer2D coinFlyerPrefab,
            GameObject coinGeneratePrefab,
            Sprite[] coinSpinSprites)
        {
            if (baseCoinCount <= 0)
            {
                return;
            }

            int rewardMultiplier = UITableSlotEngineView2D.CurrentRewardMultiplier;
            int finalCoinCount = Mathf.Max(1, baseCoinCount * rewardMultiplier);

            SpawnGenerateVfx(dropPosition, coinGeneratePrefab);
            RuntimeAudioSystem2D.PlayCoinDrop();
            SpawnRewardBubble(dropPosition, baseCoinCount, rewardMultiplier);
            StartCoroutine(SpawnCoinsRoutine(
                dropPosition,
                finalCoinCount,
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

        private static void SpawnRewardBubble(Vector3 dropPosition, int baseCoinCount, int rewardMultiplier)
        {
            UITableSlotEngineView2D tableView = UITableSlotEngineView2D.ExistingInstance;
            UITextBubble2D bubblePrefab = tableView != null ? tableView.TextBubblePrefab : null;
            if (bubblePrefab == null)
            {
                return;
            }

            UIRoot2D uiRoot = UIRoot2D.Instance;
            RectTransform parent = uiRoot != null ? uiRoot.PopupLayer : null;
            if (parent == null)
            {
                return;
            }

            UITextBubble2D bubble = RuntimeObjectPool2D.SpawnUI(bubblePrefab, parent);
            if (bubble == null)
            {
                return;
            }

            bubble.name = bubblePrefab.name;
            bubble.transform.SetAsLastSibling();
            bubble.PlayAtWorldPosition(
                dropPosition,
                FormatRewardText(baseCoinCount, rewardMultiplier),
                parent.GetComponentInParent<Canvas>(),
                null,
                1.1f,
                new Vector2(Random.Range(-24f, 24f), Random.Range(18f, 44f)),
                RewardBubbleFontSize);

            TMP_Text label = bubble.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.richText = true;
                UITextJokerWave2D wave = label.GetComponent<UITextJokerWave2D>();
                if (wave == null)
                {
                    wave = label.gameObject.AddComponent<UITextJokerWave2D>();
                }

                wave.MarkDirty();
            }
        }

        private static string FormatRewardText(int baseCoinCount, int rewardMultiplier)
        {
            string basePart = $"<color=#FFFFFF>+{Mathf.Max(1, baseCoinCount)}</color>";
            if (rewardMultiplier <= 1)
            {
                return basePart;
            }

            Color multiplierColor = ResolveMultiplierColor(rewardMultiplier);
            string multiplierHex = ColorUtility.ToHtmlStringRGB(multiplierColor);
            return string.Concat(basePart, "<color=#", multiplierHex, ">", "\u00D7", rewardMultiplier.ToString(), "</color>");
        }

        private static Color ResolveMultiplierColor(int rewardMultiplier)
        {
            Color from = new(1f, 0.92f, 0.58f, 1f);
            Color to = new(1f, 0.47f, 0.08f, 1f);
            float t = Mathf.InverseLerp(2f, 10f, Mathf.Clamp(rewardMultiplier, 2, 10));
            return Color.Lerp(from, to, t);
        }

        private void ResolveReferences()
        {
            RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
            cachedMainCamera = refs != null ? refs.MainCamera : null;
        }
    }
}
