namespace DynamicWeatherApp.Data;

public static class SupabaseConfigHelper
{
    public static (string? Url, string? Key) Resolve(IConfiguration configuration)
    {
        var url = Environment.GetEnvironmentVariable("SUPABASE_URL")?.Trim();
        if (string.IsNullOrWhiteSpace(url))
        {
            url = configuration["Supabase:Url"]?.Trim();
        }

        var key = Environment.GetEnvironmentVariable("SUPABASE_KEY")?.Trim();
        if (string.IsNullOrWhiteSpace(key))
        {
            key = configuration["Supabase:Key"]?.Trim();
        }

        return (url, key);
    }

    public static bool IsConfigured(string? url, string? key)
    {
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return false;
        }

        if (key.Contains("YOUR_PUBLISHABLE_KEY", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("YOUR-KEY", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }
}
