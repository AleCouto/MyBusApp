using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MyBusApp;
using MyBusApp.Configuration;
using MyBusApp.Interfaces;
using MyBusApp.Services;
using MyBusApp.Utils;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// carregar appsettings.json
builder.Configuration.AddJsonFile("appsettings.json", optional: false, reloadOnChange: false);

// bind manual para ApiSettings
var apiSettings = new ApiSettings();
builder.Configuration.GetSection("Apis").Bind(apiSettings);

// registar ApiSettings como singleton
builder.Services.AddSingleton(apiSettings);
builder.Services.AddSingleton<AppLogger>();
builder.Services.AddSingleton(TimeProvider.System);

// Carris Metropolitana — serviço primário
builder.Services.AddScoped<IBusService, CarrisMetropolitanaService>();

// Carris Lisboa — fallback quando a Metropolitana não encontrar a linha
builder.Services.AddScoped<CarrisLisboaService>(sp =>
	new CarrisLisboaService(
		apiSettings,
		new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) },
		sp.GetRequiredService<AppLogger>()));
builder.Services.AddScoped<IBusService>(sp => sp.GetRequiredService<CarrisLisboaService>());

// Transitland — último fallback
builder.Services.AddScoped<IBusService, TransitlandService>();

// CP — serviço ferroviário de horários estáticos
builder.Services.AddScoped<ITrainService>(sp =>
	new CpService(
		apiSettings,
		new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) },
		sp.GetRequiredService<AppLogger>()));

// Fertagus — serviço ferroviário de horários estáticos
builder.Services.AddScoped<ITrainService>(sp =>
	new FertagusService(
		apiSettings,
		new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) },
		sp.GetRequiredService<AppLogger>()));

// Metropolitano de Lisboa — serviço de horários estáticos
builder.Services.AddScoped<IMetroService>(sp =>
	new MetroLisboaService(
		new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) },
		apiSettings.MetroLisboa.StaticDataBaseUrl,
		sp.GetRequiredService<AppLogger>()));

builder.Services.AddScoped<FavoriteStore>();
builder.Services.AddScoped<BusServiceRouter>();
builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });

await builder.Build().RunAsync();
