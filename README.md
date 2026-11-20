# Dynamic WeatherApp

A **Blazor Web App (.NET 10, Interactive Server)** featuring live weather conditions with dynamic weather-reactive themes, interactive mini weather tools, and live + custom weather alerts backed by **Supabase PostgreSQL**.

## Features

- **Live Weather Conditions (`/`)**
  - Global city search (Open-Meteo Geocoding API) and persistent saved locations
  - Dynamic animated weather backdrop (clear day, starlit night, partly cloudy, overcast, rain, thunderstorm, snow, fog) with a live preview switcher and motion toggle
  - Real-time temperature, feels-like, humidity, dew point, wind + compass + gusts, UV index, barometric pressure, visibility, air quality (US AQI / PM2.5), 24-hour strip, and 7-day forecast
  - Automatic realistic demo fallback if offline
- **Mini Weather Tools (`/tools`)**
  - Heat Index & Wind Chill Calculator
  - UV Index & Sun Safety Advisor (Fitzpatrick Skin Type I–VI)
  - Dew Point & Comfort Meter (Magnus formula)
  - Rain, Commute & Outfit Planner
  - Instant Weather Unit Converter (Temperature, Wind, Pressure, Precipitation)
- **Weather Alerts (`/alerts`)**
  - Automatic meteorological advisories (thunderstorm, extreme heat, heat advisory, freeze, high wind, extreme UV, heavy rain, air quality)
  - Custom threshold alert rule builder persisted in Supabase PostgreSQL
  - Alert history log with acknowledge & cleanup controls

## Running Locally

### 1. Configure your Supabase PostgreSQL password (recommended)

Set `DATABASE_URL` in your shell before running (never commit your password to git):

```bash
export DATABASE_URL="postgresql://postgres:YOUR_ACTUAL_PASSWORD@db.pkcxnhttybegbpwkcwkq.supabase.co:5432/postgres"
```

Or use .NET User Secrets:

```bash
cd src/DynamicWeatherApp
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "postgresql://postgres:YOUR_ACTUAL_PASSWORD@db.pkcxnhttybegbpwkcwkq.supabase.co:5432/postgres"
```

> **Note:** If you haven't set your Supabase password yet, the app still runs cleanly using an automatic local in-memory fallback and displays a status badge in the top bar.

### 2. Run the app

```bash
dotnet run --project src/DynamicWeatherApp/DynamicWeatherApp.csproj
```

### 3. Run unit tests

```bash
dotnet test
```
