using System.Collections.Generic;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    internal static class UITableSlotMultiplierRule2D
    {
        public static int GetMatchCount(IReadOnlyList<int> values, int unsetValue = -1)
        {
            if (values == null || values.Count < 2)
            {
                return 1;
            }

            int best = 1;
            for (int i = 0; i < values.Count; i++)
            {
                if (values[i] == unsetValue)
                {
                    continue;
                }

                int matches = 0;
                for (int j = 0; j < values.Count; j++)
                {
                    if (values[j] == values[i])
                    {
                        matches++;
                    }
                }

                best = Mathf.Max(best, matches);
            }

            return best;
        }

        public static int ApplyFactor(int currentMultiplier, int factor)
        {
            return Mathf.Max(1, currentMultiplier) * Mathf.Max(1, factor);
        }

        public static bool ShouldEmitBubble(int matchCount, int lastAppliedMatchCount)
        {
            return matchCount > lastAppliedMatchCount && matchCount >= 2;
        }

        public static string FormatBubbleText(int factor)
        {
            return $"×{Mathf.Max(1, factor)}";
        }
    }
}
