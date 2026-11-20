using System.ComponentModel.DataAnnotations;

namespace DynamicWeatherApp.Data.Models;

public class UserPreference
{
    public int Id { get; set; }

    [MaxLength(8)]
    public string TemperatureUnit { get; set; } = "C";

    [MaxLength(8)]
    public string WindUnit { get; set; } = "kmh";

    public bool AnimationsEnabled { get; set; } = true;

    [MaxLength(32)]
    public string ThemeOverride { get; set; } = "auto";

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
