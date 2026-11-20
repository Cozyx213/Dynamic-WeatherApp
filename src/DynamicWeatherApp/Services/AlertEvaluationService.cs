using DynamicWeatherApp.Data.Models;
using DynamicWeatherApp.Models;

namespace DynamicWeatherApp.Services;

public static class AlertEvaluationService
{
    public static List<ActiveWeatherAlert> Evaluate(
        WeatherSnapshot snapshot,
        long? locationId,
        IEnumerable<AlertRule> rules)
    {
        var alerts = new List<ActiveWeatherAlert>();
        var current = snapshot.Current;

        // 1. Automatic meteorological advisories
        if (current.WeatherCode is 95 or 96 or 99)
        {
            alerts.Add(new ActiveWeatherAlert
            {
                RuleKey = $"sys:storm:{snapshot.LocationName}",
                Title = "Thunderstorm Warning",
                Message = $"Active thunderstorm conditions ({current.ConditionLabel}) detected in {snapshot.LocationName}. Seek indoor shelter and avoid open areas.",
                Severity = AlertSeverity.Critical,
                Source = "System",
                MetricReadout = current.ConditionLabel
            });
        }

        if (current.FeelsLikeC >= 38 || current.TemperatureC >= 38)
        {
            alerts.Add(new ActiveWeatherAlert
            {
                RuleKey = $"sys:extreme-heat:{snapshot.LocationName}",
                Title = "Extreme Heat Warning",
                Message = $"Feels-like temperature has reached {current.FeelsLikeC:0.0}°C in {snapshot.LocationName}. Hydrate frequently and limit strenuous outdoor activity.",
                Severity = AlertSeverity.Critical,
                Source = "System",
                MetricReadout = $"Feels {current.FeelsLikeC:0.0}°C"
            });
        }
        else if (current.FeelsLikeC >= 34 || current.TemperatureC >= 34)
        {
            alerts.Add(new ActiveWeatherAlert
            {
                RuleKey = $"sys:heat:{snapshot.LocationName}",
                Title = "Heat Advisory",
                Message = $"Warm and humid conditions ({current.FeelsLikeC:0.0}°C feels like) in {snapshot.LocationName}. Take shade breaks and drink water.",
                Severity = AlertSeverity.Warning,
                Source = "System",
                MetricReadout = $"Feels {current.FeelsLikeC:0.0}°C"
            });
        }

        if (current.TemperatureC <= 0)
        {
            alerts.Add(new ActiveWeatherAlert
            {
                RuleKey = $"sys:freeze:{snapshot.LocationName}",
                Title = "Freeze Advisory",
                Message = $"Sub-zero air temperature ({current.TemperatureC:0.0}°C) in {snapshot.LocationName}. Watch for icy roads and protect exposed pipes.",
                Severity = AlertSeverity.Warning,
                Source = "System",
                MetricReadout = $"{current.TemperatureC:0.0}°C"
            });
        }

        if (current.WindSpeedKmh >= 50 || current.WindGustsKmh >= 65)
        {
            alerts.Add(new ActiveWeatherAlert
            {
                RuleKey = $"sys:wind:{snapshot.LocationName}",
                Title = "High Wind Advisory",
                Message = $"Strong winds of {current.WindSpeedKmh:0} km/h (gusts {current.WindGustsKmh:0} km/h) in {snapshot.LocationName}. Secure loose outdoor items.",
                Severity = current.WindGustsKmh >= 80 ? AlertSeverity.Critical : AlertSeverity.Warning,
                Source = "System",
                MetricReadout = $"{current.WindSpeedKmh:0} km/h"
            });
        }

        if (current.UvIndex >= 8)
        {
            alerts.Add(new ActiveWeatherAlert
            {
                RuleKey = $"sys:uv:{snapshot.LocationName}",
                Title = "Very High UV Index",
                Message = $"UV Index is {current.UvIndex:0.0} in {snapshot.LocationName}. Wear SPF 30+ sunscreen, sunglasses, and seek shade around midday.",
                Severity = current.UvIndex >= 11 ? AlertSeverity.Critical : AlertSeverity.Warning,
                Source = "System",
                MetricReadout = $"UV {current.UvIndex:0.0}"
            });
        }

        if (current.PrecipitationProbability >= 75 || current.WeatherCode is 65 or 82)
        {
            alerts.Add(new ActiveWeatherAlert
            {
                RuleKey = $"sys:rain:{snapshot.LocationName}",
                Title = "Heavy Rain Likelihood",
                Message = $"High chance of rainfall ({current.PrecipitationProbability}%) in {snapshot.LocationName}. Expect wet roads and carry rain gear.",
                Severity = AlertSeverity.Info,
                Source = "System",
                MetricReadout = $"{current.PrecipitationProbability}% rain"
            });
        }

        if (snapshot.AirQuality.UsAqi >= 101)
        {
            alerts.Add(new ActiveWeatherAlert
            {
                RuleKey = $"sys:aqi:{snapshot.LocationName}",
                Title = $"Air Quality Alert ({snapshot.AirQuality.Category})",
                Message = $"US AQI is {snapshot.AirQuality.UsAqi} (PM2.5 {snapshot.AirQuality.Pm25:0.0} µg/m³). Sensitive groups should reduce prolonged outdoor exertion.",
                Severity = snapshot.AirQuality.UsAqi >= 151 ? AlertSeverity.Critical : AlertSeverity.Warning,
                Source = "System",
                MetricReadout = $"AQI {snapshot.AirQuality.UsAqi}"
            });
        }

        // 2. User-defined custom rules
        foreach (var rule in rules.Where(r => r.IsEnabled))
        {
            if (locationId.HasValue && rule.SavedLocationId != locationId.Value)
            {
                continue;
            }

            var (actualValue, unit) = ReadMetric(snapshot, rule.Metric);
            var triggered = rule.Operator switch
            {
                ComparisonOperator.GreaterOrEqual => actualValue >= rule.Threshold,
                ComparisonOperator.LessOrEqual => actualValue <= rule.Threshold,
                _ => false
            };

            if (!triggered) continue;

            var opSymbol = rule.Operator == ComparisonOperator.GreaterOrEqual ? "≥" : "≤";
            alerts.Add(new ActiveWeatherAlert
            {
                RuleKey = $"custom:{rule.Id}",
                Title = string.IsNullOrWhiteSpace(rule.Label) ? $"Custom {rule.Metric} Alert" : rule.Label,
                Message = $"{FormatMetricName(rule.Metric)} in {snapshot.LocationName} is {actualValue:0.#}{unit} (rule: {opSymbol} {rule.Threshold:0.#}{unit}).",
                Severity = rule.Severity,
                Source = "Custom",
                MetricReadout = $"{actualValue:0.#}{unit}"
            });
        }

        return alerts
            .OrderByDescending(a => a.Severity)
            .ThenBy(a => a.Source == "Custom" ? 0 : 1)
            .ToList();
    }

    public static (double Value, string Unit) ReadMetric(WeatherSnapshot snapshot, AlertMetric metric) => metric switch
    {
        AlertMetric.Temperature => (snapshot.Current.TemperatureC, "°C"),
        AlertMetric.FeelsLike => (snapshot.Current.FeelsLikeC, "°C"),
        AlertMetric.RainProbability => (snapshot.Current.PrecipitationProbability, "%"),
        AlertMetric.WindSpeed => (snapshot.Current.WindSpeedKmh, " km/h"),
        AlertMetric.UvIndex => (snapshot.Current.UvIndex, " UV"),
        AlertMetric.Humidity => (snapshot.Current.RelativeHumidity, "%"),
        _ => (0, string.Empty)
    };

    public static string FormatMetricName(AlertMetric metric) => metric switch
    {
        AlertMetric.Temperature => "Temperature",
        AlertMetric.FeelsLike => "Feels Like",
        AlertMetric.RainProbability => "Rain Chance",
        AlertMetric.WindSpeed => "Wind Speed",
        AlertMetric.UvIndex => "UV Index",
        AlertMetric.Humidity => "Humidity",
        _ => metric.ToString()
    };
}
