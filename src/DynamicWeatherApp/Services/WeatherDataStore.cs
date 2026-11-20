using DynamicWeatherApp.Data.Models;
using static Supabase.Postgrest.Constants;

namespace DynamicWeatherApp.Services;

public class WeatherDataStore
{
    private readonly Supabase.Client? _supabase;
    private readonly ILogger<WeatherDataStore> _logger;
    private readonly SemaphoreSlim _initLock = new(1, 1);

    private bool _initialized;
    private bool _useSupabase;
    private long _nextId = 100;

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

    public bool IsUsingSupabase => _useSupabase;
    public string StorageLabel => _useSupabase ? "Supabase Data API" : "Local Memory (Fallback)";
    public string StatusDetail { get; private set; } = "Initializing storage...";

    public WeatherDataStore(
        ILogger<WeatherDataStore> logger,
        Supabase.Client? supabase = null)
    {
        _logger = logger;
        _supabase = supabase;
        SeedMemoryDefaults();
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        if (_initialized) return;

        await _initLock.WaitAsync(ct);
        try
        {
            if (_initialized) return;

            if (_supabase is null)
            {
                _useSupabase = false;
                StatusDetail = "Set SUPABASE_URL and SUPABASE_KEY in .env (from Supabase Dashboard -> Settings -> API Keys) to connect.";
                _initialized = true;
                return;
            }

            try
            {
                // Single probe request to verify tables, GRANT, and RLS policies
                var probe = await _supabase.From<SavedLocation>()
                    .Where(x => x.DeletedAt == null)
                    .Order(x => x.Id, Ordering.Ascending)
                    .Range(0, 49)
                    .Get(ct);

                _useSupabase = true;
                StatusDetail = $"Connected to Supabase Data API ({probe.Models.Count} active saved locations).";
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Supabase Data API check failed; falling back to local in-memory store.");
                _useSupabase = false;
                StatusDetail = $"Supabase unavailable ({ex.Message}) — run database/schema.sql in Supabase SQL Editor and check .env.";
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
        if (!_useSupabase || _supabase is null)
        {
            return _memoryLocations
                .Where(l => l.DeletedAt == null)
                .OrderByDescending(l => l.IsDefault)
                .ThenBy(l => l.Name)
                .Take(50)
                .ToList();
        }

        var response = await _supabase.From<SavedLocation>()
            .Where(l => l.DeletedAt == null)
            .Order(l => l.IsDefault, Ordering.Descending)
            .Order(l => l.Id, Ordering.Ascending)
            .Range(0, 49)
            .Get(ct);

        return response.Models;
    }

    public async Task<SavedLocation> AddOrGetLocationAsync(SavedLocation location, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        var existingList = await GetLocationsAsync(ct);
        var existing = existingList.FirstOrDefault(l =>
            Math.Abs(l.Latitude - location.Latitude) < 0.05 &&
            Math.Abs(l.Longitude - location.Longitude) < 0.05);
        if (existing is not null) return existing;

        location.IsDefault = existingList.Count == 0;
        location.CreatedAtUtc = DateTime.UtcNow;

        if (!_useSupabase || _supabase is null)
        {
            location.Id = Interlocked.Increment(ref _nextId);
            _memoryLocations.Add(location);
            return location;
        }

        var res = await _supabase.From<SavedLocation>().Insert(location, cancellationToken: ct);
        return res.Models.FirstOrDefault() ?? location;
    }

    public async Task SetDefaultLocationAsync(long locationId, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        if (!_useSupabase || _supabase is null)
        {
            foreach (var loc in _memoryLocations.Where(l => l.DeletedAt == null))
            {
                loc.IsDefault = loc.Id == locationId;
            }
            return;
        }

        await _supabase.From<SavedLocation>()
            .Where(l => l.IsDefault == true)
            .Set(l => l.IsDefault, false)
            .Update(cancellationToken: ct);

        await _supabase.From<SavedLocation>()
            .Where(l => l.Id == locationId)
            .Set(l => l.IsDefault, true)
            .Update(cancellationToken: ct);
    }

    /// <summary>Soft delete: fills in deleted_at instead of removing the row.</summary>
    public async Task SoftDeleteLocationAsync(long locationId, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        var now = DateTime.UtcNow;

        if (!_useSupabase || _supabase is null)
        {
            var loc = _memoryLocations.FirstOrDefault(l => l.Id == locationId);
            if (loc is not null) loc.DeletedAt = now;
            foreach (var rule in _memoryRules.Where(r => r.SavedLocationId == locationId && r.DeletedAt == null))
            {
                rule.DeletedAt = now;
            }
            var remaining = _memoryLocations.Where(l => l.DeletedAt == null).ToList();
            if (remaining.Count > 0 && !remaining.Any(l => l.IsDefault))
            {
                remaining[0].IsDefault = true;
            }
            return;
        }

        await _supabase.From<SavedLocation>()
            .Where(l => l.Id == locationId)
            .Set(l => l.DeletedAt!, now)
            .Set(l => l.IsDefault, false)
            .Update(cancellationToken: ct);

        await _supabase.From<AlertRule>()
            .Where(r => r.SavedLocationId == locationId)
            .Set(r => r.DeletedAt!, now)
            .Update(cancellationToken: ct);
    }

    public async Task<List<AlertRule>> GetAlertRulesAsync(List<SavedLocation>? cachedLocations = null, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        var locations = cachedLocations ?? await GetLocationsAsync(ct);
        var locLookup = locations.ToDictionary(l => l.Id);

        List<AlertRule> rules;
        if (!_useSupabase || _supabase is null)
        {
            rules = _memoryRules
                .Where(r => r.DeletedAt == null)
                .OrderByDescending(r => r.CreatedAtUtc)
                .Take(50)
                .ToList();
        }
        else
        {
            var response = await _supabase.From<AlertRule>()
                .Where(r => r.DeletedAt == null)
                .Order(r => r.CreatedAtUtc, Ordering.Descending)
                .Range(0, 49)
                .Get(ct);
            rules = response.Models;
        }

        foreach (var rule in rules)
        {
            if (locLookup.TryGetValue(rule.SavedLocationId, out var loc))
            {
                rule.SavedLocation = loc;
            }
        }
        return rules;
    }

    public async Task<AlertRule> AddAlertRuleAsync(AlertRule rule, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        rule.CreatedAtUtc = DateTime.UtcNow;

        if (!_useSupabase || _supabase is null)
        {
            rule.Id = Interlocked.Increment(ref _nextId);
            rule.SavedLocation = _memoryLocations.FirstOrDefault(l => l.Id == rule.SavedLocationId && l.DeletedAt == null);
            _memoryRules.Add(rule);
            return rule;
        }

        var res = await _supabase.From<AlertRule>().Insert(rule, cancellationToken: ct);
        return res.Models.FirstOrDefault() ?? rule;
    }

    public async Task UpdateAlertRuleAsync(long ruleId, double threshold, AlertSeverity severity, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        if (!_useSupabase || _supabase is null)
        {
            var rule = _memoryRules.FirstOrDefault(r => r.Id == ruleId && r.DeletedAt == null);
            if (rule is not null)
            {
                rule.Threshold = threshold;
                rule.Severity = severity;
            }
            return;
        }

        await _supabase.From<AlertRule>()
            .Where(r => r.Id == ruleId)
            .Set(r => r.Threshold, threshold)
            .Set(r => r.SeverityName, severity.ToString())
            .Update(cancellationToken: ct);
    }

    public async Task ToggleAlertRuleAsync(long ruleId, bool enabled, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        if (!_useSupabase || _supabase is null)
        {
            var rule = _memoryRules.FirstOrDefault(r => r.Id == ruleId && r.DeletedAt == null);
            if (rule is not null) rule.IsEnabled = enabled;
            return;
        }

        await _supabase.From<AlertRule>()
            .Where(r => r.Id == ruleId)
            .Set(r => r.IsEnabled, enabled)
            .Update(cancellationToken: ct);
    }

    /// <summary>Soft delete: fills in deleted_at instead of removing the row.</summary>
    public async Task SoftDeleteAlertRuleAsync(long ruleId, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        var now = DateTime.UtcNow;

        if (!_useSupabase || _supabase is null)
        {
            var rule = _memoryRules.FirstOrDefault(r => r.Id == ruleId);
            if (rule is not null) rule.DeletedAt = now;
            return;
        }

        await _supabase.From<AlertRule>()
            .Where(r => r.Id == ruleId)
            .Set(r => r.DeletedAt!, now)
            .Update(cancellationToken: ct);
    }

    public async Task<List<AlertLog>> GetAlertLogsAsync(int take = 50, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        if (!_useSupabase || _supabase is null)
        {
            return _memoryLogs
                .Where(l => l.DeletedAt == null)
                .OrderByDescending(l => l.TriggeredAtUtc)
                .Take(take)
                .ToList();
        }

        var response = await _supabase.From<AlertLog>()
            .Where(l => l.DeletedAt == null)
            .Order(l => l.TriggeredAtUtc, Ordering.Descending)
            .Range(0, Math.Max(0, take - 1))
            .Get(ct);

        return response.Models;
    }

    public async Task RecordAlertLogIfNewAsync(AlertLog log, List<AlertLog> recentLogs, TimeSpan cooldown, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        var cutoff = DateTime.UtcNow - cooldown;
        if (recentLogs.Any(l => l.RuleKey == log.RuleKey && l.TriggeredAtUtc >= cutoff))
        {
            return;
        }

        log.TriggeredAtUtc = DateTime.UtcNow;
        if (!_useSupabase || _supabase is null)
        {
            log.Id = Interlocked.Increment(ref _nextId);
            _memoryLogs.Insert(0, log);
            recentLogs.Insert(0, log);
            return;
        }

        var res = await _supabase.From<AlertLog>().Insert(log, cancellationToken: ct);
        var inserted = res.Models.FirstOrDefault() ?? log;
        recentLogs.Insert(0, inserted);
    }

    public async Task AcknowledgeAlertLogAsync(long logId, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        if (!_useSupabase || _supabase is null)
        {
            var log = _memoryLogs.FirstOrDefault(l => l.Id == logId);
            if (log is not null) log.IsAcknowledged = true;
            return;
        }

        await _supabase.From<AlertLog>()
            .Where(l => l.Id == logId)
            .Set(l => l.IsAcknowledged, true)
            .Update(cancellationToken: ct);
    }

    /// <summary>Soft-archives acknowledged alert logs by setting deleted_at.</summary>
    public async Task ClearAcknowledgedLogsAsync(CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        var now = DateTime.UtcNow;

        if (!_useSupabase || _supabase is null)
        {
            foreach (var log in _memoryLogs.Where(l => l.IsAcknowledged && l.DeletedAt == null))
            {
                log.DeletedAt = now;
            }
            return;
        }

        await _supabase.From<AlertLog>()
            .Where(l => l.IsAcknowledged == true)
            .Set(l => l.DeletedAt!, now)
            .Update(cancellationToken: ct);
    }

    public async Task<UserPreference> GetPreferenceAsync(CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        if (!_useSupabase || _supabase is null)
        {
            return _memoryPreference;
        }

        var response = await _supabase.From<UserPreference>()
            .Order(p => p.Id, Ordering.Ascending)
            .Range(0, 0)
            .Get(ct);

        return response.Models.FirstOrDefault() ?? _memoryPreference;
    }

    public async Task SavePreferenceAsync(UserPreference preference, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        preference.UpdatedAtUtc = DateTime.UtcNow;
        _memoryPreference = preference;

        if (!_useSupabase || _supabase is null) return;

        if (preference.Id > 0)
        {
            await _supabase.From<UserPreference>()
                .Where(p => p.Id == preference.Id)
                .Set(p => p.TemperatureUnit, preference.TemperatureUnit)
                .Set(p => p.WindUnit, preference.WindUnit)
                .Set(p => p.AnimationsEnabled, preference.AnimationsEnabled)
                .Set(p => p.ThemeOverride, preference.ThemeOverride)
                .Set(p => p.UpdatedAtUtc, preference.UpdatedAtUtc)
                .Update(cancellationToken: ct);
        }
        else
        {
            var res = await _supabase.From<UserPreference>().Insert(preference, cancellationToken: ct);
            var saved = res.Models.FirstOrDefault();
            if (saved is not null) preference.Id = saved.Id;
        }
    }

    private void SeedMemoryDefaults()
    {
        var starters = new List<SavedLocation>
        {
            new() { Id = 1, Name = "Cebu City", Country = "Philippines", Admin1 = "Central Visayas", Latitude = 10.3157, Longitude = 123.8854, Timezone = "Asia/Manila", IsDefault = true },
            new() { Id = 2, Name = "Manila", Country = "Philippines", Admin1 = "Metro Manila", Latitude = 14.5995, Longitude = 120.9842, Timezone = "Asia/Manila" },
            new() { Id = 3, Name = "Tokyo", Country = "Japan", Admin1 = "Tokyo", Latitude = 35.6762, Longitude = 139.6503, Timezone = "Asia/Tokyo" },
            new() { Id = 4, Name = "London", Country = "United Kingdom", Admin1 = "England", Latitude = 51.5072, Longitude = -0.1276, Timezone = "Europe/London" }
        };
        _memoryLocations.AddRange(starters);

        _memoryRules.AddRange(
        [
            new()
            {
                Id = 1,
                SavedLocationId = 1,
                SavedLocation = starters[0],
                Label = "High Heat Caution",
                Metric = AlertMetric.Temperature,
                Operator = ComparisonOperator.GreaterOrEqual,
                Threshold = 33,
                Severity = AlertSeverity.Warning,
                IsEnabled = true
            },
            new()
            {
                Id = 2,
                SavedLocationId = 1,
                SavedLocation = starters[0],
                Label = "Umbrella Rain Alert",
                Metric = AlertMetric.RainProbability,
                Operator = ComparisonOperator.GreaterOrEqual,
                Threshold = 60,
                Severity = AlertSeverity.Info,
                IsEnabled = true
            }
        ]);
    }
}
