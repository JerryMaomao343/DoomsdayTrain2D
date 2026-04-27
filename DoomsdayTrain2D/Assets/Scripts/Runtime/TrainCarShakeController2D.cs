using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class TrainCarShakeController2D : MonoBehaviour
    {
        [Header("Targets")]
        [SerializeField] private bool autoCollectCarriages = true;
        [SerializeField] private Transform[] carriageRoots = Array.Empty<Transform>();

        [Header("Continuous Shake")]
        [SerializeField] private Vector2 positionAmplitude = new(0.025f, 0.015f);
        [SerializeField] private float rotationAmplitude = 0.45f;
        [SerializeField, Min(0.01f)] private float noiseSpeed = 2.4f;
        [SerializeField, Min(0f)] private float amplitudeFalloffPerCarriage = 0.08f;
        [SerializeField, Min(0f)] private float phaseOffsetPerCarriage = 11.73f;

        [Header("Random Bumps")]
        [SerializeField] private Vector2 bumpPositionStrength = new(0.03f, 0.02f);
        [SerializeField] private float bumpRotationStrength = 0.75f;
        [SerializeField, Min(0.05f)] private float bumpDuration = 0.35f;
        [SerializeField, Min(0.1f)] private float bumpIntervalMin = 0.9f;
        [SerializeField, Min(0.1f)] private float bumpIntervalMax = 1.8f;

        private CarriageRuntimeState[] carriageStates = Array.Empty<CarriageRuntimeState>();
        private float motionBlend = 1f;

        [Serializable]
        private sealed class CarriageRuntimeState
        {
            public Transform root;
            public Vector3 baseLocalPosition;
            public Vector3 baseLocalEulerAngles;
            public float phaseSeed;
            public float amplitudeScale;
            public float nextBumpTime;
            public bool bumpActive;
        }

        public float MotionBlend => motionBlend;

        private void Reset()
        {
            RefreshCarriages();
        }

        private void OnValidate()
        {
            bumpIntervalMax = Mathf.Max(bumpIntervalMin, bumpIntervalMax);
            if (autoCollectCarriages && !Application.isPlaying)
            {
                RefreshCarriages();
            }
        }

        private void Awake()
        {
            if (autoCollectCarriages)
            {
                RefreshCarriages();
            }

            BuildRuntimeState();
        }

        private void OnEnable()
        {
            if (autoCollectCarriages && carriageRoots.Length == 0)
            {
                RefreshCarriages();
            }

            if (carriageStates.Length == 0)
            {
                BuildRuntimeState();
            }
        }

        private void LateUpdate()
        {
            if (carriageStates.Length == 0)
            {
                return;
            }

            float blend = Mathf.Clamp01(motionBlend);
            float time = Time.time;
            for (int i = 0; i < carriageStates.Length; i++)
            {
                CarriageRuntimeState state = carriageStates[i];
                if (state == null || state.root == null)
                {
                    continue;
                }

                if (blend <= 0.001f)
                {
                    StopBump(state);
                    RestoreBasePose(state);
                    continue;
                }

                if (!state.bumpActive && time >= state.nextBumpTime)
                {
                    BeginBump(state, time);
                }

                if (state.bumpActive)
                {
                    continue;
                }

                Vector2 noiseOffset = new(
                    EvaluateNoise(time * noiseSpeed, state.phaseSeed + 13.1f),
                    EvaluateNoise(time * (noiseSpeed * 0.92f), state.phaseSeed + 37.7f));
                noiseOffset = Vector2.Scale(noiseOffset, positionAmplitude * (state.amplitudeScale * blend));

                float noiseRotation = EvaluateNoise(time * (noiseSpeed * 0.84f), state.phaseSeed + 79.3f)
                    * rotationAmplitude * (state.amplitudeScale * blend);

                state.root.localPosition = state.baseLocalPosition + new Vector3(
                    noiseOffset.x,
                    noiseOffset.y,
                    0f);

                Vector3 localEulerAngles = state.baseLocalEulerAngles;
                localEulerAngles.z += noiseRotation;
                state.root.localEulerAngles = localEulerAngles;
            }
        }

        public void SetMotionBlend(float blend)
        {
            motionBlend = Mathf.Clamp01(blend);
            if (motionBlend > 0.001f)
            {
                return;
            }

            for (int i = 0; i < carriageStates.Length; i++)
            {
                CarriageRuntimeState state = carriageStates[i];
                if (state == null)
                {
                    continue;
                }

                StopBump(state);
                RestoreBasePose(state);
            }
        }

        [ContextMenu("Refresh Carriages")]
        public void RefreshCarriages()
        {
            List<Transform> results = new();
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child == null)
                {
                    continue;
                }

                if (child.GetComponentInChildren<Renderer>(true) == null)
                {
                    continue;
                }

                results.Add(child);
            }

            carriageRoots = results.ToArray();
        }

        private void BuildRuntimeState()
        {
            bumpIntervalMax = Mathf.Max(bumpIntervalMin, bumpIntervalMax);

            List<CarriageRuntimeState> states = new();
            for (int i = 0; i < carriageRoots.Length; i++)
            {
                Transform carriageRoot = carriageRoots[i];
                if (carriageRoot == null)
                {
                    continue;
                }

                CarriageRuntimeState state = new()
                {
                    root = carriageRoot,
                    baseLocalPosition = carriageRoot.localPosition,
                    baseLocalEulerAngles = carriageRoot.localEulerAngles,
                    phaseSeed = 17.31f + i * phaseOffsetPerCarriage,
                    amplitudeScale = Mathf.Max(0.2f, 1f - i * amplitudeFalloffPerCarriage)
                };

                ScheduleNextBump(state, Time.time + i * 0.15f);
                states.Add(state);
            }

            carriageStates = states.ToArray();
        }

        private void BeginBump(CarriageRuntimeState state, float time)
        {
            state.bumpActive = true;
            float blend = Mathf.Clamp01(motionBlend);
            Vector3 bumpTarget = state.baseLocalPosition + new Vector3(
                UnityEngine.Random.Range(-bumpPositionStrength.x, bumpPositionStrength.x) * blend,
                UnityEngine.Random.Range(-bumpPositionStrength.y, bumpPositionStrength.y) * blend,
                0f);
            Vector3 bumpRotation = state.baseLocalEulerAngles + new Vector3(
                0f,
                0f,
                UnityEngine.Random.Range(-bumpRotationStrength, bumpRotationStrength) * state.amplitudeScale * blend);

            Sequence sequence = DOTween.Sequence();
            sequence.Append(state.root.DOLocalMove(bumpTarget, bumpDuration * 0.4f).SetEase(Ease.OutQuad));
            sequence.Join(state.root.DOLocalRotate(bumpRotation, bumpDuration * 0.4f).SetEase(Ease.OutQuad));
            sequence.Append(state.root.DOLocalMove(state.baseLocalPosition, bumpDuration * 0.6f).SetEase(Ease.InOutSine));
            sequence.Join(state.root.DOLocalRotate(state.baseLocalEulerAngles, bumpDuration * 0.6f).SetEase(Ease.InOutSine));
            sequence.OnComplete(() =>
            {
                state.bumpActive = false;
                ScheduleNextBump(state, Time.time);
            });
        }

        private void ScheduleNextBump(CarriageRuntimeState state, float time)
        {
            state.nextBumpTime = time + UnityEngine.Random.Range(bumpIntervalMin, bumpIntervalMax);
        }

        private static float EvaluateNoise(float time, float seed)
        {
            return (Mathf.PerlinNoise(time, seed) - 0.5f) * 2f;
        }

        private static void RestoreBasePose(CarriageRuntimeState state)
        {
            if (state?.root == null)
            {
                return;
            }

            state.root.localPosition = state.baseLocalPosition;
            state.root.localEulerAngles = state.baseLocalEulerAngles;
        }

        private static void StopBump(CarriageRuntimeState state)
        {
            if (state?.root == null)
            {
                return;
            }

            state.root.DOKill();
            state.bumpActive = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            TrainCarShakeController2D existing = UnityEngine.Object.FindObjectOfType<TrainCarShakeController2D>(true);
            if (existing != null)
            {
                if (existing.autoCollectCarriages && existing.carriageRoots.Length == 0)
                {
                    existing.RefreshCarriages();
                }

                return;
            }

            GameObject trainRoot = FindTrainRoot(SceneManager.GetActiveScene());
            if (trainRoot == null)
            {
                return;
            }

            TrainCarShakeController2D controller = trainRoot.GetComponent<TrainCarShakeController2D>();
            if (controller == null)
            {
                controller = trainRoot.AddComponent<TrainCarShakeController2D>();
            }

            controller.RefreshCarriages();
        }

        private static GameObject FindTrainRoot(Scene scene)
        {
            if (!scene.IsValid())
            {
                return null;
            }

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root == null)
                {
                    continue;
                }

                if (string.Equals(root.name, "Train", StringComparison.Ordinal))
                {
                    return root;
                }
            }

            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root == null)
                {
                    continue;
                }

                for (int j = 0; j < root.transform.childCount; j++)
                {
                    if (root.transform.GetChild(j).name.IndexOf("TrainCarriage", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return root;
                    }
                }
            }

            return null;
        }

        private void OnDestroy()
        {
            transform.DOKill();
            for (int i = 0; i < carriageStates.Length; i++)
            {
                CarriageRuntimeState state = carriageStates[i];
                if (state?.root != null)
                {
                    state.root.DOKill();
                }
            }
        }
    }
}
