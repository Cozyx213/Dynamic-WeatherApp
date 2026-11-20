using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace DynamicWeatherApp.Data.Models;

[Table("user_preferences")]
public class UserPreference : BaseModel
{
    [PrimaryKey("id", false)]
    public long Id { get; set; }

    [Column("temperature_unit")]
    public string TemperatureUnit { get; set; } = "C";

    [Column("wind_unit")]
    public string WindUnit { get; set; } = "kmh";

    [Column("animations_enabled")]
    public bool AnimationsEnabled { get; set; } = true;

    [Column("theme_override")]
    public string ThemeOverride { get; set; } = "auto";

    [Column("updated_at")]
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
