using Newtonsoft.Json;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace DynamicWeatherApp.Data.Models;

[Table("alert_logs")]
public class AlertLog : BaseModel
{
    [PrimaryKey("id", false)]
    public long Id { get; set; }

    [Column("saved_location_id")]
    public long? SavedLocationId { get; set; }

    [Column("location_name")]
    public string LocationName { get; set; } = string.Empty;

    [Column("title")]
    public string Title { get; set; } = string.Empty;

    [Column("message")]
    public string Message { get; set; } = string.Empty;

    [Column("severity")]
    public string SeverityName { get; set; } = nameof(AlertSeverity.Warning);

    [Column("source")]
    public string Source { get; set; } = "System";

    [Column("rule_key")]
    public string RuleKey { get; set; } = string.Empty;

    [Column("is_acknowledged")]
    public bool IsAcknowledged { get; set; }

    [Column("deleted_at")]
    public DateTime? DeletedAt { get; set; }

    [Column("triggered_at")]
    public DateTime TriggeredAtUtc { get; set; } = DateTime.UtcNow;

    [JsonIgnore]
    public AlertSeverity Severity
    {
        get => Enum.TryParse<AlertSeverity>(SeverityName, out var s) ? s : AlertSeverity.Warning;
        set => SeverityName = value.ToString();
    }
}
