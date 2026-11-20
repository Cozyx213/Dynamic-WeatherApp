using DynamicWeatherApp.Data.Models;

namespace DynamicWeatherApp.Models;

public class WeatherSnapshot
{
    public string LocationName { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string Timezone { get; set; } = "UTC";
    public DateTime FetchedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsOfflineDemo { get; set; }

    public CurrentConditions Current { get; set; } = new();
    public AirQualityInfo AirQuality { get; set; } = new();
    public List<HourlyPoint> Hourly { get; set; } = [];
    public List<DailyPoint> Daily { get; set; } = [];
}

public class CurrentConditions
{
    public double TemperatureC { get; set; }
    public double FeelsLikeC { get; set; }
    public int RelativeHumidity { get; set; }
    public double WindSpeedKmh { get; set; }
    public int WindDirectionDegrees { get; set; }
    public double WindGustsKmh { get; set; }
    public double PressureHpa { get; set; } = 1013;
    public double PrecipitationMm { get; set; }
    public int PrecipitationProbability { get; set; }
    public int CloudCoverPercent { get; set; }
    public double VisibilityKm { get; set; } = 10;
    public double UvIndex { get; set; }
    public int WeatherCode { get; set; }
    public bool IsDay { get; set; } = true;
    public string ConditionLabel { get; set; } = "Clear Sky";
    public string SunriseIso { get; set; } = string.Empty;
    public string SunsetIso { get; set; } = string.Empty;
}

public class AirQualityInfo
{
    public int UsAqi { get; set; } = 32;
    public double Pm25 { get; set; } = 8.4;
    public double Pm10 { get; set; } = 14.2;
    public string Category => UsAqi switch
    {
        <= 50 => "Good",
        <= 100 => "Moderate",
        <= 150 => "Sensitive Groups",
        <= 200 => "Unhealthy",
        <= 300 => "Very Unhealthy",
        _ => "Hazardous"
    };
}

public class HourlyPoint
{
    public DateTime Time { get; set; }
    public double TemperatureC { get; set; }
    public int PrecipitationProbability { get; set; }
    public int WeatherCode { get; set; }
    public double WindSpeedKmh { get; set; }
    public double UvIndex { get; set; }
    public bool IsDay { get; set; } = true;
}

public class DailyPoint
{
    public DateOnly Date { get; set; }
    public int WeatherCode { get; set; }
    public string ConditionLabel { get; set; } = string.Empty;
    public double TempMaxC { get; set; }
    public double TempMinC { get; set; }
    public int PrecipitationProbabilityMax { get; set; }
    public double UvIndexMax { get; set; }
    public double WindSpeedMaxKmh { get; set; }
    public string SunriseIso { get; set; } = string.Empty;
    public string SunsetIso { get; set; } = string.Empty;
}

public class GeoSearchResult
{
    public string Name { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string Admin1 { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string Timezone { get; set; } = "auto";

    public string Subtitle => string.IsNullOrWhiteSpace(Admin1)
        ? Country
        : $"{Admin1}, {Country}";
}

public class ActiveWeatherAlert
{
    public string RuleKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public AlertSeverity Severity { get; set; } = AlertSeverity.Info;
    public string Source { get; set; } = "System";
    public string MetricReadout { get; set; } = string.Empty;
}

public record WeatherThemeProfile(
    string Key,
    string Label,
    string CssClass,
    string ParticleMode,
    string AccentHex,
    string IconGlyph);
