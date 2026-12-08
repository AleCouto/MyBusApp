using MyBusApp.Models.Domain;

namespace MyBusApp.Interfaces;

public interface IMetroService
{
    string OperatorName { get; }

    Task<List<MetroLine>> GetLinesAsync();

    Task<List<MetroStation>> GetStationsAsync();

    Task<List<MetroStation>> GetStationsForLineAsync(string lineId);

    Task<List<MetroDirection>> GetDirectionsAsync(string stationId, string? lineId = null);

    Task<List<MetroDeparture>> GetDeparturesAsync(string stationId, string directionId);
}
