using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    /// <summary>
    /// Single train-wide energy/HP bar bound to TrainHealth2D's unified pool.
    /// Attach to UITableEnergyItem. Drives the FillBase Image (radial fill) and
    /// the value TMP_Text with smooth DOTween updates plus a punch-scale on damage.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UITrainEnergyBar2D : MonoBehaviour
    {
        [SerializeField] private TrainHealth2D trainHealth;
        [SerializeField] private Image fillImage;
        [SerializeField] private TMP_Text valueText;
        [SerializeField] private RectTransform shakeTarget;

        [Header("Animation")]
        [SerializeField, Min(0.01f)] private float fillTweenDuration = 0.3f;
        [SerializeField, Min(0.01f)] private float textTweenDuration = 0.3f;
        [SerializeField] private Ease fillEase = Ease.OutCubic;
        [SerializeField] private Ease textEase = Ease.OutCubic;
        [SerializeField] private Vector3 damagePunchScale = new(0.12f, 0.12f, 0f);
        [SerializeField, Min(0.01f)] private float damagePunchDuration = 0.22f;
        [SerializeField] private bool includeInactiveTrain = true;

        private Tween fillTween;
        private Tween textTween;
        private int displayedValue;
        private bool subscribed;

        private void Reset()
        {
            AutoBind();
        }

        private void Awake()
        {
            AutoBind();
        }

        private void OnEnable()
        {
            AutoBind();
            Subscribe();
            SnapToCurrent();
        }

        private void Start()
        {
            if (trainHealth != null)
            {
                return;
            }

            AutoBind();
            Subscribe();
            SnapToCurrent();
        }

        private void OnDisable()
        {
            Unsubscribe();
            fillTween?.Kill();
            textTween?.Kill();
            fillTween = null;
            textTween = null;
        }

        private void OnValidate()
        {
            AutoBind();
            fillTweenDuration = Mathf.Max(0.01f, fillTweenDuration);
            textTweenDuration = Mathf.Max(0.01f, textTweenDuration);
            damagePunchDuration = Mathf.Max(0.01f, damagePunchDuration);
        }

        public void SetTrainHealth(TrainHealth2D value)
        {
            if (trainHealth == value) return;
            Unsubscribe();
            trainHealth = value;
            Subscribe();
            SnapToCurrent();
        }

        private void Subscribe()
        {
            if (subscribed || trainHealth == null) return;
            trainHealth.HealthChanged += HandleHealthChanged;
            trainHealth.Damaged += HandleDamaged;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed || trainHealth == null)
            {
                subscribed = false;
                return;
            }
            trainHealth.HealthChanged -= HandleHealthChanged;
            trainHealth.Damaged -= HandleDamaged;
            subscribed = false;
        }

        private void HandleHealthChanged(TrainHealth2D pool)
        {
            AnimateTo(pool.CurrentHealth, pool.MaxHealth);
        }

        private void HandleDamaged(TrainHealth2D _, int __)
        {
            if (shakeTarget == null) return;
            shakeTarget.DOKill(complete: true);
            shakeTarget.localScale = Vector3.one;
            shakeTarget.DOPunchScale(damagePunchScale, damagePunchDuration, 6, 0.5f);
        }

        private void SnapToCurrent()
        {
            if (trainHealth == null)
            {
                ApplyImmediate(0, 1);
                return;
            }
            ApplyImmediate(trainHealth.CurrentHealth, trainHealth.MaxHealth);
        }

        private void ApplyImmediate(int current, int max)
        {
            fillTween?.Kill();
            textTween?.Kill();
            float ratio = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
            if (fillImage != null) fillImage.fillAmount = ratio;
            displayedValue = current;
            if (valueText != null) valueText.text = current.ToString();
        }

        private void AnimateTo(int current, int max)
        {
            float ratio = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;

            if (fillImage != null)
            {
                fillTween?.Kill();
                float fromFill = fillImage.fillAmount;
                fillTween = DOTween
                    .To(() => fromFill, value =>
                    {
                        fromFill = value;
                        if (fillImage != null) fillImage.fillAmount = value;
                    }, ratio, fillTweenDuration)
                    .SetEase(fillEase)
                    .SetUpdate(true);
            }

            if (valueText != null)
            {
                textTween?.Kill();
                int from = displayedValue;
                textTween = DOTween
                    .To(() => from, value =>
                    {
                        displayedValue = value;
                        valueText.text = value.ToString();
                    }, current, textTweenDuration)
                    .SetEase(textEase)
                    .SetUpdate(true);
            }
            else
            {
                displayedValue = current;
            }
        }

        private void AutoBind()
        {
            if (trainHealth == null)
            {
                RuntimeSceneRefs2D sceneRefs = RuntimeSceneRefs2D.Existing;
                trainHealth = sceneRefs != null ? sceneRefs.TrainHealth : null;
            }

            if (fillImage == null)
            {
                Transform fillBase = transform.Find("FillBase");
                if (fillBase != null)
                {
                    fillImage = fillBase.GetComponent<Image>();
                    if (fillImage == null) fillImage = fillBase.GetComponentInChildren<Image>(true);
                }
                if (fillImage == null) fillImage = GetComponentInChildren<Image>(true);
            }

            if (valueText == null)
            {
                valueText = GetComponentInChildren<TMP_Text>(true);
            }

            if (shakeTarget == null)
            {
                shakeTarget = transform as RectTransform;
            }
        }
    }
}
