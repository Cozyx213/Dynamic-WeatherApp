using System.ComponentModel.DataAnnotations;

namespace DynamicWeatherApp.Data.Models;

public class SavedLocation
{
    public int Id { get; set; }

    [Required, MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Country { get; set; } = string.Empty;

    [MaxLength(120)]
    public string Admin1 { get; set; } = string.Empty;

    public double Latitude { get; set; }
    public double Longitude { get; set; }

    [MaxLength(80)]
    public string Timezone { get; set; } = "auto";

    public bool IsDefault { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public List<AlertRule> AlertRules { get; set; } = [];
    public List<AlertLog> AlertLogs { get; set; } = [];

    public string DisplayName => string.IsNullOrWhiteSpace(Country)
        ? Name
        : $"{Name}, {Country}";
}
