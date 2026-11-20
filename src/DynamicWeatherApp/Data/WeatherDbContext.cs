using DynamicWeatherApp.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace DynamicWeatherApp.Data;

public class WeatherDbContext(DbContextOptions<WeatherDbContext> options) : DbContext(options)
{
    public DbSet<SavedLocation> SavedLocations => Set<SavedLocation>();
    public DbSet<AlertRule> AlertRules => Set<AlertRule>();
    public DbSet<AlertLog> AlertLogs => Set<AlertLog>();
    public DbSet<UserPreference> UserPreferences => Set<UserPreference>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<SavedLocation>(entity =>
        {
            entity.ToTable("saved_locations");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Latitude, e.Longitude });
        });

        modelBuilder.Entity<AlertRule>(entity =>
        {
            entity.ToTable("alert_rules");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Metric).HasConversion<string>().HasMaxLength(32);
            entity.Property(e => e.Operator).HasConversion<string>().HasMaxLength(32);
            entity.Property(e => e.Severity).HasConversion<string>().HasMaxLength(16);
            entity.HasOne(e => e.SavedLocation)
                .WithMany(l => l.AlertRules)
                .HasForeignKey(e => e.SavedLocationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AlertLog>(entity =>
        {
            entity.ToTable("alert_logs");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Severity).HasConversion<string>().HasMaxLength(16);
            entity.HasIndex(e => e.TriggeredAtUtc);
            entity.HasOne(e => e.SavedLocation)
                .WithMany(l => l.AlertLogs)
                .HasForeignKey(e => e.SavedLocationId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<UserPreference>(entity =>
        {
            entity.ToTable("user_preferences");
            entity.HasKey(e => e.Id);
        });
    }
}
