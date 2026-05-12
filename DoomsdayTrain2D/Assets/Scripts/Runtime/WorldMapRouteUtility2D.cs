using System.Collections.Generic;

namespace DoomsdayTrain2D.Runtime
{
    public interface IWorldMapConnection2D
    {
        WorldMapLocationNode2D GetOther(WorldMapLocationNode2D node);
    }

    public static class WorldMapRouteUtility2D
    {
        public static List<WorldMapLocationNode2D> FindUnlockedRoute<TConnection>(
            WorldMapLocationNode2D start,
            WorldMapLocationNode2D target,
            IReadOnlyList<TConnection> connections,
            ISet<WorldMapLocationNode2D> unlockedLocations)
            where TConnection : IWorldMapConnection2D
        {
            if (start == null || target == null || connections == null || unlockedLocations == null)
            {
                return null;
            }

            Queue<WorldMapLocationNode2D> queue = new();
            Dictionary<WorldMapLocationNode2D, WorldMapLocationNode2D> previous = new();
            HashSet<WorldMapLocationNode2D> visited = new();
            queue.Enqueue(start);
            visited.Add(start);

            while (queue.Count > 0)
            {
                WorldMapLocationNode2D current = queue.Dequeue();
                if (current == target)
                {
                    break;
                }

                for (int i = 0; i < connections.Count; i++)
                {
                    WorldMapLocationNode2D adjacent = connections[i].GetOther(current);
                    if (adjacent == null || visited.Contains(adjacent) || !unlockedLocations.Contains(adjacent))
                    {
                        continue;
                    }

                    visited.Add(adjacent);
                    previous[adjacent] = current;
                    queue.Enqueue(adjacent);
                }
            }

            if (!visited.Contains(target))
            {
                return null;
            }

            List<WorldMapLocationNode2D> route = new();
            WorldMapLocationNode2D step = target;
            route.Add(step);
            while (step != start)
            {
                if (!previous.TryGetValue(step, out step))
                {
                    return null;
                }

                route.Add(step);
            }

            route.Reverse();
            return route;
        }
    }
}
