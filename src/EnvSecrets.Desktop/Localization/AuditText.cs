using EnvSecrets.Application.DTOs;

namespace EnvSecrets.Desktop.Localization;

/// <summary>One readable audit row.</summary>
public sealed class AuditLine
{
    /// <summary>Local date and time.</summary>
    public required string When { get; init; }

    /// <summary>Sentence without secret values.</summary>
    public required string Text { get; init; }
}
public static class AuditText
{
    /// <summary>Local time and a readable sentence.</summary>
    public static (string When, string Text) Format(AuditEntry entry)
    {
        var when = entry.OccurredAtUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
        return (when, Sentence(entry.Description));
    }

    private static string Sentence(string description)
    {
        var source = description switch
        {
            "Created and unlocked vault" => "vault.created",
            "Unlocked vault" => "vault.unlocked",
            "Unlocked vault with recovery key" => "vault.recovery",
            "Locked vault" => "vault.locked",
            "Imported JSON configuration" => "config.imported",
            "Exported JSON with values" => "json.exported",
            "Exported sanitized JSON" => "json.template",
            "Exported dotenv with values" => "dotenv.exported",
            "Exported sanitized dotenv" => "dotenv.template",
            "Updated preferences" => "preferences.updated",
            _ => description
        };
        var code = source;
        var detail = string.Empty;
        var split = source.IndexOf('|');
        if (split > 0)
        {
            code = source[..split];
            detail = source[(split + 1)..];
        }

        var key = "Audit." + code;
        var text = Loc.Current.Translate(key);
        if (text == key)
        {
            return description;
        }

        return string.IsNullOrEmpty(detail) ? text : text + ": " + detail;
    }
}
