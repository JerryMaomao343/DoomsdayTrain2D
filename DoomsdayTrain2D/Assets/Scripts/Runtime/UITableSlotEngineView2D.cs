using System;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UITableSlotEngineView2D : MonoBehaviour
    {
        private const int UnsetResult = -1;

        [Header("Tuning")]
        [SerializeField] private UITableTuningConfig2D tuningConfig;

        [SerializeField] private TMP_Text[] reelTexts = Array.Empty<TMP_Text>();
        [SerializeField] private TMP_Text stepsText;
        [SerializeField] private TMP_Text multiplierText;
        [SerializeField] private RectTransform numberPanel;
        [SerializeField] private RectTransform rateItem;
        [SerializeField] private RectTransform reelsRoot;
        [SerializeField] private UITextBubble2D textBubblePrefab;
        [SerializeField, Min(0)] private int minValue = 0;
        [SerializeField, Min(0)] private int maxValue = 3;
        [SerializeField, Min(0.01f)] private float firstReelDuration = 0.48f;
        [SerializeField, Min(0.01f)] private float resultStepInterval = 1f;
        [SerializeField, Min(0.01f)] private float textRollTickInterval = 0.055f;
        [SerializeField, Min(0f)] private float textRollOffset = 42f;
        [SerializeField, Min(0.01f)] private float panelPopDuration = 0.16f;
        [SerializeField, Range(0.1f, 0.9f)] private float reelCueIntervalRatio = 0.5f;
        [SerializeField] private Vector3 panelPopScale = new(0.08f, 0.08f, 0f);
        [SerializeField] private Vector3 reelCuePunchScale = new(0.12f, 0.12f, 0f);
        [SerializeField] private Vector3 reelSwayRotation = new(0f, 0f, 16f);
        [SerializeField] private Vector3 multiplierPulseScale = new(0.25f, 0.25f, 0f);
        [SerializeField] private Vector3 stopPunchScale = new(0.35f, 0.35f, 0f);
        [SerializeField] private Vector2 multiplierBubbleHorizontalRange = new(70f, 150f);
        [SerializeField] private Vector2 multiplierBubbleVerticalRange = new(-36f, 58f);
        [SerializeField] private Color duplicateMultiplierBubbleColor = new(1f, 0.85f, 0.35f, 0.98f);
        [SerializeField] private Color tripleMultiplierBubbleColor = new(1f, 0.65f, 0.25f, 0.98f);

        private readonly int[] stoppedResults = { UnsetResult, UnsetResult, UnsetResult };
        private readonly int[] lastResults = { 0, 0, 0 };
        private readonly Vector2[] reelTextBasePositions = { Vector2.zero, Vector2.zero, Vector2.zero };
        private Sequence rollSequence;
        private Tween multiplierApplyTween;
        private Canvas cachedCanvas;
        private Camera cachedCamera;

        public bool IsRolling { get; private set; }
        public int LastSteps { get; private set; }
        public int LastMultiplier { get; private set; } = 1;
        private int lastAppliedMatchCount = 1;

        public void SetTuningConfig(UITableTuningConfig2D config)
        {
            tuningConfig = config;
            ApplyTuningConfig();
        }

        private void Awake()
        {
            ApplyTuningConfig();
            ResolveReferences();
            RenderResults(lastResults);
        }

        private void OnValidate()
        {
            ApplyTuningConfig();
            ResolveReferences();
        }

        private void OnDisable()
        {
            KillTween();
            IsRolling = false;
        }

        private void OnDestroy()
        {
            KillTween();
        }

        public int[] CreateRollResults()
        {
            ApplyTuningConfig();
            ResolveRange();
            return new[]
            {
                UnityEngine.Random.Range(minValue, maxValue + 1),
                UnityEngine.Random.Range(minValue, maxValue + 1),
                UnityEngine.Random.Range(minValue, maxValue + 1)
            };
        }

        public Tween PlayRoll(int[] results, Action completed = null)
        {
            if (results == null || results.Length < 3)
            {
                results = CreateRollResults();
            }

            ApplyTuningConfig();
            ResolveReferences();
            ResolveRange();
            KillTween();
            ResolveVisualReferences();

            IsRolling = true;
            stoppedResults[0] = stoppedResults[1] = stoppedResults[2] = UnsetResult;
            lastAppliedMatchCount = 1;
            LastMultiplier = 1;
            RenderMultiplier();

            rollSequence = DOTween.Sequence();
            PlayPanelIntro();
            for (int i = 0; i < 3; i++)
            {
                int reelIndex = i;
                int finalValue = Mathf.Clamp(results[i], minValue, maxValue);
                ReelTiming timing = GetReelTiming(reelIndex);
                Tween reelPulse = PulseReel(reelIndex, timing.ReelPulseDuration, finalValue);
                if (reelPulse != null)
                {
                    rollSequence.Insert(0f, reelPulse);
                }
                else
                {
                    rollSequence.InsertCallback(timing.ResultTime, () => CompleteReelStop(reelIndex, finalValue));
                }
            }

            rollSequence.OnComplete(() =>
            {
                IsRolling = false;
                for (int i = 0; i < 3; i++)
                {
                    lastResults[i] = Mathf.Clamp(results[i], minValue, maxValue);
                }

                RenderResults(lastResults);
                completed?.Invoke();
            });

            rollSequence.OnKill(() => rollSequence = null);
            return rollSequence;
        }

        private void RenderResults(int[] results)
        {
            ResolveReferences();
            UITableSlotOutcome2D outcome = UITableSlotOutcome2D.FromValues(results, minValue, maxValue, UnsetResult);
            LastSteps = outcome.Steps;

            for (int i = 0; i < 3; i++)
            {
                int value = i < outcome.Values.Length ? outcome.Values[i] : 0;
                if (i < reelTexts.Length && reelTexts[i] != null)
                {
                    reelTexts[i].text = value.ToString();
                }
            }

            if (stepsText != null)
            {
                stepsText.text = LastSteps.ToString();
            }

            RenderMultiplier();
        }

        private void PlayPanelIntro()
        {
            if (numberPanel != null)
            {
                numberPanel.DOKill();
                numberPanel.localScale = Vector3.one;
                numberPanel.DOPunchScale(panelPopScale, panelPopDuration, 6, 0.5f);
            }

            if (reelsRoot != null)
            {
                reelsRoot.DOKill();
                reelsRoot.localScale = Vector3.one;
                reelsRoot.DOPunchScale(new Vector3(0.04f, 0.04f, 0f), panelPopDuration, 4, 0.35f);
            }
        }

        private Tween PulseReel(int reelIndex, float duration, int finalValue)
        {
            RectTransform reelRoot = GetReelRoot(reelIndex);
            if (reelRoot == null)
            {
                return null;
            }

            reelRoot.DOKill();
            reelRoot.localScale = Vector3.one;
            Quaternion localRotation = reelRoot.localRotation;
            Sequence sequence = DOTween.Sequence();
            float swayDuration = Mathf.Max(0.01f, duration);
            sequence.Join(reelRoot.DOPunchScale(reelCuePunchScale, swayDuration, 6, 0.45f));
            sequence.Join(reelRoot.DOPunchRotation(reelSwayRotation, swayDuration, 12, 0.85f));

            Tween textRoll = PlayReelTextRoll(reelIndex, swayDuration);
            if (textRoll != null)
            {
                sequence.Join(textRoll);
            }

            sequence.OnComplete(() =>
            {
                reelRoot.localRotation = localRotation;
                reelRoot.localScale = Vector3.one;
                CompleteReelStop(reelIndex, finalValue);
            });

            return sequence;
        }

        private Tween PlayReelTextRoll(int reelIndex, float duration)
        {
            TMP_Text reelText = reelIndex >= 0 && reelIndex < reelTexts.Length ? reelTexts[reelIndex] : null;
            if (reelText == null)
            {
                return null;
            }

            RectTransform textRect = reelText.rectTransform;
            Vector2 basePosition = textRect.anchoredPosition;
            if (reelIndex >= 0 && reelIndex < reelTextBasePositions.Length)
            {
                reelTextBasePositions[reelIndex] = basePosition;
            }

            float nextTick = 0f;
            int lastRandomValue = -1;
            return DOTween.To(
                    () => 0f,
                    elapsed =>
                    {
                        if (elapsed < nextTick)
                        {
                            return;
                        }

                        int value = UnityEngine.Random.Range(minValue, maxValue + 1);
                        if (value == lastRandomValue)
                        {
                            value = value >= maxValue ? minValue : value + 1;
                        }

                        lastRandomValue = value;
                        reelText.text = value.ToString();
                        textRect.DOKill();
                        textRect.anchoredPosition = basePosition + new Vector2(0f, textRollOffset);
                        textRect.localScale = Vector3.one * 0.85f;
                        float halfStepDuration = Mathf.Min(textRollTickInterval * 0.48f, 0.05f);
                        Sequence textStep = DOTween.Sequence().SetTarget(textRect);
                        textStep.Append(TweenTextPosition(textRect, basePosition, halfStepDuration).SetEase(Ease.OutCubic));
                        textStep.Join(textRect.DOScale(Vector3.one, halfStepDuration).SetEase(Ease.OutBack));
                        textStep.Append(TweenTextPosition(textRect, basePosition - new Vector2(0f, textRollOffset), halfStepDuration).SetEase(Ease.InCubic));
                        textStep.Join(textRect.DOScale(Vector3.one * 0.85f, halfStepDuration).SetEase(Ease.InCubic));
                        nextTick = elapsed + textRollTickInterval;
                    },
                    duration,
                    duration)
                .SetEase(Ease.Linear)
                .OnComplete(() =>
                {
                    textRect.DOKill();
                    textRect.anchoredPosition = basePosition;
                    textRect.localScale = Vector3.one;
                });
        }

        private static Tween TweenTextPosition(RectTransform textRect, Vector2 target, float duration)
        {
            return DOTween.To(
                () => textRect.anchoredPosition,
                position => textRect.anchoredPosition = position,
                target,
                duration);
        }

        private void CompleteReelStop(int reelIndex, int finalValue)
        {
            TMP_Text reelText = reelIndex >= 0 && reelIndex < reelTexts.Length ? reelTexts[reelIndex] : null;
            if (reelText == null)
            {
                return;
            }

            reelText.text = finalValue.ToString();
            reelText.rectTransform.DOKill();
            if (reelIndex >= 0 && reelIndex < reelTextBasePositions.Length)
            {
                reelText.rectTransform.anchoredPosition = reelTextBasePositions[reelIndex];
            }

            reelText.rectTransform.localScale = Vector3.one;
            reelText.rectTransform.DOPunchScale(stopPunchScale, 0.24f, 7, 0.65f);
            OnReelStopped(reelIndex, finalValue);
        }

        private void OnReelStopped(int reelIndex, int value)
        {
            ResolveVisualReferences();
            if (reelIndex < 0 || reelIndex >= stoppedResults.Length)
            {
                return;
            }

            stoppedResults[reelIndex] = value;
            int matchCount = UITableSlotMultiplierRule2D.GetMatchCount(stoppedResults, UnsetResult);
            if (!UITableSlotMultiplierRule2D.ShouldEmitBubble(matchCount, lastAppliedMatchCount))
            {
                return;
            }

            lastAppliedMatchCount = matchCount;
            SpawnMultiplierBubble(
                UITableSlotMultiplierRule2D.FormatBubbleText(matchCount),
                matchCount >= 3 ? tripleMultiplierBubbleColor : duplicateMultiplierBubbleColor);
            ScheduleMultiplierApply(matchCount);
        }

        private void SpawnMultiplierBubble(string text, Color color)
        {
            UITextBubble2D bubblePrefab = textBubblePrefab;
            if (bubblePrefab == null)
            {
                return;
            }

            ResolveVisualReferences();
            Transform parent = cachedCanvas != null ? cachedCanvas.transform : transform;
            UITextBubble2D bubble = Instantiate(bubblePrefab, parent);
            if (bubble == null)
            {
                return;
            }

            bubble.name = bubblePrefab.name;
            bubble.transform.SetAsLastSibling();
            RectTransform anchor = rateItem != null ? rateItem : multiplierText != null ? multiplierText.rectTransform : numberPanel;
            float bubbleDuration = resultStepInterval + GetMultiplierBubbleLifeExtension();
            bubble.Play(anchor, text, cachedCanvas, cachedCamera, bubbleDuration, GetMultiplierBubbleOffset());
            TMP_Text label = bubble.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.color = color;
            }
        }

        private Vector2 GetMultiplierBubbleOffset()
        {
            float minHorizontal = Mathf.Min(Mathf.Abs(multiplierBubbleHorizontalRange.x), Mathf.Abs(multiplierBubbleHorizontalRange.y));
            float maxHorizontal = Mathf.Max(Mathf.Abs(multiplierBubbleHorizontalRange.x), Mathf.Abs(multiplierBubbleHorizontalRange.y));
            float x = UnityEngine.Random.Range(minHorizontal, maxHorizontal) * (UnityEngine.Random.value < 0.5f ? -1f : 1f);
            float y = UnityEngine.Random.Range(multiplierBubbleVerticalRange.x, multiplierBubbleVerticalRange.y);
            return new Vector2(x, y);
        }

        private void ApplyMultiplierFactor(int factor)
        {
            LastMultiplier = UITableSlotMultiplierRule2D.ApplyFactor(LastMultiplier, factor);
            RenderMultiplier();

            if (multiplierText != null)
            {
                multiplierText.rectTransform.DOKill();
                multiplierText.rectTransform.localScale = Vector3.one;
                multiplierText.rectTransform.DOPunchScale(multiplierPulseScale, 0.22f, 6, 0.5f);
            }

            if (rateItem != null)
            {
                rateItem.DOKill();
                rateItem.localScale = Vector3.one;
                rateItem.DOPunchScale(multiplierPulseScale, 0.22f, 6, 0.5f);
            }
        }

        private void RenderMultiplier()
        {
            if (multiplierText != null)
            {
                multiplierText.text = LastMultiplier.ToString();
            }
        }

        private void ScheduleMultiplierApply(int factor)
        {
            multiplierApplyTween?.Kill();
            float delay = tuningConfig != null ? Mathf.Max(0f, tuningConfig.multiplierApplyDelay) : 0.5f;
            multiplierApplyTween = DOVirtual.DelayedCall(delay, () =>
            {
                ApplyMultiplierFactor(factor);
                multiplierApplyTween = null;
            });
        }

        private float GetMultiplierBubbleLifeExtension()
        {
            return tuningConfig != null ? Mathf.Max(0f, tuningConfig.multiplierBubbleLifeExtension) : 0.3f;
        }

        private ReelTiming GetReelTiming(int reelIndex)
        {
            float resultTime = firstReelDuration + resultStepInterval * Mathf.Max(0, reelIndex);
            float pulseDuration = Mathf.Max(0.01f, resultTime);
            return new ReelTiming(resultTime, 0f, pulseDuration);
        }

        private void ResolveReferences()
        {
            ApplyTuningConfig();
            if (reelTexts == null || reelTexts.Length < 3)
            {
                TMP_Text[] texts = GetComponentsInChildren<TMP_Text>(true);
                Array.Resize(ref reelTexts, 3);
                for (int i = 0; i < 3 && i < texts.Length; i++)
                {
                    reelTexts[i] = texts[i];
                }
            }

            stepsText ??= FindDeepChild(transform, "StepsText")?.GetComponent<TMP_Text>();
            rateItem ??= FindDeepChild(transform, "RateItem") as RectTransform;
            multiplierText ??= rateItem != null ? FindDeepChild(rateItem, "NumberText")?.GetComponent<TMP_Text>() : null;
        }

        private void ResolveVisualReferences()
        {
            ApplyTuningConfig();
            ResolveReferences();

            if (numberPanel == null)
            {
                numberPanel = transform.Find("NumberPanel") as RectTransform;
            }

            if (rateItem == null)
            {
                rateItem = FindDeepChild(transform, "RateItem") as RectTransform;
            }

            if (reelsRoot == null)
            {
                reelsRoot = transform.Find("Reels") as RectTransform;
            }

            cachedCanvas = GetComponentInParent<Canvas>();
            cachedCamera = cachedCanvas != null && cachedCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? cachedCanvas.worldCamera
                : Camera.main;
        }

        private void ApplyTuningConfig()
        {
            if (tuningConfig == null)
            {
                return;
            }

            minValue = tuningConfig.minValue;
            maxValue = tuningConfig.maxValue;
            firstReelDuration = tuningConfig.firstReelDuration;
            resultStepInterval = tuningConfig.resultStepInterval;
            textRollTickInterval = tuningConfig.textRollTickInterval;
            textRollOffset = tuningConfig.textRollOffset;
            panelPopDuration = tuningConfig.panelPopDuration;
            reelCueIntervalRatio = tuningConfig.reelCueIntervalRatio;
            panelPopScale = tuningConfig.panelPopScale;
            reelCuePunchScale = tuningConfig.reelCuePunchScale;
            reelSwayRotation = tuningConfig.reelSwayRotation;
            multiplierPulseScale = tuningConfig.multiplierPulseScale;
            stopPunchScale = tuningConfig.stopPunchScale;
            multiplierBubbleHorizontalRange = tuningConfig.multiplierBubbleHorizontalRange;
            multiplierBubbleVerticalRange = tuningConfig.multiplierBubbleVerticalRange;
            duplicateMultiplierBubbleColor = tuningConfig.duplicateMultiplierBubbleColor;
            tripleMultiplierBubbleColor = tuningConfig.tripleMultiplierBubbleColor;
        }

        private void ResolveRange()
        {
            if (maxValue < minValue)
            {
                maxValue = minValue;
            }
        }

        private void KillTween()
        {
            rollSequence?.Kill();
            rollSequence = null;
            multiplierApplyTween?.Kill();
            multiplierApplyTween = null;
        }

        private RectTransform GetReelRoot(int reelIndex)
        {
            if (reelIndex < 0)
            {
                return null;
            }

            RectTransform root = null;
            if (reelsRoot != null && reelIndex < reelsRoot.childCount)
            {
                root = reelsRoot.GetChild(reelIndex) as RectTransform;
            }

            if (root == null && reelIndex < reelTexts.Length && reelTexts[reelIndex] != null)
            {
                root = reelTexts[reelIndex].transform.parent as RectTransform;
            }

            return root;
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
                Transform child = root.GetChild(i);
                Transform found = FindDeepChild(child, targetName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private readonly struct ReelTiming
        {
            public ReelTiming(float resultTime, float reelPulseStartTime, float reelPulseDuration)
            {
                ResultTime = resultTime;
                ReelPulseStartTime = reelPulseStartTime;
                ReelPulseDuration = reelPulseDuration;
            }

            public float ResultTime { get; }
            public float ReelPulseStartTime { get; }
            public float ReelPulseDuration { get; }
        }
    }
}
