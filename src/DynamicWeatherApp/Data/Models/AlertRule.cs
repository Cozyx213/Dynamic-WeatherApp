using Newtonsoft.Json;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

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

[Table("alert_rules")]
public class AlertRule : BaseModel
{
    [PrimaryKey("id", false)]
    public long Id { get; set; }

    [Column("saved_location_id")]
    public long SavedLocationId { get; set; }

    [Column("label")]
    public string Label { get; set; } = string.Empty;

    [Column("metric")]
    public string MetricName { get; set; } = nameof(AlertMetric.Temperature);

    [Column("operator")]
    public string OperatorName { get; set; } = nameof(ComparisonOperator.GreaterOrEqual);

    [Column("threshold")]
    public double Threshold { get; set; } = 35;

    [Column("severity")]
    public string SeverityName { get; set; } = nameof(AlertSeverity.Warning);

    [Column("is_enabled")]
    public bool IsEnabled { get; set; } = true;

    [Column("deleted_at")]
    public DateTime? DeletedAt { get; set; }

    [Column("created_at")]
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    [JsonIgnore]
    public SavedLocation? SavedLocation { get; set; }

    [JsonIgnore]
    public AlertMetric Metric
    {
        get => Enum.TryParse<AlertMetric>(MetricName, out var m) ? m : AlertMetric.Temperature;
        set => MetricName = value.ToString();
    }

    [JsonIgnore]
    public ComparisonOperator Operator
    {
        get => Enum.TryParse<ComparisonOperator>(OperatorName, out var o) ? o : ComparisonOperator.GreaterOrEqual;
        set => OperatorName = value.ToString();
    }

    [JsonIgnore]
    public AlertSeverity Severity
    {
        get => Enum.TryParse<AlertSeverity>(SeverityName, out var s) ? s : AlertSeverity.Warning;
        set => SeverityName = value.ToString();
    }
}
