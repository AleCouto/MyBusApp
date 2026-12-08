using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using MyBusApp.Interfaces;
using MyBusApp.Models.Domain;
using MyBusApp.Pages;
using MyBusApp.Services;
using MyBusApp.Utils;
using Xunit;

namespace MyBusApp.Tests;

public sealed class MetroPageTests
{
    [Fact]
    public async Task Stations_LoadAndArePresentedInNameOrder()
    {
        var metroService = new TestMetroService
        {
            Stations = [new("z", "Zebra"), new("a", "Alameda"), new("b", "Baixa-Chiado")]
        };
        await using var page = await PageHarness.CreateAsync(metroService);

        var text = page.Renderer.GetText(page.ComponentId);

        Assert.True(text.IndexOf("Alameda", StringComparison.Ordinal) < text.IndexOf("Baixa-Chiado", StringComparison.Ordinal));
        Assert.True(text.IndexOf("Baixa-Chiado", StringComparison.Ordinal) < text.IndexOf("Zebra", StringComparison.Ordinal));
        Assert.False(page.Renderer.HasAttributeInTree(page.ComponentId, "aria-pressed"));
    }

    [Fact]
    public async Task StationFilter_ReducesStationsAndPreservesSelectedStation()
    {
        var metroService = new TestMetroService();
        await using var page = await PageHarness.CreateAsync(metroService);

        await page.DispatchAsync(page.Renderer.GetRootEventHandler(page.ComponentId, "oninput", 0), "central");
        var filteredText = page.Renderer.GetText(page.ComponentId);
        Assert.Contains("Central", filteredText);
        Assert.DoesNotContain("Estação de teste 01", filteredText);

        await page.DispatchAsync(page.Renderer.GetRootEventHandler(page.ComponentId, "onchange", 1), "central");
        await page.DispatchAsync(page.Renderer.GetRootEventHandler(page.ComponentId, "oninput", 0), "inexistente");
        var selectionText = page.Renderer.GetText(page.ComponentId);

        Assert.Contains("Central", selectionText);
        Assert.Contains("Terminal Central", selectionText);
        Assert.Equal(["central"], metroService.RequestedStationIds);
    }

    [Fact]
    public async Task SelectingStation_LoadsOnlyThatStationsDirections()
    {
        var metroService = new TestMetroService();
        await using var page = await PageHarness.CreateAsync(metroService);

        await page.DispatchAsync(page.Renderer.GetRootEventHandler(page.ComponentId, "onchange", 1), "other");

        var text = page.Renderer.GetText(page.ComponentId);
        Assert.Equal(["other"], metroService.RequestedStationIds);
        Assert.Contains("Terminal Alternativo", text);
        Assert.DoesNotContain("Terminal Central", text);
    }

    [Fact]
    public async Task SelectingLine_FiltersStationOptionsAndDirectionsToThatLine()
    {
        var metroService = new TestMetroService();
        await using var page = await PageHarness.CreateAsync(metroService);

        await page.DispatchAsync(page.Renderer.GetRootEventHandler(page.ComponentId, "onchange", 0), "Vm");

        var filteredText = page.Renderer.GetText(page.ComponentId);
        Assert.Contains("Vermelha", filteredText);
        Assert.Contains("Outra Estação", filteredText);
        Assert.DoesNotContain("Central", filteredText);
        Assert.True(page.Renderer.HasClassInTree(page.ComponentId, "metro-line-vermelha"));

        await page.DispatchAsync(page.Renderer.GetRootEventHandler(page.ComponentId, "onchange", 1), "other");

        Assert.Equal(["Vm"], metroService.RequestedLineIds);
        Assert.Contains("Terminal Alternativo", page.Renderer.GetText(page.ComponentId));
        Assert.DoesNotContain("Terminal Central", page.Renderer.GetText(page.ComponentId));
    }

    [Fact]
    public async Task SelectingDirection_ShowsScheduledDepartures()
    {
        var metroService = new TestMetroService();
        await using var page = await PageHarness.CreateAsync(metroService);

        await page.DispatchAsync(page.Renderer.GetRootEventHandler(page.ComponentId, "onchange", 1), "central");
        await page.DispatchAsync(page.Renderer.GetRootEventHandler(page.ComponentId, "onchange", 2), "central-terminal");

        var text = page.Renderer.GetText(page.ComponentId);
        Assert.Contains("Azul", text);
        Assert.True(page.Renderer.HasClassInTree(page.ComponentId, "metro-line-azul"));
        Assert.Contains("Terminal Central", text);
        Assert.Contains("12:05", text);
        Assert.Contains("Agendado", text);
        Assert.Equal([("central", "central-terminal")], metroService.RequestedDepartures);
    }

