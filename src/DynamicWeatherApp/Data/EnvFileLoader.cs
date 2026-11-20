namespace DynamicWeatherApp.Data;

public static class EnvFileLoader
{
    public static void Load(string? startDirectory = null)
    {
        var filePath = FindEnvFile(startDirectory ?? Directory.GetCurrentDirectory())
                       ?? FindEnvFile(AppContext.BaseDirectory);

        if (filePath is null || !File.Exists(filePath))
        {
            return;
        }

        foreach (var rawLine in File.ReadAllLines(filePath))
        {
            var parsed = ParseLine(rawLine);
            if (parsed is null) continue;

            var (key, value) = parsed.Value;
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(key)))
            {
                Environment.SetEnvironmentVariable(key, value);
            }
        }
    }

    public static (string Key, string Value)? ParseLine(string rawLine)
    {
        var line = rawLine.Trim();
        if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
        {
            return null;
        }

        if (line.StartsWith("export ", StringComparison.Ordinal))
        {
            line = line["export ".Length..].Trim();
        }

        var eqIndex = line.IndexOf('=');
        if (eqIndex <= 0)
        {
            return null;
        }

        var key = line[..eqIndex].Trim();
        var value = line[(eqIndex + 1)..].Trim();

        if (value.Length >= 2 &&
            ((value.StartsWith('"') && value.EndsWith('"')) ||
             (value.StartsWith('\'') && value.EndsWith('\''))))
        {
            value = value[1..^1];
        }

        return string.IsNullOrEmpty(key) ? null : (key, value);
    }

    private static string? FindEnvFile(string startDir)
    {
        var dir = new DirectoryInfo(startDir);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, ".env");
            if (File.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }
        return null;
    }
}
