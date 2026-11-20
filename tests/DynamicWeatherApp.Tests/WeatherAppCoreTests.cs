using DynamicWeatherApp.Data;
using DynamicWeatherApp.Data.Models;
using DynamicWeatherApp.Models;
using DynamicWeatherApp.Services;

namespace DynamicWeatherApp.Tests;

public class WeatherAppCoreTests
{
    [Fact]
    public void SupabaseConfigHelper_DetectsPlaceholderAndValidConfig()
    {
        Assert.False(SupabaseConfigHelper.IsConfigured(
            "https://sqgtwwlusvzitdeekwlf.supabase.co",
            "sb_publishable_YOUR_PUBLISHABLE_KEY"));

        Assert.False(SupabaseConfigHelper.IsConfigured("", "sb_publishable_abc123"));

        Assert.True(SupabaseConfigHelper.IsConfigured(
            "https://sqgtwwlusvzitdeekwlf.supabase.co",
            "sb_publishable_real_example_key_123"));
    }

    [Fact]
    public void EnvFileLoader_ParsesEnvLinesCorrectly()
    {
        Assert.Null(EnvFileLoader.ParseLine("# comment line"));
        Assert.Null(EnvFileLoader.ParseLine("   "));

        var parsed = EnvFileLoader.ParseLine("SUPABASE_URL=\"https://sqgtwwlusvzitdeekwlf.supabase.co\"");
        Assert.NotNull(parsed);
        Assert.Equal("SUPABASE_URL", parsed.Value.Key);
        Assert.Equal("https://sqgtwwlusvzitdeekwlf.supabase.co", parsed.Value.Value);
    }

    [Fact]
    public void WeatherToolsCalculator_ComputesHeatIndexAndWindChill()
    {
        var hot = WeatherToolsCalculator.CalculateFeelsLike(35, 75, 10);
        Assert.Equal("Heat Index", hot.Mode);
        Assert.True(hot.ApparentTempC > 40);

        var cold = WeatherToolsCalculator.CalculateFeelsLike(2, 50, 30);
        Assert.Equal("Wind Chill", cold.Mode);
        Assert.True(cold.ApparentTempC < 2);
    }

    [Fact]
    public void WeatherToolsCalculator_ComputesDewPointAndUvSafety()
    {
        var dew = WeatherToolsCalculator.CalculateDewPoint(32, 75);
        Assert.InRange(dew.DewPointC, 26.0, 28.0);
        Assert.Equal("Oppressive", dew.ComfortLevel);

        var uv = WeatherToolsCalculator.CalculateUvSafety(9.5, 2);
        Assert.Equal("Very High", uv.RiskCategory);
        Assert.True(uv.SafeMinutes <= 30);
    }

    [Fact]
    public void WeatherThemeService_ResolvesLiveAndOverrideThemes()
    {
        Assert.Equal("clear-day", WeatherThemeService.Resolve(0, isDay: true).Key);
        Assert.Equal("clear-night", WeatherThemeService.Resolve(0, isDay: false).Key);
        Assert.Equal("storm", WeatherThemeService.Resolve(95, isDay: true).Key);
        Assert.Equal("snow", WeatherThemeService.Resolve(73, isDay: true).Key);
        Assert.Equal("rain", WeatherThemeService.Resolve(0, isDay: true, themeOverride: "rain").Key);
    }

    [Fact]
    public void AlertEvaluationService_EvaluatesSystemAndCustomRules()
    {
        var snapshot = new WeatherSnapshot
        {
            LocationName = "Cebu City",
            Current = new CurrentConditions
            {
                TemperatureC = 36.2,
                FeelsLikeC = 41.0,
                PrecipitationProbability = 80,
                UvIndex = 9.0,
                WeatherCode = 95,
                ConditionLabel = "Thunderstorm"
            }
        };

        var rules = new List<AlertRule>
        {
            new()
            {
                Id = 1,
                SavedLocationId = 10,
                Label = "Custom Hot Day",
                Metric = AlertMetric.Temperature,
                Operator = ComparisonOperator.GreaterOrEqual,
                Threshold = 35,
                Severity = AlertSeverity.Warning,
                IsEnabled = true
            },
            new()
            {
                Id = 2,
                SavedLocationId = 10,
                Label = "Paused Rule",
                Metric = AlertMetric.Temperature,
                Operator = ComparisonOperator.GreaterOrEqual,
                Threshold = 20,
                Severity = AlertSeverity.Info,
                IsEnabled = false
            }
        };

        var active = AlertEvaluationService.Evaluate(snapshot, locationId: 10, rules);

        Assert.Contains(active, a => a.Title == "Thunderstorm Warning" && a.Severity == AlertSeverity.Critical);
        Assert.Contains(active, a => a.Title == "Extreme Heat Warning");
        Assert.Contains(active, a => a.Title == "Custom Hot Day" && a.Source == "Custom");
        Assert.DoesNotContain(active, a => a.Title == "Paused Rule");
    }
}
