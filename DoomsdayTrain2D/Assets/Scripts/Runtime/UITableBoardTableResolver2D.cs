using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    internal static class UITableBoardTableResolver2D
    {
        private const string DefaultCellPropertyTablePath = "Tables/CellTypes.csv";
        private const string DefaultMapTablePath = "Tables/Levels/Level001Cells.csv";

        internal readonly struct ResolvedTable
        {
            public ResolvedTable(
                MapCellPropertyTable propertyTable,
                MapCellTable mergedTable,
                List<MapCellDefinition> resolvedCells,
                int gridItemCount,
                bool hasExplicitCellIds)
            {
                PropertyTable = propertyTable;
                MergedTable = mergedTable;
                ResolvedCells = resolvedCells;
                GridItemCount = gridItemCount;
                HasExplicitCellIds = hasExplicitCellIds;
            }

            public MapCellPropertyTable PropertyTable { get; }
            public MapCellTable MergedTable { get; }
            public List<MapCellDefinition> ResolvedCells { get; }
            public int GridItemCount { get; }
            public bool HasExplicitCellIds { get; }

            public bool HasData => MergedTable != null && MergedTable.Definitions.Count > 0;
        }

        public static ResolvedTable Resolve(string propertyTablePath, string[] mapTablePaths, int fallbackGridItemCount, bool shufflePool)
        {
            MapCellPropertyTable propertyTable = LoadCellPropertyTable(propertyTablePath);
            MapCellTable merged = LoadMergedCellTable(mapTablePaths);
            int resolvedCount = ResolveGridItemCount(fallbackGridItemCount, mapTablePaths);
            bool hasExplicitCellIds = merged.HasExplicitCellIds();
            List<MapCellDefinition> resolvedCells = merged.ResolveCells(propertyTable, resolvedCount);

            if (shufflePool && !hasExplicitCellIds && resolvedCells.Count > 1)
            {
                ShuffleInPlace(resolvedCells);
            }

            return new ResolvedTable(propertyTable, merged, resolvedCells, resolvedCount, hasExplicitCellIds);
        }

        public static MapCellPropertyTable LoadCellPropertyTable(string propertyTablePath)
        {
            string path = string.IsNullOrWhiteSpace(propertyTablePath) ? DefaultCellPropertyTablePath : propertyTablePath;
            return MapCellPropertyTable.LoadFromStreamingAssets(path);
        }

        public static MapCellTable LoadMergedCellTable(string[] mapTablePaths)
        {
            MapCellTable merged = new();
            string[] paths = NormalizePaths(mapTablePaths);
            for (int i = 0; i < paths.Length; i++)
            {
                string path = paths[i];
                if (string.IsNullOrWhiteSpace(path))
                {
                    continue;
                }

                MapCellTable table = MapCellTable.LoadFromStreamingAssets(path);
                merged.MergeFrom(table);
            }

            return merged;
        }

        public static string[] NormalizePaths(string[] mapTablePaths)
        {
            if (mapTablePaths == null || mapTablePaths.Length == 0)
            {
                return new[] { DefaultMapTablePath };
            }

            List<string> paths = new(mapTablePaths.Length);
            for (int i = 0; i < mapTablePaths.Length; i++)
            {
                string path = mapTablePaths[i];
                if (string.IsNullOrWhiteSpace(path))
                {
                    continue;
                }

                paths.Add(path.Trim());
            }

            return paths.Count > 0 ? paths.ToArray() : new[] { DefaultMapTablePath };
        }

        public static int ResolveGridItemCount(int fallbackGridItemCount, string[] mapTablePaths)
        {
            int resolvedCount = Mathf.Max(8, fallbackGridItemCount);
            string[] paths = NormalizePaths(mapTablePaths);
            for (int i = 0; i < paths.Length; i++)
            {
                string path = paths[i];
                if (string.IsNullOrWhiteSpace(path))
                {
                    continue;
                }

                MapCellTable table = MapCellTable.LoadFromStreamingAssets(path);
                resolvedCount = Mathf.Max(resolvedCount, table.GetRequiredCellCount());
            }

            return resolvedCount;
        }

        private static void ShuffleInPlace<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
