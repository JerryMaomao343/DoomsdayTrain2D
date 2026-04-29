using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class RuntimeAudioSystem2D : MonoBehaviour
    {
        private const string MachineGunClipPath = "Audio/MachineGunFire";
        private const string RailwayClipPath = "Audio/Railway";
        private const string UiClickClipPath = "Audio/UIPopClick";

        private static RuntimeAudioSystem2D instance;
        private static bool isShuttingDown;

        [SerializeField] private AudioClip machineGunFireClip;
        [SerializeField] private AudioClip railwayClip;
        [SerializeField] private AudioClip uiClickClip;
        [SerializeField, Range(0f, 1f)] private float machineGunVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] private float railwayVolume = 0.45f;
        [SerializeField, Range(0f, 1f)] private float uiClickVolume = 0.8f;

        private AudioSource machineGunSource;
        private AudioSource railwaySource;
        private AudioSource uiSource;
        private int activeMachineGunRequests;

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
                    instance = FindObjectOfType<RuntimeAudioSystem2D>(true);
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

        public static void SetRailwayMoving(bool moving)
        {
            RuntimeAudioSystem2D audioSystem = moving ? Instance : FindExistingInstance();
            if (audioSystem == null)
            {
                return;
            }

            audioSystem.SetLoop(audioSystem.railwaySource, audioSystem.railwayClip, audioSystem.railwayVolume, moving);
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

            instance = FindObjectOfType<RuntimeAudioSystem2D>(true);
            return instance;
        }

        private void UpdateMachineGunLoop()
        {
            SetLoop(machineGunSource, machineGunFireClip, machineGunVolume, activeMachineGunRequests > 0);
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

        private void LoadClipsIfNeeded()
        {
            machineGunFireClip ??= Resources.Load<AudioClip>(MachineGunClipPath);
            railwayClip ??= Resources.Load<AudioClip>(RailwayClipPath);
            uiClickClip ??= Resources.Load<AudioClip>(UiClickClipPath);
        }

        private void EnsureSources()
        {
            if (isShuttingDown)
            {
                return;
            }

            LoadClipsIfNeeded();
            machineGunSource ??= CreateSource("MachineGunFireAudio", true);
            railwaySource ??= CreateSource("RailwayAudio", true);
            uiSource ??= CreateSource("UiClickAudio", false);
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
