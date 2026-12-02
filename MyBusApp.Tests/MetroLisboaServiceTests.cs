using System.Net;
using System.Text;
using System.Text.Json;
using MyBusApp.Models.Domain;
using MyBusApp.Models.StaticData;
using MyBusApp.Services;
using Xunit;

namespace MyBusApp.Tests;

public sealed class MetroLisboaServiceTests
{
    [Fact]
    public async Task GetStationsAsync_LoadsDeduplicatedMappedStationsFromStaticData()
    {
        var service = CreateService();

        var stations = await service.GetStationsAsync();

        Assert.Equal("Metropolitano de Lisboa", service.OperatorName);
        Assert.Equal(
            [new MetroStation("airport", "Aeroporto"), new MetroStation("cais", "Cais do Sodre"), new MetroStation("central", "Centro")],
            stations);
    }

    [Fact]
    public async Task GetStationsAsync_GroupsRepeatedPhysicalStationNamesByStableCanonicalId()
    {
        var azLine = CreateLine("Az", "Azul", "az-route", "airport", "Aeroporto");
        azLine = azLine with
        {
            Stops =
            [
                new("bc1", "Baixa / Chiado", ""),
                new("bc2", "Baixa / Chiado", "")
            ]
        };
        var manifest = new GtfsStaticManifest(2,
        [
            new("Az", "lines/az.json", "Azul")
        ]);
        var handler = new FakeHandler(request =>
        {
            var fileName = Path.GetFileName(request.RequestUri!.AbsolutePath);
            return fileName switch
            {
                "manifest.json" => JsonResponse(manifest),
                "az.json" => JsonResponse(azLine),
                _ => new HttpResponseMessage(HttpStatusCode.NotFound)
            };
        });
        var service = new MetroLisboaService(
            new HttpClient(handler) { BaseAddress = new Uri("https://static.test/") },
            "data/metro-lisboa/");

        var stations = await service.GetStationsAsync();

        var station = Assert.Single(stations);
        Assert.Equal("bc1", station.Id);
        Assert.Equal("Baixa / Chiado", station.Name);
    }

    [Fact]
    public async Task GetLinesAsync_ReturnsLineIdsAndNamesFromStaticManifest()
    {
        var service = CreateService();

        Assert.Equal(
            [new MetroLine("Az", "Azul"), new MetroLine("Am", "Amarela")],
            await service.GetLinesAsync());
    }

    [Fact]
    public async Task GetStationsForLineAsync_ReturnsOnlyStationsServedByThatLine()
    {
        var service = CreateService();

        Assert.Equal(
            [new MetroStation("airport", "Aeroporto"), new MetroStation("central", "Centro")],
            await service.GetStationsForLineAsync("Az"));
        Assert.Empty(await service.GetStationsForLineAsync("unknown"));
    }

    [Fact]
    public async Task GetDirectionsAsync_ReturnsDirectionsForSelectedStationOnly()
    {
        var service = CreateService();

        var directions = await service.GetDirectionsAsync("central");
        var unknownStationDirections = await service.GetDirectionsAsync("unknown");

        Assert.Equal(
            ["Centro → Aeroporto", "Centro → Cais do Sodre"],
            directions.Select(direction => direction.Name));
        Assert.Empty(unknownStationDirections);
    }

    [Fact]
    public async Task GetDirectionsAsync_FiltersBySelectedLineAtInterchangeStations()
    {
        var service = CreateService();
        await service.GetStationsAsync();

        var directions = await service.GetDirectionsAsync("central", "Am");

        Assert.Equal(["Centro → Cais do Sodre"], directions.Select(direction => direction.Name));
    }

    [Fact]
    public async Task GetDeparturesAsync_MapsScheduledLineDestinationAndTime()
    {
        var service = CreateService();
        var direction = Assert.Single(
            await service.GetDirectionsAsync("central"),
            item => item.Name == "Centro → Aeroporto");

        var departures = await service.GetDeparturesAsync("central", direction.Id);

        Assert.NotEmpty(departures);
        Assert.All(departures, departure =>
        {
            Assert.Equal("Azul", departure.LineName);
            Assert.Equal("Aeroporto", departure.Destination);
            Assert.Equal("00:00", departure.DisplayTime);
        });
    }

    [Fact]
    public async Task GetStationsAsync_UsesConfiguredStaticDataBaseUrl()
    {
        Uri? manifestRequestUri = null;
        var service = new MetroLisboaService(
            new HttpClient(new FakeHandler(request =>
            {
                manifestRequestUri = request.RequestUri;
                return JsonResponse(new GtfsStaticManifest(2, []));
            }))
            {
                BaseAddress = new Uri("https://app.test/")
            },
            "data/metro-lisboa/");

        await service.GetStationsAsync();

        Assert.Equal("https://app.test/data/metro-lisboa/manifest.json", manifestRequestUri?.ToString());
    }

    [Fact]
    public async Task GetStationsAsync_PropagatesUnavailableStaticData()
    {
        var service = new MetroLisboaService(
            new HttpClient(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)))
            {
                BaseAddress = new Uri("https://app.test/")
            },
            "data/metro-lisboa/");

        await Assert.ThrowsAsync<TransitSourceUnavailableException>(() => service.GetStationsAsync());
    }

    [Fact]
    public async Task GetStationsAsync_PropagatesInvalidManifestData()
    {
        var service = new MetroLisboaService(
            new HttpClient(new FakeHandler(_ => RawJsonResponse("{\"version\":1,\"lines\":[]}")))
            {
                BaseAddress = new Uri("https://app.test/")
            },
            "data/metro-lisboa/");

        await Assert.ThrowsAsync<InvalidDataException>(() => service.GetStationsAsync());
    }

    private static MetroLisboaService CreateService()
    {
        var azLine = CreateLine("Az", "Azul", "az-route", "airport", "Aeroporto");
        var amLine = CreateLine("Am", "Amarela", "am-route", "cais", "Cais do Sodre");
        var manifest = new GtfsStaticManifest(2,
        [
            new("Az", "lines/az.json", "Azul"),
            new("Am", "lines/am.json", "Amarela")
        ]);
        var handler = new FakeHandler(request =>
        {
            var fileName = Path.GetFileName(request.RequestUri!.AbsolutePath);
            return fileName switch
            {
                "manifest.json" => JsonResponse(manifest),
                "az.json" => JsonResponse(azLine),
                "am.json" => JsonResponse(amLine),
                _ => new HttpResponseMessage(HttpStatusCode.NotFound)
            };
        });

        return new MetroLisboaService(
            new HttpClient(handler) { BaseAddress = new Uri("https://static.test/") },
            "data/metro-lisboa/");
    }

    private static GtfsStaticLine CreateLine(
        string number,
        string name,
        string routeId,
        string terminalId,
        string terminalName)
        => new(
            2,
            number,
            name,
            [new($"{routeId}|out", routeId, terminalName)],
            [new("central", "Centro", ""), new(terminalId, terminalName, "")],
            [new($"{number}-out", routeId, "daily", "out", terminalName)],
            [
                new($"{number}-out", "central", 48 * 60 * 60, 48 * 60 * 60, 1),
                new($"{number}-out", terminalId, 48 * 60 * 60 + 60, 48 * 60 * 60 + 60, 2)
            ],
            [new("daily", "20000101", "20991231", true, true, true, true, true, true, true)],
            []);

    private static HttpResponseMessage JsonResponse<T>(T value)
        => RawJsonResponse(JsonSerializer.Serialize(value, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

    private static HttpResponseMessage RawJsonResponse(string json)
        => new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
