using EnvSecrets.Application.DTOs;
using EnvSecrets.Domain.Enums;

namespace EnvSecrets.Desktop.Localization;

/// <summary>One readable audit row.</summary>
public sealed class AuditLine
{
    /// <summary>Local date and time.</summary>
    public required string When { get; init; }

    /// <summary>Sentence without secret values.</summary>
    public required string Text { get; init; }

    /// <summary>UTC timestamp used by period filters.</summary>
    public DateTime OccurredAtUtc { get; init; }

    /// <summary>Filter group: access, create, edit, delete, or security.</summary>
    public string Kind { get; init; } = "edit";

    /// <summary>Project name when it is known. Never a secret value.</summary>
    public string Project { get; init; } = "—";
}
public static class AuditText
{
    /// <summary>Local time and a readable sentence.</summary>
    public static string KindOf(AuditAction action) => action switch
    {
        AuditAction.VaultUnlocked or AuditAction.VaultLocked => "security",
        AuditAction.SecretViewed or AuditAction.SecretCopied => "access",
        AuditAction.ProjectCreated or AuditAction.EnvironmentCreated or AuditAction.SecretCreated or AuditAction.ConfigurationImported => "create",
        AuditAction.ProjectDeleted or AuditAction.EnvironmentDeleted or AuditAction.SecretDeleted => "delete",
        _ => "edit"
    };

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
            _ when description.StartsWith("Created project ", StringComparison.Ordinal) => "project.created|" + description["Created project ".Length..],
            _ when description.StartsWith("Created secret ", StringComparison.Ordinal) => "secret.created|" + description["Created secret ".Length..],
            _ when description.StartsWith("Updated secret ", StringComparison.Ordinal) => "secret.updated|" + description["Updated secret ".Length..],
            _ when description.StartsWith("Viewed secret ", StringComparison.Ordinal) => "secret.viewed|" + description["Viewed secret ".Length..],
            _ when description.StartsWith("Copied secret ", StringComparison.Ordinal) => "secret.copied|" + description["Copied secret ".Length..],
            _ when description.StartsWith("Deleted secret ", StringComparison.Ordinal) => "secret.deleted|" + description["Deleted secret ".Length..],
            _ when description.StartsWith("Restored secret ", StringComparison.Ordinal) => "secret.restored|" + description["Restored secret ".Length..],
            _ when description.StartsWith("Duplicated secret ", StringComparison.Ordinal) => "secret.duplicated|" + description["Duplicated secret ".Length..],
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
