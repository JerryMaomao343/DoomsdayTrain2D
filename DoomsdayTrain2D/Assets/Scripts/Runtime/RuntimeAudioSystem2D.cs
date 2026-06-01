using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DefaultExecutionOrder(-2900)]
    [DisallowMultipleComponent]
    public sealed class RuntimeAudioSystem2D : MonoBehaviour
    {
        private const string MachineGunClipPath = "Audio/MachineGunFire";
        private const string EnergyGunClipPath = "Audio/EnergyGunFire";
        private const string RailwayClipPath = "Audio/Railway";
        private const string UiClickClipPath = "Audio/UIPopClick";
        private const string HitmarkClipPath = "Audio/HitmarkEffect";
        private const string CooldownClipPath = "Audio/Cooldown";
        private const string ReloadMagazineClipPath = "Audio/ReloadMagazine";
        private const string CoinDropClipPath = "Audio/coin2";
        private const string ReelClipPath = "Audio/reel";
        private const string NumberConfirmClipPath = "Audio/NumberConfirm";
        private const string SameNumberConfirmClipPath = "Audio/SameNumberConfirm";
        private const string LeverTouchClipPath = "Audio/lever_touch";
        private const string UiPop1NClipPath = "Audio/UIPop1_N";

        private static RuntimeAudioSystem2D instance;
        private static bool isShuttingDown;

        [SerializeField] private AudioClip machineGunFireClip;
        [SerializeField] private AudioClip energyGunFireClip;
        [SerializeField] private AudioClip railwayClip;
        [SerializeField] private AudioClip uiClickClip;
        [SerializeField] private AudioClip hitmarkClip;
        [SerializeField] private AudioClip cooldownClip;
        [SerializeField] private AudioClip reloadMagazineClip;
        [SerializeField] private AudioClip coinDropClip;
        [SerializeField] private AudioClip reelClip;
        [SerializeField] private AudioClip numberConfirmClip;
        [SerializeField] private AudioClip sameNumberConfirmClip;
        [SerializeField] private AudioClip leverTouchClip;
        [SerializeField] private AudioClip uiPop1NClip;
        [SerializeField, Range(0f, 1f)] private float machineGunVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] private float energyGunVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] private float railwayVolume = 0.45f;
        [SerializeField, Range(0f, 1f)] private float uiClickVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float hitmarkVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float cooldownVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float reloadMagazineVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float coinDropVolume = 0.85f;
        [SerializeField, Range(0f, 1f)] private float reelVolume = 0.75f;
        [SerializeField, Range(0f, 1f)] private float numberConfirmVolume = 0.85f;
        [SerializeField, Range(0f, 1f)] private float sameNumberConfirmVolume = 0.9f;
        [SerializeField, Range(0f, 1f)] private float leverTouchVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float uiPop1NVolume = 0.8f;
        [SerializeField, Min(0.1f)] private float railwayMinPitch = 0.65f;
        [SerializeField, Min(0.1f)] private float railwayMaxPitch = 1f;
        [SerializeField, Range(0f, 0.1f)] private float railwayStopThreshold = 0.001f;

        private AudioSource machineGunSource;
        private AudioSource energyGunSource;
        private AudioSource railwaySource;
        private AudioSource uiSource;
        private AudioSource oneShotSource;
        private int activeMachineGunRequests;
        private int activeEnergyGunRequests;

        public static RuntimeAudioSystem2D Instance
        {
            get
            {
                if (isShuttingDown)
                {
                    return null;
                }

                if (instance == null)
                {
                    RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
                    instance = refs != null ? refs.AudioSystem : null;
                }

                if (instance == null)
                {
                    GameObject audioRoot = new("RuntimeAudioSystem");
                    instance = audioRoot.AddComponent<RuntimeAudioSystem2D>();
                }

                return instance;
            }
        }

        private void Awake()
        {
            isShuttingDown = false;

            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            RuntimeSceneRefs2D.Register(this);
            LoadClipsIfNeeded();
            EnsureSources();
        }

        private void OnApplicationQuit()
        {
            isShuttingDown = true;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        public static void SetMachineGunFiring(bool firing)
        {
            RuntimeAudioSystem2D audioSystem = firing ? Instance : FindExistingInstance();
            if (audioSystem == null)
            {
                return;
            }

            audioSystem.activeMachineGunRequests += firing ? 1 : -1;
            audioSystem.activeMachineGunRequests = Mathf.Max(0, audioSystem.activeMachineGunRequests);
            audioSystem.UpdateMachineGunLoop();
        }

        public static void SetEnergyGunFiring(bool firing)
        {
            RuntimeAudioSystem2D audioSystem = firing ? Instance : FindExistingInstance();
            if (audioSystem == null)
            {
                return;
            }

            audioSystem.activeEnergyGunRequests += firing ? 1 : -1;
            audioSystem.activeEnergyGunRequests = Mathf.Max(0, audioSystem.activeEnergyGunRequests);
            audioSystem.UpdateEnergyGunLoop();
        }

        public static void SetRailwayMoving(bool moving)
        {
            SetRailwaySpeed(moving ? 1f : 0f);
        }

        public static void SetRailwaySpeed(float normalizedSpeed)
        {
            RuntimeAudioSystem2D audioSystem = normalizedSpeed > 0f ? Instance : FindExistingInstance();
            if (audioSystem == null)
            {
                return;
            }

            audioSystem.ApplyRailwaySpeed(normalizedSpeed);
        }

        public static void PlayUiClick()
        {
            RuntimeAudioSystem2D audioSystem = Instance;
            if (audioSystem == null)
            {
                return;
            }

            audioSystem.EnsureSources();
            if (audioSystem.uiClickClip != null && audioSystem.uiSource != null)
            {
                audioSystem.uiSource.PlayOneShot(audioSystem.uiClickClip, audioSystem.uiClickVolume);
            }
        }

        public static void PlayEnemyDeath()
        {
            RuntimeAudioSystem2D audioSystem = Instance;
            audioSystem?.PlayOneShot(audioSystem.hitmarkClip, audioSystem.hitmarkVolume);
        }

        public static void PlayEnergyGunReload()
        {
            RuntimeAudioSystem2D audioSystem = Instance;
            audioSystem?.PlayOneShot(audioSystem.cooldownClip, audioSystem.cooldownVolume);
        }

        public static void PlayMachineGunReload()
        {
            RuntimeAudioSystem2D audioSystem = Instance;
            audioSystem?.PlayOneShot(audioSystem.reloadMagazineClip, audioSystem.reloadMagazineVolume);
        }

        public static void PlayCoinDrop()
        {
            RuntimeAudioSystem2D audioSystem = Instance;
            audioSystem?.PlayOneShot(audioSystem.coinDropClip, audioSystem.coinDropVolume);
        }

        public static void PlayTableReel()
        {
            RuntimeAudioSystem2D audioSystem = Instance;
            audioSystem?.PlayOneShot(audioSystem.reelClip, audioSystem.reelVolume);
        }

        public static void PlayTableNumberConfirm()
        {
            RuntimeAudioSystem2D audioSystem = Instance;
            audioSystem?.PlayOneShot(audioSystem.numberConfirmClip, audioSystem.numberConfirmVolume);
        }

        public static void PlayTableSameNumberConfirm()
        {
            RuntimeAudioSystem2D audioSystem = Instance;
            audioSystem?.PlayOneShot(audioSystem.sameNumberConfirmClip, audioSystem.sameNumberConfirmVolume);
        }

        public static void PlayTableLeverTouch()
        {
            RuntimeAudioSystem2D audioSystem = Instance;
            audioSystem?.PlayOneShot(audioSystem.leverTouchClip, audioSystem.leverTouchVolume);
        }

        public static void PlayTableMultiplierPop()
        {
            RuntimeAudioSystem2D audioSystem = Instance;
            audioSystem?.PlayOneShot(audioSystem.uiPop1NClip, audioSystem.uiPop1NVolume);
        }

        private static RuntimeAudioSystem2D FindExistingInstance()
        {
            if (instance != null)
            {
                return instance;
            }

            if (isShuttingDown)
            {
                return null;
            }

            RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
            instance = refs != null ? refs.AudioSystem : null;
            return instance;
        }

        public static RuntimeAudioSystem2D ExistingInstance => instance;

        private void UpdateMachineGunLoop()
        {
            SetLoop(machineGunSource, machineGunFireClip, machineGunVolume, activeMachineGunRequests > 0);
        }

        private void UpdateEnergyGunLoop()
        {
            SetLoop(energyGunSource, energyGunFireClip, energyGunVolume, activeEnergyGunRequests > 0);
        }

        private void ApplyRailwaySpeed(float normalizedSpeed)
        {
            EnsureSources();
            if (railwaySource == null || railwayClip == null)
            {
                return;
            }

            float speed01 = Mathf.Clamp01(normalizedSpeed);
            if (speed01 <= railwayStopThreshold)
            {
                railwaySource.volume = 0f;
                railwaySource.pitch = railwayMaxPitch;
                if (railwaySource.isPlaying)
                {
                    railwaySource.Stop();
                }

                return;
            }

            railwaySource.clip = railwayClip;
            railwaySource.loop = true;
            railwaySource.volume = railwayVolume * speed01;
            railwaySource.pitch = railwayMaxPitch;

            if (!railwaySource.isPlaying)
            {
                railwaySource.Play();
            }
        }

        private void SetLoop(AudioSource source, AudioClip clip, float volume, bool shouldPlay)
        {
            EnsureSources();
            if (source == null || clip == null)
            {
                return;
            }

            source.clip = clip;
            source.loop = true;
            source.volume = volume;

            if (shouldPlay)
            {
                if (!source.isPlaying)
                {
                    source.Play();
                }
            }
            else if (source.isPlaying)
            {
                source.Stop();
            }
        }

        private void PlayOneShot(AudioClip clip, float volume)
        {
            EnsureSources();
            if (oneShotSource != null && clip != null)
            {
                oneShotSource.PlayOneShot(clip, volume);
            }
        }

        private void LoadClipsIfNeeded()
        {
            machineGunFireClip ??= Resources.Load<AudioClip>(MachineGunClipPath);
            energyGunFireClip ??= Resources.Load<AudioClip>(EnergyGunClipPath);
            railwayClip ??= Resources.Load<AudioClip>(RailwayClipPath);
            uiClickClip ??= Resources.Load<AudioClip>(UiClickClipPath);
            hitmarkClip ??= Resources.Load<AudioClip>(HitmarkClipPath);
            cooldownClip ??= Resources.Load<AudioClip>(CooldownClipPath);
            reloadMagazineClip ??= Resources.Load<AudioClip>(ReloadMagazineClipPath);
            coinDropClip ??= Resources.Load<AudioClip>(CoinDropClipPath);
            reelClip ??= Resources.Load<AudioClip>(ReelClipPath);
            numberConfirmClip ??= Resources.Load<AudioClip>(NumberConfirmClipPath);
            sameNumberConfirmClip ??= Resources.Load<AudioClip>(SameNumberConfirmClipPath);
            leverTouchClip ??= Resources.Load<AudioClip>(LeverTouchClipPath);
            uiPop1NClip ??= Resources.Load<AudioClip>(UiPop1NClipPath);
        }

        private void EnsureSources()
        {
            if (isShuttingDown)
            {
                return;
            }

            LoadClipsIfNeeded();
            machineGunSource ??= CreateSource("MachineGunFireAudio", true);
            energyGunSource ??= CreateSource("EnergyGunFireAudio", true);
            railwaySource ??= CreateSource("RailwayAudio", true);
            uiSource ??= CreateSource("UiClickAudio", false);
            oneShotSource ??= CreateSource("OneShotAudio", false);
        }

        private AudioSource CreateSource(string sourceName, bool loop)
        {
            if (isShuttingDown)
            {
                return null;
            }

            Transform existing = transform.Find(sourceName);
            GameObject sourceObject = existing != null ? existing.gameObject : new GameObject(sourceName);
            sourceObject.transform.SetParent(transform, false);

            AudioSource source = sourceObject.GetComponent<AudioSource>();
            if (source == null)
            {
                source = sourceObject.AddComponent<AudioSource>();
            }

            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            return source;
        }
    }
}
