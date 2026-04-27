using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class ZombieClimbPointRegistry : MonoBehaviour
{
    private readonly List<Transform> climbPoints = new List<Transform>();
    private readonly Dictionary<Transform, ZombieMaleClimbController> reservations = new Dictionary<Transform, ZombieMaleClimbController>();

    public int ReservedCount
    {
        get
        {
            PruneInvalidReservations();
            return reservations.Count;
        }
    }

    void Awake()
    {
        RefreshPoints();
    }

    public void RefreshPoints()
    {
        PruneInvalidReservations();

        Dictionary<Transform, ZombieMaleClimbController> existingReservations = new Dictionary<Transform, ZombieMaleClimbController>(reservations);
        climbPoints.Clear();

        TrainController trainController = TrainController.Instance;
        if (trainController == null)
            return;

        Transform trainRoot = trainController.transform.Find("TrainV2");
        if (trainRoot == null)
            trainRoot = FindChildRecursive(trainController.transform, "TrainV2");

        if (trainRoot == null)
        {
            Debug.LogWarning("ZombieClimbPointRegistry could not find TrainV2 under TrainController.", this);
            return;
        }

        CollectClimbPoints(trainRoot);

        reservations.Clear();
        foreach (KeyValuePair<Transform, ZombieMaleClimbController> pair in existingReservations)
        {
            if (pair.Key == null || pair.Value == null)
                continue;

            if (!climbPoints.Contains(pair.Key))
                continue;

            reservations[pair.Key] = pair.Value;
        }
    }

    public bool TryReserveNearest(Vector3 from, ZombieMaleClimbController zombie, out Transform climbPoint)
    {
        climbPoint = null;
        if (zombie == null)
            return false;

        if (climbPoints.Count == 0)
            RefreshPoints();

        PruneInvalidReservations();

        float bestDistance = float.PositiveInfinity;
        Transform bestPoint = null;

        for (int i = 0; i < climbPoints.Count; i++)
        {
            Transform point = climbPoints[i];
            if (point == null || reservations.ContainsKey(point))
                continue;

            Vector3 offset = point.position - from;
            offset.y = 0f;
            float sqrDistance = offset.sqrMagnitude;
            if (sqrDistance >= bestDistance)
                continue;

            bestDistance = sqrDistance;
            bestPoint = point;
        }

        if (bestPoint == null)
            return false;

        reservations[bestPoint] = zombie;
        climbPoint = bestPoint;
        return true;
    }

    public void Release(Transform climbPoint)
    {
        if (climbPoint == null)
            return;

        reservations.Remove(climbPoint);
    }

    public bool IsReservedBy(Transform climbPoint, ZombieMaleClimbController zombie)
    {
        if (climbPoint == null || zombie == null)
            return false;

        return reservations.TryGetValue(climbPoint, out ZombieMaleClimbController owner) && owner == zombie;
    }

    void CollectClimbPoints(Transform root)
    {
        if (root == null)
            return;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name.StartsWith("ClimbPoint"))
                climbPoints.Add(child);

            CollectClimbPoints(child);
        }
    }

    void PruneInvalidReservations()
    {
        if (reservations.Count == 0)
            return;

        List<Transform> toRemove = null;
        foreach (KeyValuePair<Transform, ZombieMaleClimbController> pair in reservations)
        {
            bool invalidPoint = pair.Key == null;
            bool invalidZombie = pair.Value == null || !pair.Value.gameObject.activeInHierarchy;
            if (!invalidPoint && !invalidZombie)
                continue;

            if (toRemove == null)
                toRemove = new List<Transform>();

            toRemove.Add(pair.Key);
        }

        if (toRemove == null)
            return;

        for (int i = 0; i < toRemove.Count; i++)
            reservations.Remove(toRemove[i]);
    }

    static Transform FindChildRecursive(Transform root, string childName)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == childName)
                return child;

            Transform nested = FindChildRecursive(child, childName);
            if (nested != null)
                return nested;
        }

        return null;
    }
}
