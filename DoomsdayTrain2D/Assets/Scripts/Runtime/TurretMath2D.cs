using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    public static class TurretMath2D
    {
        public static int GetNextDirectionIndex(int current, int target, int directionCount)
        {
            directionCount = Mathf.Max(1, directionCount);
            int clockwiseDistance = (target - current + directionCount) % directionCount;
            int counterClockwiseDistance = (current - target + directionCount) % directionCount;
            return clockwiseDistance <= counterClockwiseDistance
                ? (current + 1) % directionCount
                : (current - 1 + directionCount) % directionCount;
        }

        public static int GetTurnStepDistance(int current, int target, int directionCount)
        {
            directionCount = Mathf.Max(1, directionCount);
            int clockwiseDistance = (target - current + directionCount) % directionCount;
            int counterClockwiseDistance = (current - target + directionCount) % directionCount;
            return Mathf.Min(clockwiseDistance, counterClockwiseDistance);
        }

        public static float CalculateInterceptTime(Vector2 origin, Vector2 targetPosition, Vector2 targetVelocity, float projectileSpeed, float maxLeadTime)
        {
            Vector2 toTarget = targetPosition - origin;
            float maxTime = Mathf.Max(0f, maxLeadTime);
            if (projectileSpeed <= 0.001f || maxTime <= 0f)
            {
                return 0f;
            }

            float a = Vector2.Dot(targetVelocity, targetVelocity) - projectileSpeed * projectileSpeed;
            float b = 2f * Vector2.Dot(toTarget, targetVelocity);
            float c = Vector2.Dot(toTarget, toTarget);

            if (Mathf.Abs(a) < 0.0001f)
            {
                if (Mathf.Abs(b) < 0.0001f)
                {
                    return Mathf.Min(Mathf.Sqrt(c) / projectileSpeed, maxTime);
                }

                float linearTime = -c / b;
                return Mathf.Clamp(linearTime > 0f ? linearTime : Mathf.Sqrt(c) / projectileSpeed, 0f, maxTime);
            }

            float discriminant = b * b - 4f * a * c;
            if (discriminant < 0f)
            {
                return Mathf.Min(Mathf.Sqrt(c) / projectileSpeed, maxTime);
            }

            float sqrt = Mathf.Sqrt(discriminant);
            float t1 = (-b - sqrt) / (2f * a);
            float t2 = (-b + sqrt) / (2f * a);
            float interceptTime = float.PositiveInfinity;
            if (t1 > 0f)
            {
                interceptTime = t1;
            }

            if (t2 > 0f && t2 < interceptTime)
            {
                interceptTime = t2;
            }

            if (float.IsInfinity(interceptTime))
            {
                interceptTime = Mathf.Sqrt(c) / projectileSpeed;
            }

            return Mathf.Clamp(interceptTime, 0f, maxTime);
        }
    }
}
