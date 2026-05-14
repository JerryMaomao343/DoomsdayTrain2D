using System;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UITableSlotEngineView2D : MonoBehaviour
    {
        [SerializeField] private TMP_Text[] reelTexts = Array.Empty<TMP_Text>();
        [SerializeField] private TMP_Text stepsText;
        [SerializeField] private TMP_Text multiplierText;
        [SerializeField, Min(1)] private int minValue = 1;
        [SerializeField, Min(1)] private int maxValue = 5;
        [SerializeField, Min(0.01f)] private float firstReelDuration = 0.48f;
        [SerializeField, Min(0.01f)] private float reelStopGap = 0.28f;
        [SerializeField, Min(0.01f)] private float tickInterval = 0.055f;
        [SerializeField] private Vector3 stopPunchScale = new(0.12f, 0.12f, 0f);

        private readonly int[] lastResults = { 1, 1, 1 };
        private Sequence rollSequence;

        public bool IsRolling { get; private set; }
        public int LastSteps { get; private set; } = 3;
        public int LastMultiplier { get; private set; } = 1;

        private void Awake()
        {
            ResolveReferences();
            RenderResults(lastResults);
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

            ResolveReferences();
            ResolveRange();
            KillTween();

            IsRolling = true;
            rollSequence = DOTween.Sequence();
            for (int i = 0; i < 3; i++)
            {
                int reelIndex = i;
                int finalValue = Mathf.Clamp(results[i], minValue, maxValue);
                float duration = firstReelDuration + reelStopGap * reelIndex;
                rollSequence.Join(CreateReelTween(reelIndex, finalValue, duration));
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

            return rollSequence;
        }

        private Tween CreateReelTween(int reelIndex, int finalValue, float duration)
        {
            TMP_Text reelText = reelIndex >= 0 && reelIndex < reelTexts.Length ? reelTexts[reelIndex] : null;
            float nextTick = 0f;
            int lastRandomValue = -1;

            Tween tween = DOTween
                .To(
                    () => 0f,
                    elapsed =>
                    {
                        if (reelText == null || elapsed < nextTick)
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
                        nextTick = elapsed + tickInterval;
                    },
                    duration,
                    duration)
                .SetEase(Ease.Linear)
                .OnComplete(() =>
                {
                    if (reelText == null)
                    {
                        return;
                    }

                    reelText.text = finalValue.ToString();
                    reelText.rectTransform.DOPunchScale(stopPunchScale, 0.16f, 5, 0.45f);
                });

            return tween;
        }

        private void RenderResults(int[] results)
        {
            ResolveReferences();
            LastSteps = 0;
            for (int i = 0; i < 3; i++)
            {
                int value = i < results.Length ? results[i] : 1;
                LastSteps += value;
                if (i < reelTexts.Length && reelTexts[i] != null)
                {
                    reelTexts[i].text = value.ToString();
                }
            }

            LastMultiplier = CalculateMultiplier(results);
            if (stepsText != null)
            {
                stepsText.text = LastSteps.ToString();
            }

            if (multiplierText != null)
            {
                multiplierText.text = $"x{LastMultiplier}";
            }
        }

        private static int CalculateMultiplier(int[] results)
        {
            if (results == null || results.Length < 3)
            {
                return 1;
            }

            if (results[0] == results[1] && results[1] == results[2])
            {
                return 6;
            }

            if (results[0] == results[1] || results[0] == results[2] || results[1] == results[2])
            {
                return 2;
            }

            return 1;
        }

        private void ResolveReferences()
        {
            if (reelTexts == null || reelTexts.Length < 3)
            {
                TMP_Text[] texts = GetComponentsInChildren<TMP_Text>(true);
                Array.Resize(ref reelTexts, 3);
                for (int i = 0; i < 3 && i < texts.Length; i++)
                {
                    reelTexts[i] = texts[i];
                }
            }

            stepsText ??= transform.Find("StepsText")?.GetComponent<TMP_Text>();
            multiplierText ??= transform.Find("MultiplierText")?.GetComponent<TMP_Text>();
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
        }
    }
}
