using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    public static class TurretTargetUtility2D
    {
        public static float ResolvePriorityDistance(EnemyMover2D enemy, Vector2 turretPosition, Vector2 targetPoint)
        {
            if (enemy == null)
            {
                return Vector2.Distance(turretPosition, targetPoint);
            }

            float trainDistance = enemy.ThreatDistanceToTrain;
            return float.IsInfinity(trainDistance)
                ? Vector2.Distance(turretPosition, targetPoint)
                : trainDistance;
        }

        public static bool IsEliteTarget(EnemyMover2D enemy)
        {
            return enemy != null
                && (enemy.GetComponent<EnemyElite2D>() != null
                    || enemy.GetComponent<BoomerEnemy2D>() != null);
        }

        public static bool IsTrainThreat(EnemyMover2D enemy)
        {
            if (enemy == null)
            {
                return false;
            }

            EnemyRuntimeState2D runtimeState = EnemyRuntimeUtility2D.FindRuntimeState(enemy);
            if (runtimeState != null && runtimeState.IsThreateningTrain)
            {
                return true;
            }

            return enemy.TrainThreatState is { IsThreateningTrain: true };
        }
    }
}
