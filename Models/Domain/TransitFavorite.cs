namespace MyBusApp.Models.Domain;

public enum FavoriteTransportMode
{
    Bus,
    Train,
    Metro
}

public enum FavoriteProvider
{
    Metropolitana,
    CarrisLisboa,
    Transitland,
    Cp,
    Fertagus,
    MetroLisboa
}

public sealed record TransitFavorite(
    FavoriteTransportMode Mode,
    FavoriteProvider Provider,
    string StopId,
    string StopName,
    string? LineNumber = null,
    string? DestinationId = null,
    string? DirectionId = null)
{
    public bool HasSameIdentityAs(TransitFavorite other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return Mode == other.Mode &&
               Provider == other.Provider &&
               string.Equals(StopId, other.StopId, StringComparison.Ordinal) &&
               (Mode == FavoriteTransportMode.Bus
                   ? string.Equals(LineNumber, other.LineNumber, StringComparison.Ordinal) &&
                     string.Equals(DirectionId, other.DirectionId, StringComparison.Ordinal)
                   : string.Equals(DestinationId, other.DestinationId, StringComparison.Ordinal));
    }
}
