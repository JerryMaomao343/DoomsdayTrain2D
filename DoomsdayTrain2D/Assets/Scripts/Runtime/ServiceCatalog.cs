using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    public sealed class ServiceDefinition
    {
        public string Id;
        public string Name;
        public string Description;
        public string IconName;
    }

    /// <summary>
    /// Catalog loaded from StreamingAssets/Tables/Services.csv +
    /// StreamingAssets/Tables/StationServices.csv. Resolves a station type
    /// (matching CellTypes.csv keys: "camp", "shelter") to an ordered list of
    /// services for the panel to display.
    /// </summary>
    public sealed class ServiceCatalog
    {
        private readonly Dictionary<string, ServiceDefinition> servicesById =
            new(StringComparer.OrdinalIgnoreCase);

        // station type key (lower-case) -> ordered service ids.
        private readonly Dictionary<string, string[]> idsByStationType =
            new(StringComparer.OrdinalIgnoreCase);

        public bool TryGetService(string id, out ServiceDefinition definition)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                definition = null;
                return false;
            }

            return servicesById.TryGetValue(id.Trim(), out definition);
        }

        public IReadOnlyList<ServiceDefinition> GetServicesForStation(string stationTypeKey)
        {
            if (string.IsNullOrWhiteSpace(stationTypeKey))
            {
                return Array.Empty<ServiceDefinition>();
            }

            if (!idsByStationType.TryGetValue(stationTypeKey.Trim(), out string[] ids))
            {
                return Array.Empty<ServiceDefinition>();
            }

            List<ServiceDefinition> result = new(ids.Length);
            for (int i = 0; i < ids.Length; i++)
            {
                if (servicesById.TryGetValue(ids[i], out ServiceDefinition definition))
                {
                    result.Add(definition);
                }
            }

            return result;
        }

        public static ServiceCatalog LoadFromStreamingAssets(string servicesRelativePath, string mappingRelativePath)
        {
            ServiceCatalog catalog = new();
            catalog.LoadServices(servicesRelativePath);
            catalog.LoadMappings(mappingRelativePath);
            return catalog;
        }

        private void LoadServices(string relativePath)
        {
            byte[] bytes = MapCellCsv.LoadBytesFromStreamingAssets(relativePath, "ServiceCatalog");
            if (bytes == null) return;
            string csv = MapCellCsv.DecodeBytes(bytes);
            if (string.IsNullOrEmpty(csv)) return;

            using StringReader reader = new(csv);
            string headerLine = MapCellCsv.ReadNextLine(reader);
            if (headerLine == null) return;

            string[] header = MapCellCsv.SplitCsvRow(headerLine);
            int idxId = MapCellCsv.IndexOf(header, "id");
            int idxName = MapCellCsv.IndexOf(header, "name");
            int idxDesc = MapCellCsv.IndexOfAny(header, "description", "desc", "info");
            int idxIcon = MapCellCsv.IndexOfAny(header, "icon", "iconName");
            if (idxId < 0)
            {
                Debug.LogError("ServiceCatalog: services header must contain 'id'.");
                return;
            }

            string line;
            while ((line = MapCellCsv.ReadNextLine(reader)) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] row = MapCellCsv.SplitCsvRow(line);
                if (!MapCellCsv.TryGetField(row, idxId, out string idRaw) || string.IsNullOrWhiteSpace(idRaw))
                {
                    continue;
                }

                ServiceDefinition definition = new()
                {
                    Id = idRaw.Trim(),
                    Name = MapCellCsv.TryGetField(row, idxName, out string nameRaw) ? nameRaw : string.Empty,
                    Description = MapCellCsv.TryGetField(row, idxDesc, out string descRaw) ? descRaw : string.Empty,
                    IconName = MapCellCsv.TryGetField(row, idxIcon, out string iconRaw) ? iconRaw : string.Empty,
                };
                servicesById[definition.Id] = definition;
            }
        }

        private void LoadMappings(string relativePath)
        {
            byte[] bytes = MapCellCsv.LoadBytesFromStreamingAssets(relativePath, "ServiceCatalog");
            if (bytes == null) return;
            string csv = MapCellCsv.DecodeBytes(bytes);
            if (string.IsNullOrEmpty(csv)) return;

            using StringReader reader = new(csv);
            string headerLine = MapCellCsv.ReadNextLine(reader);
            if (headerLine == null) return;

            string[] header = MapCellCsv.SplitCsvRow(headerLine);
            int idxStation = MapCellCsv.IndexOfAny(header, "stationType", "station", "type");
            int idxServices = MapCellCsv.IndexOfAny(header, "services", "ids");
            if (idxStation < 0 || idxServices < 0)
            {
                Debug.LogError("ServiceCatalog: station mapping header must contain 'stationType' and 'services'.");
                return;
            }

            string line;
            while ((line = MapCellCsv.ReadNextLine(reader)) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] row = MapCellCsv.SplitCsvRow(line);
                if (!MapCellCsv.TryGetField(row, idxStation, out string stationRaw)
                    || string.IsNullOrWhiteSpace(stationRaw))
                {
                    continue;
                }

                string[] ids = MapCellCsv.ParseIds(MapCellCsv.TryGetField(row, idxServices, out string idsRaw) ? idsRaw : string.Empty);
                idsByStationType[stationRaw.Trim()] = ids ?? Array.Empty<string>();
            }
        }
    }
}
