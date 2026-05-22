using System;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    public readonly struct UITableSlotOutcome2D
    {
        public UITableSlotOutcome2D(int[] values, int steps, int matchCount)
        {
            Values = values ?? Array.Empty<int>();
            Steps = steps;
            MatchCount = Mathf.Max(1, matchCount);
        }

        public int[] Values { get; }
        public int Steps { get; }
        public int MatchCount { get; }

        public static UITableSlotOutcome2D FromValues(int[] values, int minValue, int maxValue, int unsetValue = -1)
        {
            int[] normalized = values ?? Array.Empty<int>();
            int steps = 0;
            for (int i = 0; i < normalized.Length; i++)
            {
                steps += Mathf.Clamp(normalized[i], minValue, maxValue);
            }

            return new UITableSlotOutcome2D(normalized, steps, UITableSlotMultiplierRule2D.GetMatchCount(normalized, unsetValue));
        }

        public static UITableSlotOutcome2D Random(int minValue, int maxValue, int count, int unsetValue = -1)
        {
            int safeCount = Mathf.Max(0, count);
            int[] values = new int[safeCount];
            for (int i = 0; i < safeCount; i++)
            {
                values[i] = UnityEngine.Random.Range(minValue, maxValue + 1);
            }

            return FromValues(values, minValue, maxValue, unsetValue);
        }
    }
}
