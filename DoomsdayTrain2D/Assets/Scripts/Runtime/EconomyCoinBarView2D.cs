using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class EconomyCoinBarView2D : MonoBehaviour
    {
        private static EconomyCoinBarView2D instance;

        [SerializeField] private TMP_Text valueText;
        [SerializeField] private Image iconImage;

        private EconomyWallet2D wallet;

        public static EconomyCoinBarView2D Instance
        {
            get
            {
                if (instance == null)
                {
                    RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
                    instance = refs != null ? refs.CoinBarView : null;
                }

                return instance;
            }
        }

        public static EconomyCoinBarView2D ExistingInstance => instance;

        public RectTransform TargetRectTransform
        {
            get
            {
                if (iconImage != null)
                {
                    return iconImage.rectTransform;
                }

                return transform as RectTransform;
            }
        }

        private void Reset()
        {
            AutoBind();
        }

        private void Awake()
        {
            instance = this;
            RuntimeSceneRefs2D.Register(this);
            AutoBind();
        }

        private void OnEnable()
        {
            BindWallet(EconomyWallet2D.Instance);
        }

        private void OnDisable()
        {
            UnbindWallet();
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        public void RefreshNow()
        {
            SetCoins(wallet != null ? wallet.Coins : 0);
        }

        private void BindWallet(EconomyWallet2D targetWallet)
        {
            if (wallet == targetWallet)
            {
                RefreshNow();
                return;
            }

            UnbindWallet();
            wallet = targetWallet;
            if (wallet != null)
            {
                wallet.CoinsChanged += SetCoins;
            }

            RefreshNow();
        }

        private void UnbindWallet()
        {
            if (wallet != null)
            {
                wallet.CoinsChanged -= SetCoins;
                wallet = null;
            }
        }

        private void SetCoins(int coins)
        {
            if (valueText != null)
            {
                valueText.text = Mathf.Max(0, coins).ToString("N0");
            }
        }

        private void AutoBind()
        {
            valueText ??= transform.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            if (valueText == null)
            {
                valueText = GetComponentInChildren<TMP_Text>(true);
            }

            Transform iconTransform = transform.Find("Icon");
            if (iconTransform == null)
            {
                iconTransform = FindChildRecursive(transform, "Icon");
            }

            iconImage ??= iconTransform != null ? iconTransform.GetComponent<Image>() : null;
        }

        private static Transform FindChildRecursive(Transform root, string childName)
        {
            if (root == null)
            {
                return null;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == childName)
                {
                    return child;
                }

                Transform nested = FindChildRecursive(child, childName);
                if (nested != null)
                {
                    return nested;
                }
            }

            return null;
        }
    }
}
