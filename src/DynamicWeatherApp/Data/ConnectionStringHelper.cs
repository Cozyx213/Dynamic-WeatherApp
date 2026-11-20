using Npgsql;

namespace DynamicWeatherApp.Data;

public static class ConnectionStringHelper
{
    public static string? ResolveRawConnectionString(IConfiguration configuration)
    {
        var envUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
        if (!string.IsNullOrWhiteSpace(envUrl))
        {
            return envUrl.Trim();
        }

        return configuration.GetConnectionString("DefaultConnection")?.Trim();
    }

    public static bool IsConfigured(string? rawConnectionString)
    {
        if (string.IsNullOrWhiteSpace(rawConnectionString))
        {
            return false;
        }

        if (rawConnectionString.Contains("[YOUR-DATABASE-PASSWORD]", StringComparison.OrdinalIgnoreCase) ||
            rawConnectionString.Contains("YOUR_PASSWORD", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    public static string ToNpgsqlConnectionString(string rawConnectionString)
    {
        if (string.IsNullOrWhiteSpace(rawConnectionString))
        {
            throw new ArgumentException("Connection string cannot be empty.", nameof(rawConnectionString));
        }

        var trimmed = rawConnectionString.Trim();
        if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        var uri = new Uri(trimmed);
        var userInfo = uri.UserInfo.Split(':', 2);
        var username = Uri.UnescapeDataString(userInfo[0]);
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty;
        var database = uri.AbsolutePath.TrimStart('/');
        if (string.IsNullOrWhiteSpace(database))
        {
            database = "postgres";
        }

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = database,
            Username = username,
            Password = password,
            SslMode = SslMode.Require,
            Pooling = true,
            Timeout = 8,
            CommandTimeout = 15
        };

        return builder.ConnectionString;
    }
}
