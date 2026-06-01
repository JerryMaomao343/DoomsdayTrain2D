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
        private static UITableSlotEngineView2D instance;
        private static int currentRewardMultiplier = 1;

        [Header("Tuning")]
        [SerializeField] private UITableTuningConfig2D tuningConfig;

        [SerializeField] private TMP_Text[] reelTexts = Array.Empty<TMP_Text>();
        [SerializeField] private TMP_Text stepsText;
        [SerializeField] private TMP_Text multiplierText;
        [SerializeField] private RectTransform numberPanel;
        [SerializeField] private RectTransform rateItem;
        [SerializeField] private UIRatePointerGauge2D ratePointerGauge;
        [SerializeField] private RectTransform reelsRoot;
        [SerializeField] private UITextBubble2D textBubblePrefab;
        [SerializeField, Min(0)] private int minValue = 0;
        [SerializeField, Min(0)] private int maxValue = 3;
        [Header("Debug")]
        [SerializeField] private bool debugForceFirstTwoRolls = true;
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
        private readonly UIBloom2D[] reelBlooms = new UIBloom2D[3];
        private bool reelBloomsResolved;
        private Sequence rollSequence;
        private Tween multiplierApplyTween;
        private Canvas cachedCanvas;
        private Camera cachedCamera;
        private int debugForcedRollCount;

        public static UITableSlotEngineView2D ExistingInstance => instance;
        public static int CurrentRewardMultiplier => Mathf.Max(1, currentRewardMultiplier);
        public bool IsRolling { get; private set; }
        public int LastSteps { get; private set; }
        public int LastMultiplier { get; private set; } = 1;
        public UITextBubble2D TextBubblePrefab => textBubblePrefab;
        private int lastAppliedMatchCount = 1;

        public void SetTuningConfig(UITableTuningConfig2D config)
        {
            tuningConfig = config;
            ApplyTuningConfig();
        }

        private void Awake()
        {
            instance = this;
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
            ResetReelBlooms();
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }

            KillTween();
        }

        public int[] CreateRollResults()
        {
            ApplyTuningConfig();
            ResolveRange();

            if (TryCreateDebugRollResults(out int[] debugResults))
            {
                return debugResults;
            }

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
            RuntimeAudioSystem2D.PlayTableReel();
            stoppedResults[0] = stoppedResults[1] = stoppedResults[2] = UnsetResult;
            lastAppliedMatchCount = 1;
            LastMultiplier = 1;
            RenderMultiplier();
            ratePointerGauge?.ResetGauge(false);
            ratePointerGauge?.StartRollingShake();
            ResetReelBlooms();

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
                ratePointerGauge?.StartIdleShake();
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
            RuntimeAudioSystem2D.PlayTableNumberConfirm();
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
            UpdateReelMatchBlooms();
            int matchCount = UITableSlotMultiplierRule2D.GetMatchCount(stoppedResults, UnsetResult);
            if (!UITableSlotMultiplierRule2D.ShouldEmitBubble(matchCount, lastAppliedMatchCount))
            {
                return;
            }

            lastAppliedMatchCount = matchCount;
            RuntimeAudioSystem2D.PlayTableSameNumberConfirm();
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
            UITextBubble2D bubble = RuntimeObjectPool2D.SpawnUI(bubblePrefab, parent);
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
            RuntimeAudioSystem2D.PlayTableMultiplierPop();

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

            ratePointerGauge?.MoveToMultiplier(LastMultiplier);
        }

        private void RenderMultiplier()
        {
            currentRewardMultiplier = Mathf.Max(1, LastMultiplier);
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
            ResolveRatePointerGauge(allowRuntimeCreate: Application.isPlaying);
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

            if (ratePointerGauge == null && rateItem != null)
            {
                ResolveRatePointerGauge(allowRuntimeCreate: Application.isPlaying);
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

        private bool TryCreateDebugRollResults(out int[] results)
        {
            results = null;
            if (!debugForceFirstTwoRolls)
            {
                return false;
            }

            int targetSum = debugForcedRollCount switch
            {
                0 => 1,
                1 => 3,
                _ => -1
            };

            if (targetSum < 0 || !TryBuildRollWithSum(targetSum, 3, out results))
            {
                return false;
            }

            debugForcedRollCount++;
            return true;
        }

        private bool TryBuildRollWithSum(int targetSum, int reelCount, out int[] results)
        {
            results = null;
            int safeReelCount = Mathf.Max(1, reelCount);
            int minimumSum = minValue * safeReelCount;
            int maximumSum = maxValue * safeReelCount;
            if (targetSum < minimumSum || targetSum > maximumSum)
            {
                return false;
            }

            results = new int[safeReelCount];
            for (int i = 0; i < safeReelCount; i++)
            {
                results[i] = minValue;
            }

            int remaining = targetSum - minimumSum;
            for (int i = 0; i < safeReelCount && remaining > 0; i++)
            {
                int capacity = maxValue - results[i];
                if (capacity <= 0)
                {
                    continue;
                }

                int applied = Mathf.Min(capacity, remaining);
                results[i] += applied;
                remaining -= applied;
            }

            return remaining == 0;
        }

        private void ResolveRatePointerGauge(bool allowRuntimeCreate)
        {
            if (ratePointerGauge != null || rateItem == null)
            {
                return;
            }

            Transform pointerItem = FindDeepChild(rateItem, "PointerItem");
            ratePointerGauge = pointerItem != null ? pointerItem.GetComponent<UIRatePointerGauge2D>() : null;
            ratePointerGauge ??= rateItem.GetComponentInChildren<UIRatePointerGauge2D>(true);

            if (ratePointerGauge == null && allowRuntimeCreate && pointerItem != null)
            {
                ratePointerGauge = pointerItem.gameObject.AddComponent<UIRatePointerGauge2D>();
            }
        }

        private void KillTween()
        {
            rollSequence?.Kill();
            rollSequence = null;
            multiplierApplyTween?.Kill();
            multiplierApplyTween = null;
            ratePointerGauge?.StopShake();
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

        private void ResolveReelBlooms()
        {
            if (reelBloomsResolved) return;
            for (int i = 0; i < reelBlooms.Length; i++)
            {
                RectTransform reelRoot = GetReelRoot(i);
                reelBlooms[i] = reelRoot != null ? reelRoot.GetComponentInChildren<UIBloom2D>(true) : null;
            }
            reelBloomsResolved = true;
        }

        private void ResetReelBlooms()
        {
            ResolveReelBlooms();
            for (int i = 0; i < reelBlooms.Length; i++)
            {
                if (reelBlooms[i] != null) reelBlooms[i].SetEmit(false);
            }
        }

        // Light up a reel iff its stopped value matches at least one *other* stopped reel.
        // Reels still spinning (UnsetResult) don't count as matches.
        private void UpdateReelMatchBlooms()
        {
            ResolveReelBlooms();
            for (int i = 0; i < stoppedResults.Length; i++)
            {
                UIBloom2D bloom = i < reelBlooms.Length ? reelBlooms[i] : null;
                if (bloom == null) continue;

                int value = stoppedResults[i];
                bool match = false;
                if (value != UnsetResult)
                {
                    for (int j = 0; j < stoppedResults.Length; j++)
                    {
                        if (j == i) continue;
                        if (stoppedResults[j] == value)
                        {
                            match = true;
                            break;
                        }
                    }
                }
                bloom.SetEmit(match);
            }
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