    [Fact]
    public async Task SelectingDirection_WithNoDepartures_ShowsEmptyState()
    {
        var metroService = new TestMetroService { Departures = [] };
        await using var page = await PageHarness.CreateAsync(metroService);

        await page.DispatchAsync(page.Renderer.GetRootEventHandler(page.ComponentId, "onchange", 1), "central");
        await page.DispatchAsync(page.Renderer.GetRootEventHandler(page.ComponentId, "onchange", 2), "central-terminal");

        Assert.Contains("Sem próximas partidas para esta combinação.", page.Renderer.GetText(page.ComponentId));
    }

    [Fact]
    public async Task TransitSourceUnavailableException_ShowsAvailabilityMessage()
    {
        var metroService = new TestMetroService
        {
            StationsException = new TransitSourceUnavailableException("offline")
        };
        await using var page = await PageHarness.CreateAsync(metroService);

        Assert.Contains("O serviço de Metro está temporariamente indisponível.", page.Renderer.GetText(page.ComponentId));
    }

    [Fact]
    public async Task InvalidDataException_ShowsDataUnavailableMessage()
    {
        var metroService = new TestMetroService
        {
            StationsException = new InvalidDataException("invalid")
        };
        await using var page = await PageHarness.CreateAsync(metroService);

        Assert.Contains("Dados do Metro indisponíveis.", page.Renderer.GetText(page.ComponentId));
    }

    private sealed class TestMetroService : IMetroService
    {
        public List<MetroLine> Lines { get; set; } = [new("Az", "Azul"), new("Vm", "Vermelha")];
        public List<MetroStation> Stations { get; set; } =
        [
            new("central", "Central"),
            new("other", "Outra Estação"),
            .. Enumerable.Range(1, 21).Select(index => new MetroStation($"filler-{index}", $"Estação de teste {index:D2}"))
        ];
        public List<MetroDeparture> Departures { get; set; } = [new("Azul", "Terminal Central", "12:05")];
        public Exception? StationsException { get; set; }
        public List<string> RequestedStationIds { get; } = [];
        public List<string?> RequestedLineIds { get; } = [];
        public List<(string StationId, string DirectionId)> RequestedDepartures { get; } = [];

        public string OperatorName => "Metropolitano de Lisboa";

        public Task<List<MetroLine>> GetLinesAsync()
            => Task.FromResult(Lines);

        public Task<List<MetroStation>> GetStationsAsync()
            => StationsException is null
                ? Task.FromResult(Stations)
                : Task.FromException<List<MetroStation>>(StationsException);

        public Task<List<MetroStation>> GetStationsForLineAsync(string lineId)
            => Task.FromResult(lineId == "Az"
                ? new List<MetroStation> { new("central", "Central") }
                : lineId == "Vm"
                    ? new List<MetroStation> { new("other", "Outra Estação") }
                    : []);

        public Task<List<MetroDirection>> GetDirectionsAsync(string stationId, string? lineId = null)
        {
            RequestedStationIds.Add(stationId);
            RequestedLineIds.Add(lineId);
            return Task.FromResult(stationId == "central"
                ? new List<MetroDirection> { new("central-terminal", "Terminal Central") }
                : stationId == "other"
                    ? new List<MetroDirection> { new("other-terminal", "Terminal Alternativo") }
                    : []);
        }

        public Task<List<MetroDeparture>> GetDeparturesAsync(string stationId, string directionId)
        {
            RequestedDepartures.Add((stationId, directionId));
            return Task.FromResult(Departures);
        }
    }

    private sealed class PageHarness : IAsyncDisposable
    {
        private readonly ServiceProvider _services;

        private PageHarness(ServiceProvider services, InteractiveTestRenderer renderer, int componentId)
        {
            _services = services;
            Renderer = renderer;
            ComponentId = componentId;
        }

        public InteractiveTestRenderer Renderer { get; }
        public int ComponentId { get; }

