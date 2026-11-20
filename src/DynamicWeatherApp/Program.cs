using DynamicWeatherApp.Components;
using DynamicWeatherApp.Data;
using DynamicWeatherApp.Services;

EnvFileLoader.Load();

var builder = WebApplication.CreateBuilder(args);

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
