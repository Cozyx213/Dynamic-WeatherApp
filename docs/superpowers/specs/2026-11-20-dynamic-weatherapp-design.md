# Dynamic WeatherApp — Design Document

**Date:** 2026-11-20  
**Workspace:** `/home/jake/project/Dynamic-WeatherApp`  
**Stack:** Blazor Web App (Interactive Server, .NET 10) + Supabase PostgreSQL (`Npgsql` + EF Core) + Open-Meteo API

---

## 1. Intent & Why

Build **Dynamic WeatherApp**, a responsive Blazor web application that brings together three core pillars in one cohesive, weather-reactive interface:
1. **Live Weather Conditions** — real-time weather, hourly breakdown, and 7-day forecast with a **dynamic visual atmosphere** (color palette, animated weather canvas/particles, and day/night lighting that adapt automatically to the selected city's live weather).
2. **Mini Weather Tools** — a suite of interactive, practical weather calculators and advisors that can auto-fill from the current city's live telemetry or take custom manual inputs.
3. **Weather Alerts** — live condition-based weather advisories (heat, storm, high wind, heavy rain, extreme UV, freeze) paired with **user-defined custom alert rules** persisted in Supabase PostgreSQL.

## 2. Goals, Non-Goals & Anti-Goals

- **Goals:**
  - Real-time weather data for any city worldwide via Open-Meteo (zero API key required) + automatic realistic demo fallback if offline.
  - Persistent saved locations, custom alert rules, alert history, and unit preferences stored in Supabase PostgreSQL (`db.pkcxnhttybegbpwkcwkq.supabase.co`).
  - Smooth, distinctive glassmorphic UI with animated weather backdrops (sunny/clear, cloudy, rain, thunderstorm, snow, fog, night) and a Weather Preview Mode so the user can test every dynamic theme on demand.
  - Clean separation of concerns: Services, Data/EF Core Models, and Modular Razor Components.
- **Non-Goals:**
  - User authentication / multi-tenant accounts (single-workspace personal/demo app; can be added later).
  - Paid/key-gated weather APIs.
- **Anti-Goals:**
  - Hardcoding database passwords in git-tracked files.
  - Crashing on startup if the Supabase password hasn't been configured yet (must degrade gracefully with a clear status banner and in-memory fallback until configured).

## 3. Approaches Considered

| Approach | Summary | Trade-offs | Decision |
|---|---|---|---|
| **A. Blazor Web App (Interactive Server, .NET 10) + Open-Meteo + Supabase PostgreSQL** | Server-side Blazor with EF Core + Npgsql connecting directly to Supabase Postgres; Open-Meteo for free live weather/geocoding. | Needs .NET server running (`dotnet run`), not static hosting. | **Selected** — matches user's Supabase Postgres backend and Blazor preference, avoids CORS issues, and requires zero weather API keys. |
| B. Blazor WebAssembly Standalone + Open-Meteo | 100% client-side WASM app with `localStorage`. | Cannot connect directly to PostgreSQL safely from the browser without a separate backend API. | Rejected (Supabase Postgres connection string provided). |
| C. Blazor Interactive Server + OpenWeatherMap | Same Blazor setup, but uses OpenWeatherMap API. | Requires API key and One Call 3.0 billing setup for alerts. | Rejected (Open-Meteo gives free forecasts, UV, AQI, and geocoding immediately). |

## 4. Architecture & Data Model

### Project Structure
```
DynamicWeatherApp/
├── Program.cs                        # DI, EF Core (Npgsql + fallback), HttpClient
├── appsettings.json                  # Connection string template & Open-Meteo endpoints
├── Data/
│   ├── WeatherDbContext.cs           # EF Core DbContext
│   └── Models/
│       ├── SavedLocation.cs          # Id, Name, Country, Admin1, Lat, Lon, IsDefault, CreatedAt
│       ├── AlertRule.cs              # Id, SavedLocationId, Metric, Operator, Threshold, Severity, IsEnabled, Label
│       ├── AlertLog.cs               # Id, SavedLocationId, Title, Message, Severity, Source (System/Custom), IsAcknowledged, TriggeredAt
│       └── UserPreference.cs         # Id, TempUnit (C/F), WindUnit (kmh/mph), AnimationsEnabled, ThemeOverride
├── Services/
│   ├── WeatherApiService.cs          # Open-Meteo forecast + geocoding + AQI + offline fallback
│   ├── WeatherThemeService.cs        # Maps WMO weather code + is_day -> theme tokens & particle type
│   ├── AlertEvaluationService.cs     # Evaluates system advisories + user AlertRules against live data
│   └── WeatherDataStore.cs           # Repository wrapping WeatherDbContext with graceful in-memory fallback
└── Components/
    ├── App.razor / Routes.razor
    ├── Layout/MainLayout.razor       # Dynamic full-bleed weather backdrop + top navigation bar
    ├── Shared/
    │   ├── WeatherBackdrop.razor     # CSS/SVG animated sky, clouds, rain, lightning, snow, stars
    │   ├── CitySearchBar.razor       # Autocomplete geocoding search + saved cities switcher
    │   └── AlertBanner.razor         # Top live alert strip when active advisories fire
    └── Pages/
        ├── Home.razor                # Live Conditions: hero card, metrics grid, 24h strip, 7-day forecast
        ├── Tools.razor               # Mini Weather Tools hub (5 interactive tools)
        └── Alerts.razor              # Active Advisories, Custom Alert Rule Builder, Alert History
```

### Mini Weather Tools (on `/tools`)
1. **Feels-Like, Heat Index & Wind Chill Calculator** — computes apparent temperature, heat stress category, or wind chill frostbite risk; one-click "Use Current Weather".
2. **UV Index & Sun Safety Advisor** — estimates safe exposure time by Fitzpatrick skin type (I–VI), SPF recommendation, and peak UV window.
3. **Dew Point & Indoor/Outdoor Comfort Meter** — calculates dew point from temperature & humidity with mugginess scale and ventilation/dehumidifier advice.
4. **Rain, Commute & Outfit Planner** — translates live temp, wind, precipitation probability, and UV into clothing layers, umbrella/gear checklist, and outdoor activity score.
5. **Quick Weather Unit Converter** — instant conversion for Temperature (°C / °F / K), Wind Speed (km/h / mph / m/s / knots), Pressure (hPa / inHg / mmHg), and Precipitation (mm / in).

### Alerts Engine (on `/alerts` + global banner)
- **Automatic Live Advisories** generated from real-time Open-Meteo data (e.g., Heat Advisory ≥ 35°C, Extreme UV ≥ 8, Heavy Rain / Thunderstorm WMO codes 95–99, High Wind ≥ 50 km/h, Freezing Conditions ≤ 0°C).
- **Custom Alert Rules** saved to Supabase PostgreSQL: pick a saved city, metric (Temperature, Feels Like, Rain Chance, Wind Speed, UV Index, Humidity), operator (`>=` or `<=`), threshold, and severity (`Info`, `Warning`, `Critical`).
- **Alert History Log**: records triggered alerts in PostgreSQL with one-click Acknowledge / Dismiss.

### Supabase PostgreSQL Configuration
- Connection string read from `ConnectionStrings:DefaultConnection` (supporting both standard `Host=...;Port=5432;Database=postgres;Username=postgres;Password=...;SSL Mode=Require;Trust Server Certificate=true` and `postgresql://...` URI format via a startup parser).
- Database password stored via `dotnet user-secrets` or environment variable `DATABASE_URL` — never committed to source.
- On startup, `EnsureCreatedAsync()` initializes tables automatically when Supabase is reachable; if the password is still `[YOUR-DATABASE-PASSWORD]` or unreachable, the app falls back cleanly to an in-memory store and shows a subtle setup hint in the UI.
