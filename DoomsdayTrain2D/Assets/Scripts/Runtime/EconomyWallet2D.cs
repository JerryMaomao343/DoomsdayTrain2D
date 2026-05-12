using System;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class EconomyWallet2D : MonoBehaviour
    {
        private static EconomyWallet2D instance;

        [SerializeField, Min(0)] private int startingCoins;

        public static EconomyWallet2D Instance
        {
            get
            {
                if (instance == null)
                {
                    RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
                    instance = refs != null ? refs.EconomyWallet : null;
                }

                if (instance == null)
                {
                    instance = FindObjectOfType<EconomyWallet2D>(true);
                }

                if (instance == null)
                {
                    GameObject walletObject = new("EconomyWallet");
                    instance = walletObject.AddComponent<EconomyWallet2D>();
                }

                return instance;
            }
        }

        public int Coins { get; private set; }
        public event Action<int> CoinsChanged;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            RuntimeSceneRefs2D.Register(this);
            Coins = Mathf.Max(0, startingCoins);
        }

        private void Start()
        {
            CoinsChanged?.Invoke(Coins);
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        public void AddCoins(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            Coins = Mathf.Max(0, Coins + amount);
            CoinsChanged?.Invoke(Coins);
        }

        public static EconomyWallet2D ExistingInstance => instance;
    }
}
