using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using DynamicWeatherApp.Data.Models;
using DynamicWeatherApp.Models;

namespace DynamicWeatherApp.Services;

public class WeatherApiService(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<WeatherApiService> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private string ForecastBaseUrl => configuration["WeatherApi:ForecastBaseUrl"] ?? "https://api.open-meteo.com/v1/";
    private string GeocodingBaseUrl => configuration["WeatherApi:GeocodingBaseUrl"] ?? "https://geocoding-api.open-meteo.com/v1/";
    private string AirQualityBaseUrl => configuration["WeatherApi:AirQualityBaseUrl"] ?? "https://air-quality-api.open-meteo.com/v1/";

    public async Task<WeatherSnapshot> GetWeatherAsync(SavedLocation location, CancellationToken ct = default)
    {
        var lat = location.Latitude.ToString("0.####", CultureInfo.InvariantCulture);
        var lon = location.Longitude.ToString("0.####", CultureInfo.InvariantCulture);

        try
        {
            var client = httpClientFactory.CreateClient("WeatherApi");
            var forecastUrl =
                $"{ForecastBaseUrl}forecast?latitude={lat}&longitude={lon}" +
                "&current=temperature_2m,relative_humidity_2m,apparent_temperature,is_day,precipitation,weather_code,cloud_cover,surface_pressure,wind_speed_10m,wind_direction_10m,wind_gusts_10m" +
                "&hourly=temperature_2m,precipitation_probability,weather_code,wind_speed_10m,uv_index,visibility,is_day" +
                "&daily=weather_code,temperature_2m_max,temperature_2m_min,sunrise,sunset,uv_index_max,precipitation_probability_max,wind_speed_10m_max" +
                "&timezone=auto&forecast_days=7";

            var aqUrl =
                $"{AirQualityBaseUrl}air-quality?latitude={lat}&longitude={lon}" +
                "&current=us_aqi,pm2_5,pm10";

            var forecastTask = client.GetAsync(forecastUrl, ct);
            var aqTask = SafeGetAsync(client, aqUrl, ct);

            var forecastResponse = await forecastTask;
            forecastResponse.EnsureSuccessStatusCode();

            await using var forecastStream = await forecastResponse.Content.ReadAsStreamAsync(ct);
            var forecast = await JsonSerializer.DeserializeAsync<OpenMeteoForecastResponse>(forecastStream, JsonOptions, ct);
            if (forecast?.Current is null)
            {
                return BuildFallbackSnapshot(location);
            }

            AirQualityInfo airQuality = new();
            var aqResponse = await aqTask;
            if (aqResponse is { IsSuccessStatusCode: true })
            {
                await using var aqStream = await aqResponse.Content.ReadAsStreamAsync(ct);
                var aqData = await JsonSerializer.DeserializeAsync<OpenMeteoAirQualityResponse>(aqStream, JsonOptions, ct);
                if (aqData?.Current is not null)
                {
                    airQuality = new AirQualityInfo
                    {
                        UsAqi = (int)Math.Round(aqData.Current.UsAqi ?? 32),
                        Pm25 = Math.Round(aqData.Current.Pm25 ?? 8.0, 1),
                        Pm10 = Math.Round(aqData.Current.Pm10 ?? 14.0, 1)
                    };
                }
            }

            return MapToSnapshot(location, forecast, airQuality);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Live Open-Meteo fetch failed for {City}; serving realistic offline demo telemetry.", location.Name);
            return BuildFallbackSnapshot(location);
        }
    }

    public async Task<List<GeoSearchResult>> SearchCitiesAsync(string query, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Trim().Length < 2)
        {
            return [];
        }

        try
        {
            var client = httpClientFactory.CreateClient("WeatherApi");
            var encoded = Uri.EscapeDataString(query.Trim());
            var url = $"{GeocodingBaseUrl}search?name={encoded}&count=6&language=en&format=json";
            using var response = await client.GetAsync(url, ct);
            response.EnsureSuccessStatusCode();

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            var data = await JsonSerializer.DeserializeAsync<OpenMeteoGeocodingResponse>(stream, JsonOptions, ct);
            if (data?.Results is null) return [];

            return data.Results.Select(r => new GeoSearchResult
            {
                Name = r.Name ?? string.Empty,
                Country = r.Country ?? string.Empty,
                Admin1 = r.Admin1 ?? string.Empty,
                Latitude = r.Latitude,
                Longitude = r.Longitude,
                Timezone = r.Timezone ?? "auto"
            }).ToList();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "City search failed for query {Query}; using built-in city catalog.", query);
            return SearchBuiltInCatalog(query);
        }
    }

    public static string DescribeWmoCode(int code) => code switch
    {
        0 => "Clear Sky",
        1 => "Mainly Clear",
        2 => "Partly Cloudy",
        3 => "Overcast",
        45 => "Fog",
        48 => "Rime Fog",
        51 => "Light Drizzle",
        53 => "Moderate Drizzle",
        55 => "Dense Drizzle",
        56 or 57 => "Freezing Drizzle",
        61 => "Light Rain",
        63 => "Moderate Rain",
        65 => "Heavy Rain",
        66 or 67 => "Freezing Rain",
        71 => "Light Snow",
        73 => "Moderate Snow",
        75 => "Heavy Snow",
        77 => "Snow Grains",
        80 => "Light Showers",
        81 => "Moderate Showers",
        82 => "Violent Showers",
        85 or 86 => "Snow Showers",
        95 => "Thunderstorm",
        96 or 99 => "Thunderstorm with Hail",
        _ => "Variable Conditions"
    };

    private static async Task<HttpResponseMessage?> SafeGetAsync(HttpClient client, string url, CancellationToken ct)
    {
        try
        {
            return await client.GetAsync(url, ct);
        }
        catch
        {
            return null;
        }
    }

    private static WeatherSnapshot MapToSnapshot(
        SavedLocation location,
        OpenMeteoForecastResponse forecast,
        AirQualityInfo airQuality)
    {
        var current = forecast.Current!;
        var hourlyPoints = new List<HourlyPoint>();

        var nowTime = DateTime.TryParse(current.Time, out var parsedCurrent) ? parsedCurrent : DateTime.Now;
        var currentPrecipProb = 0;
        var currentUv = 0.0;
        var currentVisibilityKm = 10.0;

        if (forecast.Hourly?.Time is { Count: > 0 } times)
        {
            var startIndex = 0;
            for (var i = 0; i < times.Count; i++)
            {
                if (DateTime.TryParse(times[i], out var t) && t >= nowTime.AddMinutes(-30))
                {
                    startIndex = i;
                    break;
                }
            }

            currentPrecipProb = GetIntAt(forecast.Hourly.PrecipitationProbability, startIndex);
            currentUv = GetDoubleAt(forecast.Hourly.UvIndex, startIndex);
            var visMeters = GetDoubleAt(forecast.Hourly.Visibility, startIndex, 10000);
            currentVisibilityKm = Math.Round(visMeters / 1000.0, 1);

            for (var i = startIndex; i < Math.Min(times.Count, startIndex + 24); i++)
            {
                if (!DateTime.TryParse(times[i], out var t)) continue;
                hourlyPoints.Add(new HourlyPoint
                {
                    Time = t,
                    TemperatureC = GetDoubleAt(forecast.Hourly.Temperature2m, i),
                    PrecipitationProbability = GetIntAt(forecast.Hourly.PrecipitationProbability, i),
                    WeatherCode = GetIntAt(forecast.Hourly.WeatherCode, i),
                    WindSpeedKmh = GetDoubleAt(forecast.Hourly.WindSpeed10m, i),
                    UvIndex = GetDoubleAt(forecast.Hourly.UvIndex, i),
                    IsDay = GetIntAt(forecast.Hourly.IsDay, i, 1) == 1
                });
            }
        }

        var dailyPoints = new List<DailyPoint>();
        if (forecast.Daily?.Time is { Count: > 0 } dTimes)
        {
            for (var i = 0; i < dTimes.Count; i++)
            {
                if (!DateOnly.TryParse(dTimes[i], out var d)) continue;
                var code = GetIntAt(forecast.Daily.WeatherCode, i);
                dailyPoints.Add(new DailyPoint
                {
                    Date = d,
                    WeatherCode = code,
                    ConditionLabel = DescribeWmoCode(code),
                    TempMaxC = GetDoubleAt(forecast.Daily.Temperature2mMax, i),
                    TempMinC = GetDoubleAt(forecast.Daily.Temperature2mMin, i),
                    PrecipitationProbabilityMax = GetIntAt(forecast.Daily.PrecipitationProbabilityMax, i),
                    UvIndexMax = GetDoubleAt(forecast.Daily.UvIndexMax, i),
                    WindSpeedMaxKmh = GetDoubleAt(forecast.Daily.WindSpeed10mMax, i),
                    SunriseIso = GetStringAt(forecast.Daily.Sunrise, i),
                    SunsetIso = GetStringAt(forecast.Daily.Sunset, i)
                });
            }
        }

        return new WeatherSnapshot
        {
            LocationName = location.Name,
            Country = location.Country,
            Latitude = location.Latitude,
            Longitude = location.Longitude,
            Timezone = forecast.Timezone ?? location.Timezone,
            FetchedAtUtc = DateTime.UtcNow,
            IsOfflineDemo = false,
            AirQuality = airQuality,
            Current = new CurrentConditions
            {
                TemperatureC = Math.Round(current.Temperature2m, 1),
                FeelsLikeC = Math.Round(current.ApparentTemperature, 1),
                RelativeHumidity = (int)Math.Round(current.RelativeHumidity2m),
                WindSpeedKmh = Math.Round(current.WindSpeed10m, 1),
                WindDirectionDegrees = (int)Math.Round(current.WindDirection10m),
                WindGustsKmh = Math.Round(current.WindGusts10m, 1),
                PressureHpa = Math.Round(current.SurfacePressure, 1),
                PrecipitationMm = Math.Round(current.Precipitation, 1),
                PrecipitationProbability = currentPrecipProb,
                CloudCoverPercent = (int)Math.Round(current.CloudCover),
                VisibilityKm = currentVisibilityKm,
                UvIndex = Math.Round(currentUv, 1),
                WeatherCode = current.WeatherCode,
                IsDay = current.IsDay == 1,
                ConditionLabel = DescribeWmoCode(current.WeatherCode),
                SunriseIso = dailyPoints.FirstOrDefault()?.SunriseIso ?? string.Empty,
                SunsetIso = dailyPoints.FirstOrDefault()?.SunsetIso ?? string.Empty
            },
            Hourly = hourlyPoints,
            Daily = dailyPoints
        };
    }

    private static WeatherSnapshot BuildFallbackSnapshot(SavedLocation location)
    {
        var seed = Math.Abs(HashCode.Combine(location.Name, DateTime.UtcNow.DayOfYear));
        var isTropical = Math.Abs(location.Latitude) < 23.5;
        var baseTemp = isTropical ? 31.5 : (Math.Abs(location.Latitude) > 48 ? 11.5 : 19.5);
        var weatherCodes = isTropical ? new[] { 1, 2, 80, 95 } : new[] { 0, 2, 3, 61, 45 };
        var code = weatherCodes[seed % weatherCodes.Length];
        var now = DateTime.Now;
        var isDay = now.Hour is >= 6 and < 19;

        var hourly = Enumerable.Range(0, 24).Select(offset =>
        {
            var t = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0).AddHours(offset);
            var wave = Math.Sin((t.Hour - 8) / 24.0 * Math.PI * 2) * 3.5;
            return new HourlyPoint
            {
                Time = t,
                TemperatureC = Math.Round(baseTemp + wave, 1),
                PrecipitationProbability = code >= 60 ? 65 : 20 + (offset * 7 % 35),
                WeatherCode = offset % 5 == 0 ? code : (code >= 60 ? 61 : 2),
                WindSpeedKmh = Math.Round(12 + (offset % 6) * 2.1, 1),
                UvIndex = t.Hour is >= 9 and <= 16 ? Math.Round(isTropical ? 9.2 : 5.4, 1) : 0.4,
                IsDay = t.Hour is >= 6 and < 19
            };
        }).ToList();

        var daily = Enumerable.Range(0, 7).Select(offset =>
        {
            var d = DateOnly.FromDateTime(now.AddDays(offset));
            var dCode = weatherCodes[(seed + offset) % weatherCodes.Length];
            return new DailyPoint
            {
                Date = d,
                WeatherCode = dCode,
                ConditionLabel = DescribeWmoCode(dCode),
                TempMaxC = Math.Round(baseTemp + 3.2 + (offset % 3) * 0.8, 1),
                TempMinC = Math.Round(baseTemp - 5.1 + (offset % 2) * 0.7, 1),
                PrecipitationProbabilityMax = dCode >= 60 ? 75 : 25,
                UvIndexMax = isTropical ? 10.0 : 5.8,
                WindSpeedMaxKmh = 18 + (offset % 4) * 4,
                SunriseIso = $"{d:yyyy-MM-dd}T06:04",
                SunsetIso = $"{d:yyyy-MM-dd}T17:48"
            };
        }).ToList();

        return new WeatherSnapshot
        {
            LocationName = location.Name,
            Country = location.Country,
            Latitude = location.Latitude,
            Longitude = location.Longitude,
            Timezone = location.Timezone,
            FetchedAtUtc = DateTime.UtcNow,
            IsOfflineDemo = true,
            AirQuality = new AirQualityInfo { UsAqi = isTropical ? 58 : 28, Pm25 = isTropical ? 15.6 : 6.8, Pm10 = isTropical ? 26.4 : 12.1 },
            Current = new CurrentConditions
            {
                TemperatureC = Math.Round(baseTemp + 2.6, 1),
                FeelsLikeC = Math.Round(baseTemp + (isTropical ? 5.8 : 1.1), 1),
                RelativeHumidity = isTropical ? 76 : 62,
                WindSpeedKmh = 16.4,
                WindDirectionDegrees = 115,
                WindGustsKmh = 27.0,
                PressureHpa = 1011.4,
                PrecipitationMm = code >= 60 ? 2.4 : 0.0,
                PrecipitationProbability = code >= 60 ? 72 : 24,
                CloudCoverPercent = code == 0 ? 12 : 64,
                VisibilityKm = code == 45 ? 1.8 : 10.0,
                UvIndex = isDay ? (isTropical ? 8.6 : 4.2) : 0.0,
                WeatherCode = code,
                IsDay = isDay,
                ConditionLabel = DescribeWmoCode(code),
                SunriseIso = daily[0].SunriseIso,
                SunsetIso = daily[0].SunsetIso
            },
            Hourly = hourly,
            Daily = daily
        };
    }

    private static List<GeoSearchResult> SearchBuiltInCatalog(string query)
    {
        var catalog = new List<GeoSearchResult>
        {
            new() { Name = "Manila", Country = "Philippines", Admin1 = "Metro Manila", Latitude = 14.5995, Longitude = 120.9842, Timezone = "Asia/Manila" },
            new() { Name = "Cebu City", Country = "Philippines", Admin1 = "Central Visayas", Latitude = 10.3157, Longitude = 123.8854, Timezone = "Asia/Manila" },
            new() { Name = "Davao City", Country = "Philippines", Admin1 = "Davao Region", Latitude = 7.1907, Longitude = 125.4553, Timezone = "Asia/Manila" },
            new() { Name = "Baguio", Country = "Philippines", Admin1 = "Cordillera", Latitude = 16.4023, Longitude = 120.5960, Timezone = "Asia/Manila" },
            new() { Name = "Tokyo", Country = "Japan", Admin1 = "Tokyo", Latitude = 35.6762, Longitude = 139.6503, Timezone = "Asia/Tokyo" },
            new() { Name = "Seoul", Country = "South Korea", Admin1 = "Seoul", Latitude = 37.5665, Longitude = 126.9780, Timezone = "Asia/Seoul" },
            new() { Name = "Singapore", Country = "Singapore", Admin1 = "Central", Latitude = 1.3521, Longitude = 103.8198, Timezone = "Asia/Singapore" },
            new() { Name = "London", Country = "United Kingdom", Admin1 = "England", Latitude = 51.5072, Longitude = -0.1276, Timezone = "Europe/London" },
            new() { Name = "New York", Country = "United States", Admin1 = "New York", Latitude = 40.7128, Longitude = -74.0060, Timezone = "America/New_York" },
            new() { Name = "Reykjavik", Country = "Iceland", Admin1 = "Capital Region", Latitude = 64.1466, Longitude = -21.9426, Timezone = "Atlantic/Reykjavik" },
            new() { Name = "Sydney", Country = "Australia", Admin1 = "New South Wales", Latitude = -33.8688, Longitude = 151.2093, Timezone = "Australia/Sydney" }
        };

        return catalog
            .Where(c => c.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        c.Country.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Take(6)
            .ToList();
    }

    private static double GetDoubleAt(List<double?>? list, int index, double fallback = 0)
        => list is not null && index < list.Count && list[index].HasValue ? list[index]!.Value : fallback;

    private static int GetIntAt(List<int?>? list, int index, int fallback = 0)
        => list is not null && index < list.Count && list[index].HasValue ? list[index]!.Value : fallback;

    private static string GetStringAt(List<string>? list, int index)
        => list is not null && index < list.Count ? list[index] : string.Empty;

    private sealed class OpenMeteoForecastResponse
    {
        public string? Timezone { get; set; }
        public OpenMeteoCurrent? Current { get; set; }
        public OpenMeteoHourly? Hourly { get; set; }
        public OpenMeteoDaily? Daily { get; set; }
    }

    private sealed class OpenMeteoCurrent
    {
        public string Time { get; set; } = string.Empty;
        [JsonPropertyName("temperature_2m")] public double Temperature2m { get; set; }
        [JsonPropertyName("relative_humidity_2m")] public double RelativeHumidity2m { get; set; }
        [JsonPropertyName("apparent_temperature")] public double ApparentTemperature { get; set; }
        [JsonPropertyName("is_day")] public int IsDay { get; set; }
        public double Precipitation { get; set; }
        [JsonPropertyName("weather_code")] public int WeatherCode { get; set; }
        [JsonPropertyName("cloud_cover")] public double CloudCover { get; set; }
        [JsonPropertyName("surface_pressure")] public double SurfacePressure { get; set; }
        [JsonPropertyName("wind_speed_10m")] public double WindSpeed10m { get; set; }
        [JsonPropertyName("wind_direction_10m")] public double WindDirection10m { get; set; }
        [JsonPropertyName("wind_gusts_10m")] public double WindGusts10m { get; set; }
    }

    private sealed class OpenMeteoHourly
    {
        public List<string>? Time { get; set; }
        [JsonPropertyName("temperature_2m")] public List<double?>? Temperature2m { get; set; }
        [JsonPropertyName("precipitation_probability")] public List<int?>? PrecipitationProbability { get; set; }
        [JsonPropertyName("weather_code")] public List<int?>? WeatherCode { get; set; }
        [JsonPropertyName("wind_speed_10m")] public List<double?>? WindSpeed10m { get; set; }
        [JsonPropertyName("uv_index")] public List<double?>? UvIndex { get; set; }
        public List<double?>? Visibility { get; set; }
        [JsonPropertyName("is_day")] public List<int?>? IsDay { get; set; }
    }

    private sealed class OpenMeteoDaily
    {
        public List<string>? Time { get; set; }
        [JsonPropertyName("weather_code")] public List<int?>? WeatherCode { get; set; }
        [JsonPropertyName("temperature_2m_max")] public List<double?>? Temperature2mMax { get; set; }
        [JsonPropertyName("temperature_2m_min")] public List<double?>? Temperature2mMin { get; set; }
        public List<string>? Sunrise { get; set; }
        public List<string>? Sunset { get; set; }
        [JsonPropertyName("uv_index_max")] public List<double?>? UvIndexMax { get; set; }
        [JsonPropertyName("precipitation_probability_max")] public List<int?>? PrecipitationProbabilityMax { get; set; }
        [JsonPropertyName("wind_speed_10m_max")] public List<double?>? WindSpeed10mMax { get; set; }
    }

    private sealed class OpenMeteoAirQualityResponse
    {
        public OpenMeteoAirQualityCurrent? Current { get; set; }
    }

    private sealed class OpenMeteoAirQualityCurrent
    {
        [JsonPropertyName("us_aqi")] public double? UsAqi { get; set; }
        [JsonPropertyName("pm2_5")] public double? Pm25 { get; set; }
        public double? Pm10 { get; set; }
    }

    private sealed class OpenMeteoGeocodingResponse
    {
        public List<OpenMeteoGeoItem>? Results { get; set; }
    }

    private sealed class OpenMeteoGeoItem
    {
        public string? Name { get; set; }
        public string? Country { get; set; }
        public string? Admin1 { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public string? Timezone { get; set; }
    }
}
