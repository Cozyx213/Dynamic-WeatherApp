using System.ComponentModel.DataAnnotations;

namespace DynamicWeatherApp.Data.Models;

public class AlertLog
{
    public int Id { get; set; }
    public int? SavedLocationId { get; set; }
    public SavedLocation? SavedLocation { get; set; }

    [Required, MaxLength(140)]
    public string LocationName { get; set; } = string.Empty;

    [Required, MaxLength(160)]
    public string Title { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string Message { get; set; } = string.Empty;

    public AlertSeverity Severity { get; set; } = AlertSeverity.Warning;

    [MaxLength(40)]
    public string Source { get; set; } = "System";

    [MaxLength(160)]
    public string RuleKey { get; set; } = string.Empty;

    public bool IsAcknowledged { get; set; }
    public DateTime TriggeredAtUtc { get; set; } = DateTime.UtcNow;
}
