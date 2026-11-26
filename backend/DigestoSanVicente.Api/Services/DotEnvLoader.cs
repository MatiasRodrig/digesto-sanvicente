namespace DigestoSanVicente.Api.Services;

public static class DotEnvLoader
{
    public static void Load(string? explicitPath = null)
    {
        if (string.Equals(Environment.GetEnvironmentVariable("DOTNET_SKIP_DOTENV"), "1", StringComparison.OrdinalIgnoreCase) ||
            AppDomain.CurrentDomain.FriendlyName.Contains("testhost", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var envPath = ResolveEnvFilePath(explicitPath);
        if (envPath is null || !File.Exists(envPath))
        {
            return;
        }

        foreach (var rawLine in File.ReadLines(envPath))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith("export ", StringComparison.Ordinal))
            {
                line = line["export ".Length..].TrimStart();
            }

            var eqIndex = line.IndexOf('=');
            if (eqIndex <= 0)
            {
                continue;
            }

            var key = line[..eqIndex].Trim();
            if (string.IsNullOrEmpty(key))
            {
                continue;
            }

            // Never override variables already provided by the OS, systemd EnvironmentFile, or CLI.
            if (Environment.GetEnvironmentVariable(key) is not null)
            {
                continue;
            }

            var value = line[(eqIndex + 1)..].Trim();
            if (value.Length >= 2 &&
                ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
            {
                value = value[1..^1];
            }

            Environment.SetEnvironmentVariable(key, value);
        }
    }

    private static string? ResolveEnvFilePath(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            return Path.GetFullPath(explicitPath);
        }

        var envOverride = Environment.GetEnvironmentVariable("DOTENV_PATH");
        if (!string.IsNullOrWhiteSpace(envOverride))
        {
            return Path.GetFullPath(envOverride);
        }

        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var dir = new DirectoryInfo(start);
            for (int depth = 0; depth < 6 && dir is not null; depth++)
            {
                var candidate = Path.Combine(dir.FullName, ".env");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
                dir = dir.Parent;
            }
        }

        return null;
    }
}
