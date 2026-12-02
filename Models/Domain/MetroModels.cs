namespace MyBusApp.Models.Domain;

public record MetroLine(
    string Id,
    string Name);

public record MetroStation(
    string Id,
    string Name);

public record MetroDirection(
    string Id,
    string Name);

public record MetroDeparture(
    string LineName,
    string Destination,
    string DisplayTime);
