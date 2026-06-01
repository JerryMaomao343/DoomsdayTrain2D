using DG.Tweening;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UIRatePointerGauge2D : MonoBehaviour
    {
        [SerializeField] private RectTransform pointerRoot;
        [SerializeField] private RectTransform pointerVisual;
        [SerializeField] private RectTransform rotateCenter;
        [SerializeField, Min(1)] private int referenceMultiplier = 6;
        [SerializeField] private float multiplierOneAngle = 38f;
        [SerializeField] private float maxMultiplierAngle = -88f;
        [SerializeField, Min(0.01f)] private float settleDuration = 0.45f;
        [SerializeField, Min(0.01f)] private float resetDuration = 0.25f;
        [SerializeField, Min(0f)] private float overshootDegrees = 10f;
        [SerializeField, Min(0f)] private float idleShakeDegrees = 2.2f;
        [SerializeField, Min(0.01f)] private float idleShakeInterval = 0.055f;
        [SerializeField, Min(0f)] private float accelerationShakeDegrees = 5.5f;
        [SerializeField, Min(0.01f)] private float accelerationShakeInterval = 0.04f;

        private Sequence moveSequence;
        private float currentTargetAngle;
        private float displayedAngle;
        private bool shakeActive;
        private float shakeDegrees;
        private float shakeFrequency = 20f;
        private float shakeSeed;

        private void Update()
        {
            if (!shakeActive || pointerRoot == null)
            {
                return;
            }

            float time = Time.unscaledTime + shakeSeed;
            float shake = Mathf.Sin(time * shakeFrequency) * shakeDegrees;
            shake += Mathf.Sin(time * shakeFrequency * 1.73f + 1.9f) * shakeDegrees * 0.35f;
            ApplyAngle(displayedAngle + shake);
        }

        private void Awake()
        {
            ResolveReferences();
            SnapToMultiplier(1);
            shakeSeed = Random.value * 10f;
        }

        private void OnEnable()
        {
            ResolveReferences();
            ApplyAngle(displayedAngle);
        }

        private void OnDisable()
        {
            KillTweens();
        }

        private void OnDestroy()
        {
            KillTweens();
        }

        private void OnValidate()
        {
            ResolveReferences();
            referenceMultiplier = Mathf.Max(1, referenceMultiplier);
        }

        public void ResetGauge(bool instant)
        {
            MoveToMultiplier(1, instant ? 0f : resetDuration);
        }

        public void SnapToMultiplier(int multiplier)
        {
            StopShake();
            currentTargetAngle = ResolveAngle(multiplier);
            displayedAngle = currentTargetAngle;
            ApplyAngle(displayedAngle);
        }

        public void MoveToMultiplier(int multiplier)
        {
            MoveToMultiplier(multiplier, settleDuration);
        }

        public void StartRollingShake()
        {
            StartShake(accelerationShakeDegrees, accelerationShakeInterval);
        }

        public void StartIdleShake()
        {
            StartShake(idleShakeDegrees, idleShakeInterval);
        }

        public void StopShake()
        {
            shakeActive = false;
            ApplyAngle(displayedAngle);
        }

        private void MoveToMultiplier(int multiplier, float duration)
        {
            ResolveReferences();
            if (pointerRoot == null)
            {
                return;
            }

            currentTargetAngle = ResolveAngle(multiplier);
            StopShake();
            moveSequence?.Kill();
            if (duration <= 0f || !Application.isPlaying)
            {
                displayedAngle = currentTargetAngle;
                ApplyAngle(displayedAngle);
                return;
            }

            float startAngle = displayedAngle;
            float direction = Mathf.Sign(currentTargetAngle - startAngle);
            if (Mathf.Approximately(direction, 0f))
            {
                direction = -1f;
            }

            float overshootAngle = currentTargetAngle + direction * overshootDegrees;
            moveSequence = DOTween.Sequence();
            moveSequence.Append(TweenDisplayedAngle(overshootAngle, duration * 0.68f).SetEase(Ease.OutCubic));
            moveSequence.Append(TweenDisplayedAngle(currentTargetAngle, duration * 0.32f).SetEase(Ease.OutBack));
            moveSequence.AppendCallback(StartIdleShake);
            moveSequence.OnKill(() => moveSequence = null);
        }

        private void StartShake(float degrees, float interval)
        {
            ResolveReferences();
            if (pointerRoot == null || degrees <= 0f)
            {
                return;
            }

            shakeDegrees = degrees;
            shakeFrequency = 1f / Mathf.Max(0.01f, interval);
            shakeActive = true;
        }

        private Tween TweenDisplayedAngle(float angle, float duration)
        {
            return DOTween.To(
                () => displayedAngle,
                value =>
                {
                    displayedAngle = value;
                    if (!shakeActive)
                    {
                        ApplyAngle(displayedAngle);
                    }
                },
                angle,
                Mathf.Max(0.01f, duration));
        }

        private float ResolveAngle(int multiplier)
        {
            float normalized = Mathf.InverseLerp(1f, Mathf.Max(1f, referenceMultiplier), Mathf.Max(1, multiplier));
            normalized = Mathf.Clamp01(normalized);
            return Mathf.Lerp(multiplierOneAngle, maxMultiplierAngle, normalized);
        }

        private void ApplyAngle(float angle)
        {
            if (pointerRoot == null)
            {
                return;
            }

            pointerRoot.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void ResolveReferences()
        {
            if (pointerRoot != null)
            {
                EnsurePointerParentedToCenter();
                return;
            }

            rotateCenter = FindDeepChild(transform, "RotateCenter") as RectTransform;
            pointerVisual = FindDeepChild(transform, "Pointer") as RectTransform;
            if (pointerRoot == null)
            {
                pointerRoot = rotateCenter != null ? rotateCenter : pointerVisual;
            }

            pointerRoot ??= transform as RectTransform;
            EnsurePointerParentedToCenter();
        }

        private void EnsurePointerParentedToCenter()
        {
            if (rotateCenter == null || pointerVisual == null || pointerVisual == rotateCenter)
            {
                return;
            }

            if (pointerVisual.parent == rotateCenter)
            {
                return;
            }

            pointerVisual.SetParent(rotateCenter, true);
            pointerRoot = rotateCenter;
        }

        private void KillTweens()
        {
            moveSequence?.Kill();
            moveSequence = null;
            shakeActive = false;
        }

        private static float NormalizeAngle(float angle)
        {
            angle %= 360f;
            if (angle > 180f)
            {
                angle -= 360f;
            }

            if (angle < -180f)
            {
                angle += 360f;
            }

            return angle;
        }

        private static Transform FindDeepChild(Transform root, string targetName)
        {
            if (root == null)
            {
                return null;
            }

            if (root.name == targetName)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeepChild(root.GetChild(i), targetName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
