using System.Collections.Generic;
using System.Collections.Generic;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    internal static class UITableBoardLayout2D
    {
        internal readonly struct Bounds2D
        {
            public Bounds2D(Vector2 min, Vector2 max)
            {
                Min = min;
                Max = max;
            }

            public Vector2 Min { get; }
            public Vector2 Max { get; }
            public Vector2 Size => Max - Min;
        }

        public static List<Vector2> BuildHorizontalLinePositions(int targetCount, Vector2 itemSize, Vector2 itemGap, float itemScale)
        {
            targetCount = Mathf.Max(0, targetCount);
            List<Vector2> positions = new(targetCount);
            if (targetCount == 0)
            {
                return positions;
            }

            Vector2 scaledSize = itemSize * Mathf.Max(0.1f, itemScale);
            float horizontalSpan = scaledSize.x + itemGap.x;
            float startX = (targetCount - 1) * horizontalSpan * 0.5f;

            for (int index = 0; index < targetCount; index++)
            {
                positions.Add(new Vector2(startX - index * horizontalSpan, 0f));
            }

            return positions;
        }

        public static List<Vector2> BuildLoopPositions(int targetCount, Vector2 itemSize, Vector2 itemGap, float itemScale)
        {
            return BuildHorizontalLinePositions(targetCount, itemSize, itemGap, itemScale);
        }

        public static Bounds2D CalculateBounds(IReadOnlyList<Vector2> positions)
        {
            if (positions == null || positions.Count == 0)
            {
                return new Bounds2D(Vector2.zero, Vector2.zero);
            }

            Vector2 min = positions[0];
            Vector2 max = positions[0];
            for (int i = 1; i < positions.Count; i++)
            {
                min = Vector2.Min(min, positions[i]);
                max = Vector2.Max(max, positions[i]);
            }

            return new Bounds2D(min, max);
        }

        private static List<Vector2> CenterPositions(List<Vector2> positions)
        {
            if (positions.Count == 0)
            {
                return positions;
            }

            Bounds2D bounds = CalculateBounds(positions);
            Vector2 center = (bounds.Min + bounds.Max) * 0.5f;
            for (int i = 0; i < positions.Count; i++)
            {
                positions[i] -= center;
            }

            return positions;
        }
    }
}
