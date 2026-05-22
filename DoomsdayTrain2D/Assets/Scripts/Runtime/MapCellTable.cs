using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    public sealed class MapCellDefinition
    {
        public int CellId = -1;
        public string Type;
        public string Kind;
        public string Name;
        public string IconName;
        public string[] FoilIds;
        public string GroundKey;
        public int Count;

        public string TypeKey => !string.IsNullOrWhiteSpace(Type) ? Type : Kind;
    }

    public sealed class MapCellPropertyDefinition
    {
        public string Type;
        public string Name;
        public string IconName;
        public string[] DefaultFoilIds;
        public string GroundKey;
    }

    public sealed class MapCellPropertyTable
    {
        private readonly Dictionary<string, MapCellPropertyDefinition> definitions = new(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyDictionary<string, MapCellPropertyDefinition> Definitions => definitions;

        public bool TryGet(string type, out MapCellPropertyDefinition definition)
        {
            if (string.IsNullOrWhiteSpace(type))
            {
                definition = null;
                return false;
            }

            return definitions.TryGetValue(type.Trim(), out definition);
        }

        public static MapCellPropertyTable Parse(string csv)
        {
            MapCellPropertyTable table = new();
            if (string.IsNullOrEmpty(csv)) return table;

            using StringReader reader = new(csv);
            string headerLine = MapCellCsv.ReadNextLine(reader);
            if (headerLine == null) return table;

            string[] header = MapCellCsv.SplitCsvRow(headerLine);
            int idxType = MapCellCsv.IndexOfAny(header, "type", "kind", "cellType");
            int idxName = MapCellCsv.IndexOf(header, "name");
            int idxIcon = MapCellCsv.IndexOfAny(header, "icon", "iconName");
            int idxGround = MapCellCsv.IndexOfAny(header, "ground", "groundKey", "groundPrefab", "groundChunk");
            int idxDefaultFoils = MapCellCsv.IndexOfAny(header, "defaultFoils", "foils");

            if (idxType < 0)
            {
                Debug.LogError("MapCellPropertyTable: header must contain 'type'.");
                return table;
            }

            string line;
            int lineNumber = 1;
            while ((line = MapCellCsv.ReadNextLine(reader)) != null)
            {
                lineNumber++;
                if (string.IsNullOrWhiteSpace(line)) continue;

                string[] row = MapCellCsv.SplitCsvRow(line);
                if (!MapCellCsv.TryGetField(row, idxType, out string typeRaw) || string.IsNullOrWhiteSpace(typeRaw))
                {
                    Debug.LogWarning($"MapCellPropertyTable: line {lineNumber} has empty type, skipped.");
                    continue;
                }

                MapCellPropertyDefinition def = new()
                {
                    Type = typeRaw.Trim(),
                    Name = MapCellCsv.TryGetField(row, idxName, out string nameRaw) ? nameRaw : string.Empty,
                    IconName = MapCellCsv.TryGetField(row, idxIcon, out string iconRaw) ? iconRaw : string.Empty,
                    GroundKey = MapCellCsv.TryGetField(row, idxGround, out string groundRaw) ? groundRaw : string.Empty,
                    DefaultFoilIds = MapCellCsv.ParseIds(MapCellCsv.TryGetField(row, idxDefaultFoils, out string foilsRaw) ? foilsRaw : string.Empty),
                };

                table.definitions[def.Type] = def;
            }

            return table;
        }

        public static MapCellPropertyTable LoadFromStreamingAssets(string relativePath)
        {
            byte[] bytes = MapCellCsv.LoadBytesFromStreamingAssets(relativePath, "MapCellPropertyTable");
            return bytes == null ? new MapCellPropertyTable() : Parse(MapCellCsv.DecodeBytes(bytes));
        }
    }

    public sealed class MapCellTable
    {
        private readonly List<MapCellDefinition> definitions = new();

        public IReadOnlyList<MapCellDefinition> Definitions => definitions;

        public int TotalCount
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < definitions.Count; i++) sum += Mathf.Max(0, definitions[i].Count);
                return sum;
            }
        }

        public bool HasExplicitCellIds()
        {
            for (int i = 0; i < definitions.Count; i++)
            {
                MapCellDefinition def = definitions[i];
                if (def != null && def.Count > 0 && def.CellId >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        public int GetRequiredCellCount()
        {
            int highestExplicitCellId = -1;
            for (int i = 0; i < definitions.Count; i++)
            {
                MapCellDefinition def = definitions[i];
                if (def == null)
                {
                    continue;
                }

                if (def.CellId >= 0)
                {
                    highestExplicitCellId = Mathf.Max(highestExplicitCellId, def.CellId);
                }
            }

            if (highestExplicitCellId >= 0)
            {
                return highestExplicitCellId + 1;
            }

            return ExpandToPool().Count;
        }

        public List<MapCellDefinition> ExpandToPool()
        {
            List<MapCellDefinition> pool = new(TotalCount);
            for (int i = 0; i < definitions.Count; i++)
            {
                MapCellDefinition def = definitions[i];
                int count = Mathf.Max(0, def.Count);
                for (int n = 0; n < count; n++) pool.Add(def);
            }
            return pool;
        }

        public List<MapCellDefinition> ResolveCells(MapCellPropertyTable propertyTable, int targetCount, bool fillMissingWithSequence = true)
        {
            return ResolveCells(propertyTable, ExpandToPool(), targetCount, fillMissingWithSequence);
        }

        public List<MapCellDefinition> ResolveCells(MapCellPropertyTable propertyTable, IReadOnlyList<MapCellDefinition> pool, int targetCount, bool fillMissingWithSequence = true)
        {
            pool ??= Array.Empty<MapCellDefinition>();
            List<MapCellDefinition> resolved = new(Mathf.Max(0, targetCount));

            if (targetCount <= 0)
            {
                return resolved;
            }

            bool hasExplicitCellIds = false;
            for (int i = 0; i < pool.Count; i++)
            {
                MapCellDefinition def = pool[i];
                if (def != null && def.CellId >= 0)
                {
                    hasExplicitCellIds = true;
                    break;
                }
            }

            if (!hasExplicitCellIds)
            {
                int count = targetCount > 0 ? Mathf.Min(pool.Count, targetCount) : pool.Count;
                if (pool.Count > targetCount)
                {
                    Debug.LogWarning($"MapCellTable: {pool.Count} pooled cells exceed target count {targetCount}, extra entries skipped.");
                }

                for (int i = 0; i < count; i++)
                {
                    resolved.Add(ResolveCell(pool[i], propertyTable));
                }
                return resolved;
            }

            for (int i = 0; i < targetCount; i++) resolved.Add(null);
            for (int i = 0; i < pool.Count; i++)
            {
                MapCellDefinition def = pool[i];
                if (def == null)
                {
                    continue;
                }

                if (def.CellId < 0 || def.CellId >= targetCount)
                {
                    Debug.LogWarning($"MapCellTable: cellId {def.CellId} is outside board range 0..{targetCount - 1}, skipped.");
                    continue;
                }

                if (resolved[def.CellId] != null)
                {
                    Debug.LogWarning($"MapCellTable: duplicate cellId {def.CellId} found, later definition overrides earlier one.");
                }

                resolved[def.CellId] = ResolveCell(def, propertyTable);
            }

            if (!fillMissingWithSequence) return resolved;

            int fallbackIndex = 0;
            for (int i = 0; i < resolved.Count; i++)
            {
                if (resolved[i] != null) continue;
                while (fallbackIndex < pool.Count && pool[fallbackIndex].CellId >= 0) fallbackIndex++;
                if (fallbackIndex >= pool.Count) continue;
                resolved[i] = ResolveCell(pool[fallbackIndex], propertyTable);
                fallbackIndex++;
            }

            return resolved;
        }

        public void MergeFrom(MapCellTable other)
        {
            if (other == null) return;
            for (int i = 0; i < other.definitions.Count; i++)
            {
                definitions.Add(other.definitions[i]);
            }
        }

        public static MapCellTable Parse(string csv)
        {
            MapCellTable table = new();
            if (string.IsNullOrEmpty(csv)) return table;

            using StringReader reader = new(csv);
            string headerLine = ReadNextLine(reader);
            if (headerLine == null) return table;

            string[] header = SplitCsvRow(headerLine);
            int idxCellId = MapCellCsv.IndexOfAny(header, "cellId", "index", "order");
            int idxType = MapCellCsv.IndexOfAny(header, "type", "cellType");
            int idxKind = IndexOf(header, "kind");
            int idxName = IndexOf(header, "name");
            int idxIcon = MapCellCsv.IndexOfAny(header, "icon", "iconName");
            int idxGround = MapCellCsv.IndexOfAny(header, "ground", "groundKey", "groundPrefab", "groundChunk");
            int idxFoils = MapCellCsv.IndexOfAny(header, "foils", "defaultFoils");
            int idxCount = IndexOf(header, "count");

            if (idxKind < 0 && idxType < 0 && idxName < 0)
            {
                Debug.LogError("MapCellTable: header must contain at least 'type', 'kind', or 'name'.");
                return table;
            }

            string line;
            int lineNumber = 1;
            while ((line = ReadNextLine(reader)) != null)
            {
                lineNumber++;
                if (string.IsNullOrWhiteSpace(line)) continue;

                string[] row = SplitCsvRow(line);
                MapCellDefinition def = new()
                {
                    CellId = -1,
                    Type = TryGetField(row, idxType, out string typeRaw) ? typeRaw : string.Empty,
                    Kind = TryGetField(row, idxKind, out string kindRaw) ? kindRaw : string.Empty,
                    Name = TryGetField(row, idxName, out string nameRaw) ? nameRaw : string.Empty,
                    IconName = TryGetField(row, idxIcon, out string iconRaw) ? iconRaw : string.Empty,
                    GroundKey = TryGetField(row, idxGround, out string groundRaw) ? groundRaw : string.Empty,
                    FoilIds = MapCellCsv.ParseIds(TryGetField(row, idxFoils, out string foilsRaw) ? foilsRaw : string.Empty),
                    Count = 1,
                };

                if (TryGetField(row, idxCellId, out string cellIdRaw) && !string.IsNullOrWhiteSpace(cellIdRaw))
                {
                    if (!int.TryParse(cellIdRaw, out int cellId))
                    {
                        Debug.LogWarning($"MapCellTable: line {lineNumber} has non-integer cellId '{cellIdRaw}', treating as sequence row.");
                        cellId = -1;
                    }
                    def.CellId = cellId;
                }

                if (TryGetField(row, idxCount, out string countRaw) && !string.IsNullOrWhiteSpace(countRaw))
                {
                    if (!int.TryParse(countRaw, out int count))
                    {
                        Debug.LogWarning($"MapCellTable: line {lineNumber} has non-integer count '{countRaw}', defaulting to 1.");
                        count = 1;
                    }
                    def.Count = Mathf.Max(0, count);
                }

                if (def.Count == 0) continue;
                table.definitions.Add(def);
            }

            return table;
        }

        public static MapCellTable LoadFromStreamingAssets(string relativePath)
        {
            byte[] bytes = MapCellCsv.LoadBytesFromStreamingAssets(relativePath, "MapCellTable");
            return bytes == null ? new MapCellTable() : Parse(MapCellCsv.DecodeBytes(bytes));
        }

        public static MapCellTable LoadFromResources(string resourcePath)
        {
            TextAsset asset = Resources.Load<TextAsset>(resourcePath);
            if (asset == null)
            {
                Debug.LogError($"MapCellTable: Resources.Load failed at '{resourcePath}'.");
                return new MapCellTable();
            }
            byte[] bytes = asset.bytes;
            return Parse(bytes != null && bytes.Length > 0 ? MapCellCsv.DecodeBytes(bytes) : asset.text);
        }

        private static MapCellDefinition ResolveCell(MapCellDefinition source, MapCellPropertyTable propertyTable)
        {
            if (source == null) return null;

            MapCellDefinition resolved = new()
            {
                CellId = source.CellId,
                Type = source.Type,
                Kind = source.Kind,
                Name = source.Name,
                IconName = source.IconName,
                FoilIds = source.FoilIds ?? Array.Empty<string>(),
                GroundKey = source.GroundKey,
                Count = 1,
            };

            string typeKey = resolved.TypeKey;
            if (propertyTable != null && propertyTable.TryGet(typeKey, out MapCellPropertyDefinition property))
            {
                if (string.IsNullOrWhiteSpace(resolved.Type)) resolved.Type = property.Type;
                if (string.IsNullOrWhiteSpace(resolved.Kind)) resolved.Kind = property.Type;
                if (string.IsNullOrWhiteSpace(resolved.Name)) resolved.Name = property.Name;
                if (string.IsNullOrWhiteSpace(resolved.IconName)) resolved.IconName = property.IconName;
                if (string.IsNullOrWhiteSpace(resolved.GroundKey)) resolved.GroundKey = property.GroundKey;
                if ((resolved.FoilIds == null || resolved.FoilIds.Length == 0) && property.DefaultFoilIds != null)
                {
                    resolved.FoilIds = property.DefaultFoilIds;
                }
            }
            else if (!string.IsNullOrWhiteSpace(typeKey))
            {
                Debug.LogWarning($"MapCellTable: no cell property found for type '{typeKey}'.");
            }

            if (string.IsNullOrWhiteSpace(resolved.GroundKey))
            {
                resolved.GroundKey = ResolveDefaultGroundKey(typeKey, resolved.Name, resolved.IconName);
            }

            return resolved;
        }

        private static string ResolveDefaultGroundKey(string typeKey, string name, string iconName)
        {
            if (TryResolveExplicitGroundKey(typeKey, out string explicitGroundKey))
            {
                return explicitGroundKey;
            }

            if (TryResolveExplicitGroundKey(name, out explicitGroundKey))
            {
                return explicitGroundKey;
            }

            if (TryResolveExplicitGroundKey(iconName, out explicitGroundKey))
            {
                return explicitGroundKey;
            }

            if (string.IsNullOrWhiteSpace(typeKey))
            {
                return "Ground_Grass";
            }

            string normalized = typeKey.Trim();
            if (string.Equals(normalized, "wilderness", StringComparison.OrdinalIgnoreCase))
            {
                return "Ground_Grass";
            }

            if (string.Equals(normalized, "camp", StringComparison.OrdinalIgnoreCase))
            {
                return "Ground_Camp";
            }

            if (string.Equals(normalized, "shelter", StringComparison.OrdinalIgnoreCase)
                || string.Equals(normalized, "city", StringComparison.OrdinalIgnoreCase))
            {
                return "Ground_City";
            }

            return "Ground_Grass";
        }

        private static bool TryResolveExplicitGroundKey(string value, out string groundKey)
        {
            groundKey = null;
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string trimmed = value.Trim();
            if (!trimmed.StartsWith("Ground_", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            groundKey = trimmed;
            return true;
        }

        private static string[] SplitCsvRow(string line)
        {
            return MapCellCsv.SplitCsvRow(line);
        }

        private static string ReadNextLine(StringReader reader)
        {
            return MapCellCsv.ReadNextLine(reader);
        }

        private static int IndexOf(string[] header, string name)
        {
            return MapCellCsv.IndexOf(header, name);
        }

        private static bool TryGetField(string[] row, int index, out string value)
        {
            return MapCellCsv.TryGetField(row, index, out value);
        }
    }

    internal static class MapCellCsv
    {
        public static byte[] LoadBytesFromStreamingAssets(string relativePath, string logPrefix)
        {
            string fullPath = Path.Combine(Application.streamingAssetsPath, relativePath);
            if (!File.Exists(fullPath))
            {
                Debug.LogError($"{logPrefix}: file not found at '{fullPath}'.");
                return null;
            }

            using FileStream stream = new(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using MemoryStream ms = new();
            stream.CopyTo(ms);
            return ms.ToArray();
        }

        public static string DecodeBytes(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return string.Empty;

            int offset = 0;
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                offset = 3;
            }

            try
            {
                UTF8Encoding strictUtf8 = new(false, true);
                return strictUtf8.GetString(bytes, offset, bytes.Length - offset);
            }
            catch (DecoderFallbackException)
            {
            }

            try
            {
                Encoding gb = Encoding.GetEncoding("GB18030");
                return gb.GetString(bytes, offset, bytes.Length - offset);
            }
            catch (ArgumentException)
            {
                Debug.LogWarning("MapCellTable: GB18030 not available, falling back to system default.");
                return Encoding.Default.GetString(bytes, offset, bytes.Length - offset);
            }
        }

        public static string[] ParseIds(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return Array.Empty<string>();
            string[] parts = raw.Split('|');
            List<string> result = new(parts.Length);
            for (int i = 0; i < parts.Length; i++)
            {
                string id = parts[i].Trim();
                if (id.Length > 0) result.Add(id);
            }
            return result.ToArray();
        }

        public static string ReadNextLine(StringReader reader)
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.StartsWith("#", StringComparison.Ordinal)) continue;
                return line;
            }
            return null;
        }

        public static int IndexOf(string[] header, string name)
        {
            for (int i = 0; i < header.Length; i++)
            {
                if (string.Equals(header[i].Trim(), name, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        public static int IndexOfAny(string[] header, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                int index = IndexOf(header, names[i]);
                if (index >= 0) return index;
            }
            return -1;
        }

        public static bool TryGetField(string[] row, int index, out string value)
        {
            if (index < 0 || index >= row.Length)
            {
                value = string.Empty;
                return false;
            }
            value = row[index].Trim();
            return true;
        }

        public static string[] SplitCsvRow(string line)
        {
            List<string> fields = new();
            StringBuilder buffer = new();
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"')
                        {
                            buffer.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        buffer.Append(c);
                    }
                }
                else
                {
                    if (c == ',')
                    {
                        fields.Add(buffer.ToString());
                        buffer.Clear();
                    }
                    else if (c == '"')
                    {
                        inQuotes = true;
                    }
                    else
                    {
                        buffer.Append(c);
                    }
                }
            }
            fields.Add(buffer.ToString());
            return fields.ToArray();
        }
    }
}
