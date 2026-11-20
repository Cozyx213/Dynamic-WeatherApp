# Dynamic WeatherApp

A **Blazor Web App (.NET 10, Interactive Server)** styled with **Tailwind CSS v4** and backed by the **Supabase Data API** (Singapore region), featuring live weather conditions, dynamic weather-reactive themes, mini weather tools, and live + custom weather alerts.

## Features

- **Live Weather Conditions (`/`)**: Global city search (Open-Meteo Geocoding), persistent saved cities, living dynamic atmospheric themes (clear day, starlit night, partly cloudy, overcast, rain, thunderstorm, snow, fog), real-time metrics (temp, feels-like, humidity, dew point, wind + compass + gusts, UV, pressure, visibility, AQI), 24-hour strip, and 7-day forecast.
- **Mini Weather Tools (`/tools`)**: Heat Index & Wind Chill Calculator, UV & Sun Safety Advisor (Fitzpatrick Skin Types I–VI), Dew Point & Comfort Meter, Rain/Commute/Outfit Planner, and Instant Weather Unit Converter — all syncable with live weather.
- **Weather Alerts (`/alerts`)**: Automatic severe-weather advisories + full CRUD custom alert rule builder (double-click protected `POST`, inline threshold updates via `PATCH`, and soft delete) + alert history log.

## Storage Pattern & Why

We use **Soft Delete (`deleted_at`)** on `saved_locations` and `alert_rules`, paired with an **Append-Only History Log** on `alert_logs` and **Update-in-Place** on `user_preferences`. When a user removes a tracked city or custom alert rule, the app updates `deleted_at` with the current UTC timestamp rather than permanently erasing the row, so historical `alert_logs` keep valid context and accidental deletions can be audited or restored. Meanwhile, `alert_logs` records each triggered severe-weather advisory as an immutable timeline event so past warnings are never overwritten, while `user_preferences` uses update-in-place because only the user's latest unit and theme settings matter. All active reads filter directly in PostgreSQL (`Where(x => x.DeletedAt == null)`) with indexed columns and bounded ranges (`Range(0, 49)`) in a single request per table.

## Setup & Running Locally

### 1. Create the Supabase tables
Open **Supabase Dashboard → SQL Editor → New query**, paste the contents of [`database/schema.sql`](database/schema.sql), and click **Run**.

### 2. Configure `.env`
Copy `.env.example` to `.env` (already gitignored) and set your Supabase Project URL and **Publishable key** from **Supabase Dashboard → Settings → API Keys**:

```env
SUPABASE_URL="https://sqgtwwlusvzitdeekwlf.supabase.co"
SUPABASE_KEY="sb_publishable_..."
```

> Never commit `.env`, secret keys (`sb_secret_...`), or database passwords to git.

### 3. Install Tailwind CSS & run the app

```bash
npm --prefix src/DynamicWeatherApp install
dotnet run --project src/DynamicWeatherApp/DynamicWeatherApp.csproj
```

### 4. Run unit tests

```bash
dotnet test
```
