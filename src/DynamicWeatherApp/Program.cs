using DynamicWeatherApp.Components;
using DynamicWeatherApp.Data;
using DynamicWeatherApp.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var rawConnectionString = ConnectionStringHelper.ResolveRawConnectionString(builder.Configuration);
if (ConnectionStringHelper.IsConfigured(rawConnectionString))
{
    var npgsqlConn = ConnectionStringHelper.ToNpgsqlConnectionString(rawConnectionString!);
    builder.Services.AddDbContextFactory<WeatherDbContext>(options =>
        options.UseNpgsql(npgsqlConn));
}

builder.Services.AddHttpClient("WeatherApi", client =>
{
    client.Timeout = TimeSpan.FromSeconds(8);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("DynamicWeatherApp/1.0");
});

builder.Services.AddSingleton<WeatherDataStore>();
builder.Services.AddScoped<WeatherApiService>();
builder.Services.AddScoped<AppWeatherState>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
