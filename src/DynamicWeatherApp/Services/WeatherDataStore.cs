using DynamicWeatherApp.Data;
using DynamicWeatherApp.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace DynamicWeatherApp.Services;

public class WeatherDataStore
{
    private readonly IDbContextFactory<WeatherDbContext>? _dbFactory;
    private readonly ILogger<WeatherDataStore> _logger;
    private readonly SemaphoreSlim _initLock = new(1, 1);

    private bool _initialized;
    private bool _useDatabase;
    private int _nextId = 100;

    private readonly List<SavedLocation> _memoryLocations = [];
    private readonly List<AlertRule> _memoryRules = [];
    private readonly List<AlertLog> _memoryLogs = [];
    private UserPreference _memoryPreference = new()
    {
        Id = 1,
        TemperatureUnit = "C",
        WindUnit = "kmh",
        AnimationsEnabled = true,
        ThemeOverride = "auto"
    };

    public bool IsUsingSupabase => _useDatabase;
    public string StorageLabel => _useDatabase ? "Supabase PostgreSQL" : "Local Memory (Fallback)";
    public string StatusDetail { get; private set; } = "Initializing storage...";

    public WeatherDataStore(
        ILogger<WeatherDataStore> logger,
        IDbContextFactory<WeatherDbContext>? dbFactory = null)
    {
        _logger = logger;
        _dbFactory = dbFactory;
        SeedMemoryDefaults();
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        if (_initialized) return;

        await _initLock.WaitAsync(ct);
        try
        {
            if (_initialized) return;

            if (_dbFactory is null)
            {
                _useDatabase = false;
                StatusDetail = "Set DATABASE_URL or user-secrets with your Supabase password to enable PostgreSQL persistence.";
                _initialized = true;
                return;
            }

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(ct);
                await db.Database.EnsureCreatedAsync(ct);

                if (!await db.SavedLocations.AnyAsync(ct))
                {
                    var starterCities = CreateStarterLocations();
                    db.SavedLocations.AddRange(starterCities);
                    await db.SaveChangesAsync(ct);

                    var defaultCity = starterCities[0];
                    db.AlertRules.AddRange(CreateStarterRules(defaultCity.Id));
                    await db.SaveChangesAsync(ct);
                }

                if (!await db.UserPreferences.AnyAsync(ct))
                {
                    db.UserPreferences.Add(new UserPreference
                    {
                        TemperatureUnit = "C",
                        WindUnit = "kmh",
                        AnimationsEnabled = true,
                        ThemeOverride = "auto"
                    });
                    await db.SaveChangesAsync(ct);
                }

                _useDatabase = true;
                StatusDetail = "Connected to Supabase PostgreSQL.";
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not connect to Supabase PostgreSQL; falling back to local in-memory store.");
                _useDatabase = false;
                StatusDetail = $"Supabase unavailable ({ex.GetType().Name}) — running with local in-memory fallback.";
            }

            _initialized = true;
        }
        finally
        {
            _initLock.Release();
        }
    }

    public async Task<List<SavedLocation>> GetLocationsAsync(CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        if (!_useDatabase || _dbFactory is null)
        {
            return _memoryLocations
                .OrderByDescending(l => l.IsDefault)
                .ThenBy(l => l.Name)
                .ToList();
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.SavedLocations
            .AsNoTracking()
            .OrderByDescending(l => l.IsDefault)
            .ThenBy(l => l.Name)
            .ToListAsync(ct);
    }

    public async Task<SavedLocation> AddOrGetLocationAsync(SavedLocation location, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        if (!_useDatabase || _dbFactory is null)
        {
            var existing = _memoryLocations.FirstOrDefault(l =>
                Math.Abs(l.Latitude - location.Latitude) < 0.05 &&
                Math.Abs(l.Longitude - location.Longitude) < 0.05);
            if (existing is not null) return existing;

            location.Id = Interlocked.Increment(ref _nextId);
            location.CreatedAtUtc = DateTime.UtcNow;
            if (_memoryLocations.Count == 0) location.IsDefault = true;
            _memoryLocations.Add(location);
            return location;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var existingDb = await db.SavedLocations.FirstOrDefaultAsync(l =>
            Math.Abs(l.Latitude - location.Latitude) < 0.05 &&
            Math.Abs(l.Longitude - location.Longitude) < 0.05, ct);
        if (existingDb is not null) return existingDb;

        location.CreatedAtUtc = DateTime.UtcNow;
        if (!await db.SavedLocations.AnyAsync(ct)) location.IsDefault = true;
        db.SavedLocations.Add(location);
        await db.SaveChangesAsync(ct);
        return location;
    }

    public async Task SetDefaultLocationAsync(int locationId, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        if (!_useDatabase || _dbFactory is null)
        {
            foreach (var loc in _memoryLocations)
            {
                loc.IsDefault = loc.Id == locationId;
            }
            return;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var all = await db.SavedLocations.ToListAsync(ct);
        foreach (var loc in all)
        {
            loc.IsDefault = loc.Id == locationId;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteLocationAsync(int locationId, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        if (!_useDatabase || _dbFactory is null)
        {
            _memoryLocations.RemoveAll(l => l.Id == locationId);
            _memoryRules.RemoveAll(r => r.SavedLocationId == locationId);
            if (_memoryLocations.Count > 0 && !_memoryLocations.Any(l => l.IsDefault))
            {
                _memoryLocations[0].IsDefault = true;
            }
            return;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var entity = await db.SavedLocations.FindAsync([locationId], ct);
        if (entity is null) return;
        db.SavedLocations.Remove(entity);
        await db.SaveChangesAsync(ct);

        if (!await db.SavedLocations.AnyAsync(l => l.IsDefault, ct))
        {
            var first = await db.SavedLocations.FirstOrDefaultAsync(ct);
            if (first is not null)
            {
                first.IsDefault = true;
                await db.SaveChangesAsync(ct);
            }
        }
    }

    public async Task<List<AlertRule>> GetAlertRulesAsync(CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        if (!_useDatabase || _dbFactory is null)
        {
            foreach (var rule in _memoryRules)
            {
                rule.SavedLocation = _memoryLocations.FirstOrDefault(l => l.Id == rule.SavedLocationId);
            }
            return _memoryRules.OrderByDescending(r => r.CreatedAtUtc).ToList();
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.AlertRules
            .AsNoTracking()
            .Include(r => r.SavedLocation)
            .OrderByDescending(r => r.CreatedAtUtc)
            .ToListAsync(ct);
    }

    public async Task<AlertRule> AddAlertRuleAsync(AlertRule rule, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        rule.CreatedAtUtc = DateTime.UtcNow;

        if (!_useDatabase || _dbFactory is null)
        {
            rule.Id = Interlocked.Increment(ref _nextId);
            rule.SavedLocation = _memoryLocations.FirstOrDefault(l => l.Id == rule.SavedLocationId);
            _memoryRules.Add(rule);
            return rule;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        db.AlertRules.Add(rule);
        await db.SaveChangesAsync(ct);
        return rule;
    }

    public async Task ToggleAlertRuleAsync(int ruleId, bool enabled, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        if (!_useDatabase || _dbFactory is null)
        {
            var rule = _memoryRules.FirstOrDefault(r => r.Id == ruleId);
            if (rule is not null) rule.IsEnabled = enabled;
            return;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var entity = await db.AlertRules.FindAsync([ruleId], ct);
        if (entity is null) return;
        entity.IsEnabled = enabled;
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAlertRuleAsync(int ruleId, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        if (!_useDatabase || _dbFactory is null)
        {
            _memoryRules.RemoveAll(r => r.Id == ruleId);
            return;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var entity = await db.AlertRules.FindAsync([ruleId], ct);
        if (entity is null) return;
        db.AlertRules.Remove(entity);
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<AlertLog>> GetAlertLogsAsync(int take = 50, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        if (!_useDatabase || _dbFactory is null)
        {
            return _memoryLogs
                .OrderByDescending(l => l.TriggeredAtUtc)
                .Take(take)
                .ToList();
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.AlertLogs
            .AsNoTracking()
            .OrderByDescending(l => l.TriggeredAtUtc)
            .Take(take)
            .ToListAsync(ct);
    }

    public async Task RecordAlertLogIfNewAsync(AlertLog log, TimeSpan cooldown, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        var cutoff = DateTime.UtcNow - cooldown;

        if (!_useDatabase || _dbFactory is null)
        {
            var exists = _memoryLogs.Any(l => l.RuleKey == log.RuleKey && l.TriggeredAtUtc >= cutoff);
            if (exists) return;

            log.Id = Interlocked.Increment(ref _nextId);
            log.TriggeredAtUtc = DateTime.UtcNow;
            _memoryLogs.Insert(0, log);
            return;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var existsDb = await db.AlertLogs.AnyAsync(l => l.RuleKey == log.RuleKey && l.TriggeredAtUtc >= cutoff, ct);
        if (existsDb) return;

        log.TriggeredAtUtc = DateTime.UtcNow;
        db.AlertLogs.Add(log);
        await db.SaveChangesAsync(ct);
    }

    public async Task AcknowledgeAlertLogAsync(int logId, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        if (!_useDatabase || _dbFactory is null)
        {
            var log = _memoryLogs.FirstOrDefault(l => l.Id == logId);
            if (log is not null) log.IsAcknowledged = true;
            return;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var entity = await db.AlertLogs.FindAsync([logId], ct);
        if (entity is null) return;
        entity.IsAcknowledged = true;
        await db.SaveChangesAsync(ct);
    }

    public async Task ClearAcknowledgedLogsAsync(CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        if (!_useDatabase || _dbFactory is null)
        {
            _memoryLogs.RemoveAll(l => l.IsAcknowledged);
            return;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var acked = await db.AlertLogs.Where(l => l.IsAcknowledged).ToListAsync(ct);
        if (acked.Count == 0) return;
        db.AlertLogs.RemoveRange(acked);
        await db.SaveChangesAsync(ct);
    }

    public async Task<UserPreference> GetPreferenceAsync(CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        if (!_useDatabase || _dbFactory is null)
        {
            return _memoryPreference;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var pref = await db.UserPreferences.AsNoTracking().FirstOrDefaultAsync(ct);
        return pref ?? _memoryPreference;
    }

    public async Task SavePreferenceAsync(UserPreference preference, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        preference.UpdatedAtUtc = DateTime.UtcNow;
        _memoryPreference = preference;

        if (!_useDatabase || _dbFactory is null) return;

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var existing = await db.UserPreferences.FirstOrDefaultAsync(ct);
        if (existing is null)
        {
            db.UserPreferences.Add(preference);
        }
        else
        {
            existing.TemperatureUnit = preference.TemperatureUnit;
            existing.WindUnit = preference.WindUnit;
            existing.AnimationsEnabled = preference.AnimationsEnabled;
            existing.ThemeOverride = preference.ThemeOverride;
            existing.UpdatedAtUtc = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(ct);
    }

    private void SeedMemoryDefaults()
    {
        var starters = CreateStarterLocations();
        for (var i = 0; i < starters.Count; i++)
        {
            starters[i].Id = i + 1;
        }
        _memoryLocations.AddRange(starters);

        var rules = CreateStarterRules(starters[0].Id);
        for (var i = 0; i < rules.Count; i++)
        {
            rules[i].Id = i + 1;
            rules[i].SavedLocation = starters[0];
        }
        _memoryRules.AddRange(rules);
    }

    private static List<SavedLocation> CreateStarterLocations() =>
    [
        new() { Name = "Manila", Country = "Philippines", Admin1 = "Metro Manila", Latitude = 14.5995, Longitude = 120.9842, Timezone = "Asia/Manila", IsDefault = true },
        new() { Name = "Tokyo", Country = "Japan", Admin1 = "Tokyo", Latitude = 35.6762, Longitude = 139.6503, Timezone = "Asia/Tokyo" },
        new() { Name = "London", Country = "United Kingdom", Admin1 = "England", Latitude = 51.5072, Longitude = -0.1276, Timezone = "Europe/London" },
        new() { Name = "New York", Country = "United States", Admin1 = "New York", Latitude = 40.7128, Longitude = -74.0060, Timezone = "America/New_York" }
    ];

    private static List<AlertRule> CreateStarterRules(int defaultLocationId) =>
    [
        new()
        {
            SavedLocationId = defaultLocationId,
            Label = "High Heat Caution",
            Metric = AlertMetric.Temperature,
            Operator = ComparisonOperator.GreaterOrEqual,
            Threshold = 34,
            Severity = AlertSeverity.Warning,
            IsEnabled = true
        },
        new()
        {
            SavedLocationId = defaultLocationId,
            Label = "Umbrella Rain Alert",
            Metric = AlertMetric.RainProbability,
            Operator = ComparisonOperator.GreaterOrEqual,
            Threshold = 60,
            Severity = AlertSeverity.Info,
            IsEnabled = true
        }
    ];
}
