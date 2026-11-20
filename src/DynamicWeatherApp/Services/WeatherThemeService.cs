using DynamicWeatherApp.Models;

namespace DynamicWeatherApp.Services;

public static class WeatherThemeService
{
    public static readonly IReadOnlyList<WeatherThemeProfile> AllThemes =
    [
        new("clear-day", "Sunlit Sky", "theme-clear-day", "sun", "#F59E0B", "☀"),
        new("clear-night", "Starlit Night", "theme-clear-night", "stars", "#818CF8", "☾"),
        new("partly-cloudy", "Partly Cloudy", "theme-partly-cloudy", "clouds", "#38BDF8", "⛅"),
        new("overcast", "Overcast Slate", "theme-overcast", "clouds", "#94A3B8", "☁"),
        new("rain", "Rain Shower", "theme-rain", "rain", "#38BDF8", "🌧"),
        new("storm", "Thunderstorm", "theme-storm", "storm", "#A78BFA", "⛈"),
        new("snow", "Snowfall", "theme-snow", "snow", "#E0F2FE", "❄"),
        new("fog", "Coastal Mist", "theme-fog", "fog", "#CBD5E1", "🌫")
    ];

    public static WeatherThemeProfile Resolve(int weatherCode, bool isDay, string? themeOverride = null)
    {
        if (!string.IsNullOrWhiteSpace(themeOverride) &&
            !themeOverride.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            var matched = AllThemes.FirstOrDefault(t =>
                t.Key.Equals(themeOverride, StringComparison.OrdinalIgnoreCase));
            if (matched is not null) return matched;
        }

        var key = weatherCode switch
        {
            95 or 96 or 99 => "storm",
            71 or 73 or 75 or 77 or 85 or 86 => "snow",
            51 or 53 or 55 or 56 or 57 or 61 or 63 or 65 or 66 or 67 or 80 or 81 or 82 => "rain",
            45 or 48 => "fog",
            3 => "overcast",
            2 => "partly-cloudy",
            0 or 1 => isDay ? "clear-day" : "clear-night",
            _ => isDay ? "partly-cloudy" : "clear-night"
        };

        return AllThemes.First(t => t.Key == key);
    }

    public static string GetIconForCode(int weatherCode, bool isDay = true) => weatherCode switch
    {
        0 or 1 => isDay ? "☀" : "☾",
        2 => isDay ? "⛅" : "☁",
        3 => "☁",
        45 or 48 => "🌫",
        51 or 53 or 55 or 56 or 57 => "🌦",
        61 or 63 or 65 or 66 or 67 or 80 or 81 or 82 => "🌧",
        71 or 73 or 75 or 77 or 85 or 86 => "❄",
        95 or 96 or 99 => "⛈",
        _ => "⛅"
    };
}
