using DG.Tweening;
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

        [Header("Increase Punch")]
        [SerializeField, Min(1f)] private float punchScale = 1.35f;
        [SerializeField, Min(0.01f)] private float punchDuration = 0.28f;
        [SerializeField, Min(0)] private int punchVibrato = 6;
        [SerializeField, Range(0f, 1f)] private float punchElasticity = 0.6f;

        private EconomyWallet2D wallet;
        private int lastCoins;
        private bool hasLastCoins;
        private Vector3 textBaseScale = Vector3.one;
        private Tween punchTween;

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
            if (valueText != null)
            {
                textBaseScale = valueText.rectTransform.localScale;
            }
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
            KillPunch();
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
            int clamped = Mathf.Max(0, coins);
            if (valueText != null)
            {
                valueText.text = clamped.ToString("N0");
            }

            if (hasLastCoins && clamped > lastCoins)
            {
                PlayIncreasePunch();
            }
            lastCoins = clamped;
            hasLastCoins = true;
        }

        private void PlayIncreasePunch()
        {
            if (valueText == null) return;
            RectTransform rt = valueText.rectTransform;
            KillPunch();
            rt.localScale = textBaseScale;
            Vector3 punch = textBaseScale * (punchScale - 1f);
            punchTween = rt.DOPunchScale(punch, punchDuration, punchVibrato, punchElasticity)
                .SetUpdate(true)
                .OnKill(() => punchTween = null);
        }

        private void KillPunch()
        {
            if (punchTween != null)
            {
                punchTween.Kill();
                punchTween = null;
            }
            if (valueText != null)
            {
                valueText.rectTransform.localScale = textBaseScale;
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
