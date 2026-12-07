using DynamicWeatherApp.Components;
using DynamicWeatherApp.Data;
using DynamicWeatherApp.Services;
using Microsoft.AspNetCore.HttpOverrides;

EnvFileLoader.Load();

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var (supabaseUrl, supabaseKey) = SupabaseConfigHelper.Resolve(builder.Configuration);
if (SupabaseConfigHelper.IsConfigured(supabaseUrl, supabaseKey))
{
    var supabase = new Supabase.Client(
        supabaseUrl!,
        supabaseKey!,
        new Supabase.SupabaseOptions { AutoConnectRealtime = false });

    await supabase.InitializeAsync();
    builder.Services.AddSingleton(supabase);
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

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
if (!string.Equals(Environment.GetEnvironmentVariable("DISABLE_HTTPS_REDIRECTION"), "true", StringComparison.OrdinalIgnoreCase))
{
    app.UseHttpsRedirection();
}
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
