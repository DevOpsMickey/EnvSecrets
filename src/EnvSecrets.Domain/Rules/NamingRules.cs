using EnvSecrets.Domain.Exceptions;

namespace EnvSecrets.Domain.Rules;

/// <summary>
/// Validates names, keys, and descriptions used by domain entities.
/// </summary>
public static class NamingRules
{
    /// <summary>Returns a trimmed project name or throws <c>Project.Name.Required</c> / <c>Project.Name.TooLong</c>.</summary>
    public static string RequireProjectName(string? name) =>
        RequireText(name, FieldLimits.ProjectName, "Project.Name.Required", "Project.Name.TooLong");

    /// <summary>Returns a trimmed environment name or throws <c>Environment.Name.Required</c> / <c>Environment.Name.TooLong</c>.</summary>
    public static string RequireEnvironmentName(string? name) =>
        RequireText(name, FieldLimits.EnvironmentName, "Environment.Name.Required", "Environment.Name.TooLong");

    /// <summary>Returns a secret or JSON property name. Empty names are rejected. Surrounding spaces are preserved when they are part of the key.</summary>
    public static string RequireSecretName(string? name)
    {
        if (string.IsNullOrEmpty(name))
        {
            throw new DomainException("Secret.Name.Required");
        }

        if (name.Length > FieldLimits.SecretName)
        {
            throw new DomainException("Secret.Name.TooLong");
        }

        return name;
    }

    /// <summary>Returns a trimmed icon key or throws <c>Project.Icon.Required</c> / <c>Project.Icon.Invalid</c>.</summary>
    public static string RequireIconKey(string? iconKey) =>
        RequireKey(iconKey, FieldLimits.IconKey, "Project.Icon.Required", "Project.Icon.Invalid");

    /// <summary>Returns a trimmed color key or throws <c>Project.Color.Required</c> / <c>Project.Color.Invalid</c>.</summary>
    public static string RequireColorKey(string? colorKey) =>
        RequireKey(colorKey, FieldLimits.ColorKey, "Project.Color.Required", "Project.Color.Invalid");

    /// <summary>Returns a trimmed description, or an empty string when the input is null or whitespace.</summary>
    public static string NormalizeDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return string.Empty;
        }

        var trimmed = description.Trim();
        if (trimmed.Length > FieldLimits.Description)
        {
            throw new DomainException("Description.TooLong");
        }

        return trimmed;
    }

    /// <summary>Returns a JSON pointer that starts with '/'.</summary>
    public static string RequirePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !path.StartsWith('/'))
        {
            throw new DomainException("Secret.Path.Required");
        }

        if (path.Length > FieldLimits.Path)
        {
            throw new DomainException("Secret.Path.TooLong");
        }

        return path;
    }

    /// <summary>Returns a trimmed note used by audit events and secret versions.</summary>
    public static string RequireNote(string? note, string requiredCode)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            throw new DomainException(requiredCode);
        }

        var trimmed = note.Trim();
        if (trimmed.Length > FieldLimits.AuditDescription)
        {
            throw new DomainException("Description.TooLong");
        }

        return trimmed;
    }

    private static string RequireText(string? value, int maxLength, string requiredCode, string tooLongCode)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException(requiredCode);
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainException(tooLongCode);
        }

        return trimmed;
    }

    private static string RequireKey(string? value, int maxLength, string requiredCode, string invalidCode)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException(requiredCode);
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength || !IsKey(trimmed))
        {
            throw new DomainException(invalidCode);
        }

        return trimmed;
    }

    private static bool IsKey(string value)
    {
        foreach (var character in value)
        {
            var allowed = character is >= 'a' and <= 'z'
                || character is >= '0' and <= '9'
                || character == '-';
            if (!allowed)
            {
                return false;
            }
        }

        return true;
    }
}
