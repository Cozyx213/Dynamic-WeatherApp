using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace DynamicWeatherApp.Data.Models;

[Table("saved_locations")]
public class SavedLocation : BaseModel
{
    [PrimaryKey("id", false)]
    public long Id { get; set; }

    [Column("name")]
    public string Name { get; set; } = string.Empty;

    [Column("country")]
    public string Country { get; set; } = string.Empty;

    [Column("admin1")]
    public string Admin1 { get; set; } = string.Empty;

    [Column("latitude")]
    public double Latitude { get; set; }

    [Column("longitude")]
    public double Longitude { get; set; }

    [Column("timezone")]
    public string Timezone { get; set; } = "auto";

    [Column("is_default")]
    public bool IsDefault { get; set; }

    [Column("deleted_at")]
    public DateTime? DeletedAt { get; set; }

    [Column("created_at")]
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public string DisplayName => string.IsNullOrWhiteSpace(Country)
        ? Name
        : $"{Name}, {Country}";
}
