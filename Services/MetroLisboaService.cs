using MyBusApp.Interfaces;
using MyBusApp.Models.Domain;
using MyBusApp.Utils;

namespace MyBusApp.Services;

public sealed class MetroLisboaService : IMetroService
{
    private readonly GtfsTrainService _gtfsService;
    private Dictionary<string, string[]>? _stationIdsByCanonicalId;
    private Dictionary<string, string>? _canonicalStationIdById;
    private Dictionary<string, string>? _stationNameByCanonicalId;

    public MetroLisboaService(HttpClient httpClient, string staticDataBaseUrl, AppLogger? logger = null)
    {
        _gtfsService = new GtfsTrainService(
            httpClient,
            "Metropolitano de Lisboa",
            staticDataBaseUrl,
            logger);
    }

    public string OperatorName => _gtfsService.OperatorName;

    public async Task<List<MetroLine>> GetLinesAsync()
        => (await _gtfsService.GetLinesAsync())
            .Select(line => new MetroLine(line.Id, line.Name))
            .ToList();

    public async Task<List<MetroStation>> GetStationsAsync()
    {
        var stationGroups = (await _gtfsService.GetStationsAsync())
            .Where(station => !string.IsNullOrWhiteSpace(station.Id) &&
                              !string.IsNullOrWhiteSpace(station.Name))
            .GroupBy(station => station.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var ids = group
                    .Select(station => station.Id)
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(id => id, StringComparer.Ordinal)
                    .ToArray();
                return new
                {
                    CanonicalId = ids[0],
                    Name = group
                        .Select(station => station.Name)
                        .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                        .First(),
                    Ids = ids
                };
            })
            .OrderBy(station => station.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(station => station.CanonicalId, StringComparer.Ordinal)
            .ToList();

        _stationIdsByCanonicalId = stationGroups.ToDictionary(
            station => station.CanonicalId,
            station => station.Ids,
            StringComparer.Ordinal);
        _canonicalStationIdById = stationGroups
            .SelectMany(station => station.Ids.Select(id => (id, station.CanonicalId)))
            .ToDictionary(item => item.id, item => item.CanonicalId, StringComparer.Ordinal);
        _stationNameByCanonicalId = stationGroups.ToDictionary(
            station => station.CanonicalId,
            station => station.Name,
            StringComparer.Ordinal);

        return stationGroups
            .Select(station => new MetroStation(station.CanonicalId, station.Name))
            .ToList();
    }

    public async Task<List<MetroStation>> GetStationsForLineAsync(string lineId)
    {
        if (_canonicalStationIdById is null)
            await GetStationsAsync();

        var canonicalStations = await _gtfsService.GetStationsForLineAsync(lineId);
        return canonicalStations
            .Select(station => _canonicalStationIdById!.GetValueOrDefault(station.Id, station.Id))
            .Distinct(StringComparer.Ordinal)
            .Select(id => new MetroStation(
                id,
                _stationNameByCanonicalId!.GetValueOrDefault(id, id)))
            .OrderBy(station => station.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(station => station.Id, StringComparer.Ordinal)
            .ToList();
    }

    public async Task<List<MetroDirection>> GetDirectionsAsync(string stationId, string? lineId = null)
    {
        var stationIds = await GetMappedStationIdsAsync(stationId);
        var directions = new Dictionary<string, MetroDirection>(StringComparer.Ordinal);
        foreach (var id in stationIds)
        {
            foreach (var direction in await _gtfsService.GetDestinationsAsync(id))
            {
                if (!string.IsNullOrWhiteSpace(lineId) &&
                    !direction.Id.StartsWith($"{lineId}\u001f", StringComparison.Ordinal))
                    continue;

                directions.TryAdd(direction.Id, new MetroDirection(direction.Id, direction.Name));
            }
        }

        return directions.Values
            .OrderBy(direction => direction.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(direction => direction.Id, StringComparer.Ordinal)
            .ToList();
    }

    public async Task<List<MetroDeparture>> GetDeparturesAsync(string stationId, string directionId)
    {
        var stationIds = await GetMappedStationIdsAsync(stationId);
        var departures = new Dictionary<(string Line, string Destination, string Time), MetroDeparture>();
        foreach (var id in stationIds)
        {
            foreach (var departure in await _gtfsService.GetDeparturesAsync(id, directionId))
            {
                departures.TryAdd(
                    (departure.ServiceName, departure.Destination, departure.DisplayTime),
                    new MetroDeparture(departure.ServiceName, departure.Destination, departure.DisplayTime));
            }
        }

        return departures.Values
            .OrderBy(departure => departure.DisplayTime, StringComparer.Ordinal)
            .Take(5)
            .ToList();
    }

    private async Task<string[]> GetMappedStationIdsAsync(string stationId)
    {
        if (_stationIdsByCanonicalId is null)
            await GetStationsAsync();

        if (_stationIdsByCanonicalId?.TryGetValue(stationId, out var mappedIds) == true)
            return mappedIds;

        return string.IsNullOrWhiteSpace(stationId) ? [] : [stationId];
    }
}
