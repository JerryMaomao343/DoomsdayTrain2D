using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UIGridFoilDriver2D : MonoBehaviour
    {
        public static UIGridFoilDriver2D Instance { get; private set; }

        [SerializeField] private Transform motionSource;

        [Header("Sheen Behaviour")]
        [Tooltip("Sweep angle in degrees, must match the material's _SweepAngle.")]
        [SerializeField, Range(0f, 180f)] private float sweepAngle = 70f;

        [Tooltip("How quickly the sheen's coast velocity decays toward zero, in 1/seconds.")]
        [SerializeField, Min(0f)] private float velocityDecay = 6f;

        [SerializeField, Range(0f, 1f)] private float intensity = 1f;

        private static readonly int CenterId = Shader.PropertyToID("_FoilSheenCenter");
        private static readonly int IntensityId = Shader.PropertyToID("_FoilSheenIntensity");

        private Canvas cachedCanvas;
        private Transform cachedCanvasFor;
        private float currentCenter;
        private float bandVelocity;
        private float lastTarget;
        private bool initialized;

        public static void EnsureInstance(Transform fallbackHost)
        {
            if (Instance != null) return;
            if (fallbackHost == null) return;

            UIGridFoilDriver2D existing = fallbackHost.root.GetComponentInChildren<UIGridFoilDriver2D>(true);
            if (existing != null)
            {
                Instance = existing;
                if (existing.motionSource == null) existing.motionSource = fallbackHost;
                return;
            }

            GameObject go = new GameObject("UIGridFoilDriver2D");
            go.transform.SetParent(fallbackHost, false);
            Instance = go.AddComponent<UIGridFoilDriver2D>();
            Instance.motionSource = fallbackHost;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            if (motionSource == null) motionSource = transform;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float target = GetCenter();
            if (!initialized)
            {
                currentCenter = target;
                lastTarget = target;
                initialized = true;
                PushGlobals(currentCenter, intensity);
                return;
            }

            float motionVel = -(target - lastTarget) / dt;
            lastTarget = target;

            float decay = 1f - Mathf.Exp(-velocityDecay * dt);
            bandVelocity = Mathf.Lerp(bandVelocity, 0f, decay);

            if (motionVel != 0f)
            {
                bool reversing = bandVelocity != 0f && Mathf.Sign(motionVel) != Mathf.Sign(bandVelocity);
                if (reversing || Mathf.Abs(motionVel) > Mathf.Abs(bandVelocity))
                {
                    bandVelocity = motionVel;
                }
            }

            currentCenter += bandVelocity * dt;
            PushGlobals(currentCenter, intensity);
        }

        private float GetCenter()
        {
            Transform t = motionSource != null ? motionSource : transform;
            Canvas canvas = ResolveCanvas(t);
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;
            Vector3 sp = RectTransformUtility.WorldToScreenPoint(cam, t.position);
            Vector2 fromCenter = (Vector2)sp - new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float r = sweepAngle * Mathf.Deg2Rad;
            return fromCenter.x * Mathf.Cos(r) - fromCenter.y * Mathf.Sin(r);
        }

        private Canvas ResolveCanvas(Transform t)
        {
            if (cachedCanvas != null && cachedCanvasFor == t) return cachedCanvas;
            cachedCanvasFor = t;
            cachedCanvas = t.GetComponentInParent<Canvas>();
            return cachedCanvas;
        }

        private static void PushGlobals(float center, float intensity)
        {
            Shader.SetGlobalFloat(CenterId, center);
            Shader.SetGlobalFloat(IntensityId, Mathf.Clamp01(intensity));
        }
    }
}
