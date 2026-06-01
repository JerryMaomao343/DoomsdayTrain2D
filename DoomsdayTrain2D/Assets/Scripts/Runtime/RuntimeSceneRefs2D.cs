using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DefaultExecutionOrder(-3000)]
    [DisallowMultipleComponent]
    public sealed class RuntimeSceneRefs2D : MonoBehaviour
    {
        private static RuntimeSceneRefs2D instance;

        [SerializeField] private TrainRuntimeController2D trainController;
        [SerializeField] private GroundChunkScroller2D groundScroller;
        [SerializeField] private GroundChunkContentController2D groundContentController;
        [SerializeField] private UIRoot2D uiRoot;
        [SerializeField] private RuntimeAudioSystem2D audioSystem;
        [SerializeField] private EconomyWallet2D economyWallet;
        [SerializeField] private EconomyCoinBarView2D coinBarView;
        [SerializeField] private TrainHealth2D trainHealth;
        [SerializeField] private Camera mainCamera;

        public static RuntimeSceneRefs2D Instance => instance;
        public static RuntimeSceneRefs2D Existing => instance;

        public TrainRuntimeController2D TrainController => trainController;
        public GroundChunkScroller2D GroundScroller => groundScroller;
        public GroundChunkContentController2D GroundContentController => groundContentController;
        public UIRoot2D UIRoot => uiRoot;
        public RuntimeAudioSystem2D AudioSystem => audioSystem;
        public EconomyWallet2D EconomyWallet => economyWallet;
        public EconomyCoinBarView2D CoinBarView => coinBarView;
        public TrainHealth2D TrainHealth => trainHealth;
        public Camera MainCamera
        {
            get
            {
                if (mainCamera == null)
                {
                    mainCamera = Camera.main;
                }

                return mainCamera;
            }
        }

        public static RuntimeSceneRefs2D GetOrCreate()
        {
            if (instance != null)
            {
                return instance;
            }

            GameObject refsObject = new("RuntimeSceneRefs2D");
            instance = refsObject.AddComponent<RuntimeSceneRefs2D>();
            return instance;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            NormalizeReferences();
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        private void OnValidate()
        {
            NormalizeReferences();
        }

        public void ResolveSceneReferences()
        {
            NormalizeReferences();
        }

        private void NormalizeReferences()
        {
            mainCamera ??= Camera.main;
        }

        public static void Register(TrainRuntimeController2D value)
        {
            if (value != null)
            {
                GetOrCreate().trainController = value;
            }
        }

        public static void Register(GroundChunkScroller2D value)
        {
            if (value != null)
            {
                GetOrCreate().groundScroller = value;
            }
        }

        public static void Register(GroundChunkContentController2D value)
        {
            if (value != null)
            {
                GetOrCreate().groundContentController = value;
            }
        }

        public static void Register(UIRoot2D value)
        {
            if (value != null)
            {
                GetOrCreate().uiRoot = value;
            }
        }

        public static void Register(RuntimeAudioSystem2D value)
        {
            if (value != null)
            {
                GetOrCreate().audioSystem = value;
            }
        }

        public static void Register(EconomyWallet2D value)
        {
            if (value != null)
            {
                GetOrCreate().economyWallet = value;
            }
        }

        public static void Register(EconomyCoinBarView2D value)
        {
            if (value != null)
            {
                GetOrCreate().coinBarView = value;
            }
        }

        public static void Register(TrainHealth2D value)
        {
            if (value != null)
            {
                GetOrCreate().trainHealth = value;
            }
        }

        public static void Register(Camera value)
        {
            if (value != null)
            {
                GetOrCreate().mainCamera = value;
            }
        }
    }
}
