using DynamicWeatherApp.Data.Models;
using DynamicWeatherApp.Models;

namespace DynamicWeatherApp.Services;

public class AppWeatherState(
    WeatherDataStore dataStore,
    WeatherApiService weatherApi)
{
    public List<SavedLocation> SavedLocations { get; private set; } = [];
    public SavedLocation? SelectedLocation { get; private set; }
    public WeatherSnapshot? CurrentSnapshot { get; private set; }
    public List<AlertRule> AlertRules { get; private set; } = [];
    public List<AlertLog> AlertLogs { get; private set; } = [];
    public List<ActiveWeatherAlert> ActiveAlerts { get; private set; } = [];
    public UserPreference Preference { get; private set; } = new();
    public WeatherThemeProfile CurrentTheme { get; private set; } = WeatherThemeService.AllThemes[0];

    public bool IsInitialized { get; private set; }
    public bool IsLoading { get; private set; }
    public string StorageLabel => dataStore.StorageLabel;
    public bool IsUsingSupabase => dataStore.IsUsingSupabase;
    public string StorageStatusDetail => dataStore.StatusDetail;

    public event Action? OnStateChanged;

    public async Task EnsureInitializedAsync()
    {
        if (IsInitialized) return;

        IsLoading = true;
        Notify();

        try
        {
            await dataStore.InitializeAsync();
            Preference = await dataStore.GetPreferenceAsync();
            SavedLocations = await dataStore.GetLocationsAsync();
            AlertRules = await dataStore.GetAlertRulesAsync(SavedLocations);
            AlertLogs = await dataStore.GetAlertLogsAsync();

            SelectedLocation = SavedLocations.FirstOrDefault(l => l.IsDefault)
                               ?? SavedLocations.FirstOrDefault();

            if (SelectedLocation is not null)
            {
                await LoadWeatherForSelectedAsync();
            }

            IsInitialized = true;
        }
        finally
        {
            IsLoading = false;
            Notify();
        }
    }

    public async Task SelectLocationAsync(SavedLocation location)
    {
        SelectedLocation = location;
        await LoadWeatherForSelectedAsync();
    }

    public async Task RefreshCurrentWeatherAsync()
    {
        if (SelectedLocation is null) return;
        await LoadWeatherForSelectedAsync();
    }

    public async Task<SavedLocation> AddAndSelectCityAsync(GeoSearchResult city)
    {
        var saved = await dataStore.AddOrGetLocationAsync(new SavedLocation
        {
            Name = city.Name,
            Country = city.Country,
            Admin1 = city.Admin1,
            Latitude = city.Latitude,
            Longitude = city.Longitude,
            Timezone = city.Timezone
        });

        SavedLocations = await dataStore.GetLocationsAsync();
        SelectedLocation = SavedLocations.FirstOrDefault(l => l.Id == saved.Id) ?? saved;
        await LoadWeatherForSelectedAsync();
        return SelectedLocation;
    }

    public async Task SetDefaultLocationAsync(long locationId)
    {
        await dataStore.SetDefaultLocationAsync(locationId);
        SavedLocations = await dataStore.GetLocationsAsync();
        if (SelectedLocation?.Id == locationId)
        {
            SelectedLocation = SavedLocations.FirstOrDefault(l => l.Id == locationId);
        }
        Notify();
    }

    public async Task RemoveLocationAsync(long locationId)
    {
        await dataStore.SoftDeleteLocationAsync(locationId);
        SavedLocations = await dataStore.GetLocationsAsync();
        AlertRules = await dataStore.GetAlertRulesAsync(SavedLocations);

        if (SelectedLocation?.Id == locationId)
        {
            SelectedLocation = SavedLocations.FirstOrDefault(l => l.IsDefault) ?? SavedLocations.FirstOrDefault();
            if (SelectedLocation is not null)
            {
                await LoadWeatherForSelectedAsync();
                return;
            }
            CurrentSnapshot = null;
        }
        Notify();
    }

    public async Task ToggleTemperatureUnitAsync()
    {
        Preference.TemperatureUnit = Preference.TemperatureUnit == "C" ? "F" : "C";
        Preference.WindUnit = Preference.TemperatureUnit == "F" ? "mph" : "kmh";
        await dataStore.SavePreferenceAsync(Preference);
        Notify();
    }

    public async Task SetThemeOverrideAsync(string themeKey)
    {
        Preference.ThemeOverride = themeKey;
        await dataStore.SavePreferenceAsync(Preference);
        UpdateTheme();
        Notify();
    }

    public async Task ToggleAnimationsAsync()
    {
        Preference.AnimationsEnabled = !Preference.AnimationsEnabled;
        await dataStore.SavePreferenceAsync(Preference);
        Notify();
    }

    public async Task AddAlertRuleAsync(AlertRule rule)
    {
        await dataStore.AddAlertRuleAsync(rule);
        AlertRules = await dataStore.GetAlertRulesAsync(SavedLocations);
        await ReevaluateAlertsAsync();
        Notify();
    }

    public async Task UpdateAlertRuleAsync(long ruleId, double threshold, AlertSeverity severity)
    {
        await dataStore.UpdateAlertRuleAsync(ruleId, threshold, severity);
        AlertRules = await dataStore.GetAlertRulesAsync(SavedLocations);
        await ReevaluateAlertsAsync();
        Notify();
    }

    public async Task ToggleAlertRuleAsync(long ruleId, bool enabled)
    {
        await dataStore.ToggleAlertRuleAsync(ruleId, enabled);
        AlertRules = await dataStore.GetAlertRulesAsync(SavedLocations);
        await ReevaluateAlertsAsync();
        Notify();
    }

    public async Task DeleteAlertRuleAsync(long ruleId)
    {
        await dataStore.SoftDeleteAlertRuleAsync(ruleId);
        AlertRules = await dataStore.GetAlertRulesAsync(SavedLocations);
        await ReevaluateAlertsAsync();
        Notify();
    }

    public async Task AcknowledgeAlertLogAsync(long logId)
    {
        await dataStore.AcknowledgeAlertLogAsync(logId);
        AlertLogs = await dataStore.GetAlertLogsAsync();
        Notify();
    }

    public async Task ClearAcknowledgedLogsAsync()
    {
        await dataStore.ClearAcknowledgedLogsAsync();
        AlertLogs = await dataStore.GetAlertLogsAsync();
        Notify();
    }

    public string FormatTemp(double tempC)
        => Preference.TemperatureUnit == "F"
            ? $"{WeatherToolsCalculator.CelsiusToFahrenheit(tempC):0}°"
            : $"{Math.Round(tempC):0}°";

    public string FormatTempDetailed(double tempC)
        => Preference.TemperatureUnit == "F"
            ? $"{WeatherToolsCalculator.CelsiusToFahrenheit(tempC):0.0}°F"
            : $"{tempC:0.0}°C";

    public string FormatWind(double kmh)
        => Preference.WindUnit == "mph"
            ? $"{WeatherToolsCalculator.KmhToMph(kmh):0.0} mph"
            : $"{kmh:0.0} km/h";

    private async Task LoadWeatherForSelectedAsync()
    {
        if (SelectedLocation is null) return;

        IsLoading = true;
        Notify();

        try
        {
            CurrentSnapshot = await weatherApi.GetWeatherAsync(SelectedLocation);
            UpdateTheme();
            await ReevaluateAlertsAsync();
        }
        finally
        {
            IsLoading = false;
            Notify();
        }
    }

    private async Task ReevaluateAlertsAsync()
    {
        if (CurrentSnapshot is null)
        {
            ActiveAlerts = [];
            return;
        }

        ActiveAlerts = AlertEvaluationService.Evaluate(CurrentSnapshot, SelectedLocation?.Id, AlertRules);

        foreach (var alert in ActiveAlerts)
        {
            await dataStore.RecordAlertLogIfNewAsync(new AlertLog
            {
                SavedLocationId = SelectedLocation?.Id,
                LocationName = CurrentSnapshot.LocationName,
                Title = alert.Title,
                Message = alert.Message,
                Severity = alert.Severity,
                Source = alert.Source,
                RuleKey = alert.RuleKey
            }, AlertLogs, TimeSpan.FromHours(1));
        }
    }

    private void UpdateTheme()
    {
        if (CurrentSnapshot is null)
        {
            CurrentTheme = WeatherThemeService.Resolve(0, true, Preference.ThemeOverride);
            return;
        }

        CurrentTheme = WeatherThemeService.Resolve(
            CurrentSnapshot.Current.WeatherCode,
            CurrentSnapshot.Current.IsDay,
            Preference.ThemeOverride);
    }

    private void Notify() => OnStateChanged?.Invoke();
}
