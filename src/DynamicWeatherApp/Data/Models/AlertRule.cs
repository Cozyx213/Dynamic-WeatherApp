using System.ComponentModel.DataAnnotations;

namespace DynamicWeatherApp.Data.Models;

public enum AlertMetric
{
    Temperature,
    FeelsLike,
    RainProbability,
    WindSpeed,
    UvIndex,
    Humidity
}

public enum ComparisonOperator
{
    GreaterOrEqual,
    LessOrEqual
}

public enum AlertSeverity
{
    Info,
    Warning,
    Critical
}

public class AlertRule
{
    public int Id { get; set; }
    public int SavedLocationId { get; set; }
    public SavedLocation? SavedLocation { get; set; }

    [Required, MaxLength(140)]
    public string Label { get; set; } = string.Empty;

    public AlertMetric Metric { get; set; } = AlertMetric.Temperature;
    public ComparisonOperator Operator { get; set; } = ComparisonOperator.GreaterOrEqual;
    public double Threshold { get; set; } = 35;
    public AlertSeverity Severity { get; set; } = AlertSeverity.Warning;
    public bool IsEnabled { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastTriggeredAtUtc { get; set; }
}
