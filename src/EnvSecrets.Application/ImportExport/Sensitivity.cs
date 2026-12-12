namespace EnvSecrets.Application.ImportExport;

/// <summary>
/// Decides whether a configuration name should be treated as a secret.
/// </summary>
public static class Sensitivity
{
    private static readonly string[] Markers =
    [
        "password",
        "secret",
        "token",
        "apikey",
        "private",
        "connectionstring",
        "credential",
        "pwd"
    ];

    /// <summary>Returns true when the name or value looks like a secret.</summary>
    public static bool IsSensitiveName(string name, string? value)
    {
        var compact = new string(name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        if (Markers.Any(compact.Contains))
        {
            return true;
        }

        return value is not null && value.Contains("PRIVATE KEY", StringComparison.OrdinalIgnoreCase);
    }
}
