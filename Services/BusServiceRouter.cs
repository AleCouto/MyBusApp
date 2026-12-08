using MyBusApp.Interfaces;
using MyBusApp.Models.Domain;
using MyBusApp.Utils;

namespace MyBusApp.Services;

public sealed class BusServiceRouter
{
    private readonly IReadOnlyList<IBusService> _services;
    private readonly AppLogger _logger;

    public BusServiceRouter(IEnumerable<IBusService> services, AppLogger? logger = null)
    {
        _logger = logger ?? new AppLogger();
        _services = services
            .OrderByDescending(s => s.Provider == BusProvider.Metropolitana)
            .ThenByDescending(s => s.Provider == BusProvider.CarrisLisboa)
            .ThenByDescending(s => s.Provider == BusProvider.Transitland)
            .ToList();
    }

    public async Task<(BusLine? Line, IBusService? Service)> ResolveLineAsync(string lineNumber)
    {
        if (string.IsNullOrWhiteSpace(lineNumber))
        {
            return (null, null);
        }

        Exception? lastFailure = null;
        foreach (var service in _services)
        {
            _logger.Info(nameof(BusServiceRouter), $"Trying provider {service.Provider} for line '{lineNumber}'.");
            BusLine? line;
            try
            {
                line = await service.GetLineAsync(lineNumber);
            }
            catch (Exception exception)
            {
                _logger.Error(
                    nameof(BusServiceRouter),
                    $"Provider {service.Provider} failed while resolving line '{lineNumber}'.",
                    exception);
                lastFailure = exception;
                continue;
            }

            if (line != null)
            {
                _logger.Info(nameof(BusServiceRouter), $"Provider {service.Provider} resolved line '{lineNumber}' as '{line.Id}'.");
                return (line, service);
            }

            _logger.Warning(nameof(BusServiceRouter), $"Provider {service.Provider} did not find line '{lineNumber}'. Trying next provider.");
        }

        if (lastFailure is not null)
            throw lastFailure;

        _logger.Warning(nameof(BusServiceRouter), $"No provider found line '{lineNumber}'.");
        return (null, null);
    }

    public async Task<(BusLine? Line, IBusService? Service)> ResolveLineAsync(
        BusProvider provider,
        string lineNumber)
    {
        if (string.IsNullOrWhiteSpace(lineNumber))
            return (null, null);

        var service = _services.FirstOrDefault(item => item.Provider == provider);
        if (service is null)
        {
            _logger.Warning(nameof(BusServiceRouter), $"Provider {provider} is not registered for line '{lineNumber}'.");
            return (null, null);
        }

        _logger.Info(nameof(BusServiceRouter), $"Trying explicitly requested provider {provider} for line '{lineNumber}'.");
        var line = await service.GetLineAsync(lineNumber);
        if (line is null)
        {
            _logger.Warning(nameof(BusServiceRouter), $"Provider {provider} did not find line '{lineNumber}'.");
            return (null, null);
        }

        _logger.Info(nameof(BusServiceRouter), $"Provider {provider} resolved line '{lineNumber}' as '{line.Id}'.");
        return (line, service);
    }

    private async Task<BusLine?> TryGetLineAsync(IBusService service, string lineNumber)
    {
        try
        {
            return await service.GetLineAsync(lineNumber);
        }
        catch (Exception exception)
        {
            _logger.Error(
                nameof(BusServiceRouter),
                $"Provider {service.Provider} failed while resolving line '{lineNumber}'.",
                exception);
            return null;
        }
    }
}