        public static async Task<PageHarness> CreateAsync(IMetroService metroService)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<IMetroService>(metroService);
            services.AddSingleton<IJSRuntime>(new MemoryJsRuntime());
            services.AddSingleton<FavoriteStore>();
            services.AddSingleton<NavigationManager>(new TestNavigationManager("http://localhost/metro"));
            services.AddSingleton<AppLogger>();
            var provider = services.BuildServiceProvider();
            var renderer = new InteractiveTestRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
            var componentId = renderer.AddRootComponent<Metro>();
            await renderer.Dispatcher.InvokeAsync(() => renderer.RenderRootAsync(componentId));
            return new PageHarness(provider, renderer, componentId);
        }

        public Task DispatchAsync(ulong eventHandlerId, string value)
            => Renderer.Dispatcher.InvokeAsync(() => Renderer.DispatchEventAsync(
                eventHandlerId,
                new ChangeEventArgs { Value = value }));

        public async ValueTask DisposeAsync()
        {
            await Renderer.Dispatcher.InvokeAsync(() =>
            {
                Renderer.RemoveRoot(ComponentId);
                return Task.CompletedTask;
            });
            await Renderer.DisposeAsync();
            await _services.DisposeAsync();
        }
    }

    private sealed class MemoryJsRuntime : IJSRuntime
    {
        private string? storedValue = "[]";

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(
            string identifier,
            CancellationToken cancellationToken,
            object?[]? args)
        {
            if (identifier == "localStorage.getItem")
                return ValueTask.FromResult((TValue)(object?)storedValue!);
            if (identifier == "localStorage.setItem")
            {
                storedValue = (string)args![1]!;
                return ValueTask.FromResult(default(TValue)!);
            }

            throw new InvalidOperationException($"Unexpected JS interop call: {identifier}");
        }
    }

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager(string uri)
            => Initialize("http://localhost/", uri);

        protected override void NavigateToCore(string uri, bool forceLoad)
            => Initialize("http://localhost/", uri);
    }

#pragma warning disable BL0006
    private sealed class InteractiveTestRenderer(
        IServiceProvider services,
        ILoggerFactory loggerFactory) : Renderer(services, loggerFactory)
    {
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        public int AddRootComponent<TComponent>() where TComponent : IComponent
            => AssignRootComponentId(InstantiateComponent(typeof(TComponent)));

        public Task RenderRootAsync(int componentId) => RenderRootComponentAsync(componentId);

        public Task DispatchEventAsync(ulong eventHandlerId, EventArgs eventArgs)
            => DispatchEventAsync(eventHandlerId, null, eventArgs, waitForQuiescence: true);

        public void RemoveRoot(int componentId) => RemoveRootComponent(componentId);

        public string GetText(int componentId)
        {
            var frames = GetCurrentRenderTreeFrames(componentId);
            var text = new StringBuilder();
            for (var index = 0; index < frames.Count; index++)
            {
                var frame = frames.Array[index];
                if (frame.FrameType == RenderTreeFrameType.Text)
                    text.Append(frame.TextContent);
                else if (frame.FrameType == RenderTreeFrameType.Markup)
                    text.Append(frame.MarkupContent);
            }

            return text.ToString();
        }

        public ulong GetRootEventHandler(int componentId, string attributeName, int index)
        {
            var frames = GetCurrentRenderTreeFrames(componentId);
            return Enumerable.Range(0, frames.Count)
                .Select(frameIndex => frames.Array[frameIndex])
                .Where(frame => frame.FrameType == RenderTreeFrameType.Attribute &&
                                frame.AttributeName == attributeName &&
                                frame.AttributeEventHandlerId != 0)
                .Select(frame => frame.AttributeEventHandlerId)
                .ElementAt(index);
        }

        public bool HasAttributeInTree(int componentId, string attributeName)
        {
            var frames = GetCurrentRenderTreeFrames(componentId);
            for (var index = 0; index < frames.Count; index++)
            {
                var frame = frames.Array[index];
                if (frame.FrameType == RenderTreeFrameType.Attribute &&
                    frame.AttributeName == attributeName)
                    return true;
            }

            return false;
        }

        public bool HasClassInTree(int componentId, string className)
        {
            var frames = GetCurrentRenderTreeFrames(componentId);
            for (var index = 0; index < frames.Count; index++)
            {
                var frame = frames.Array[index];
                if (frame.FrameType == RenderTreeFrameType.Attribute &&
                    frame.AttributeName == "class" &&
                    frame.AttributeValue is string classes &&
                    classes.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(className, StringComparer.Ordinal))
                    return true;
            }

            return false;
        }

        protected override void HandleException(Exception exception) => throw exception;

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;
    }
#pragma warning restore BL0006
}
