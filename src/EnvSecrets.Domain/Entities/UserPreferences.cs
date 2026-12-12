using System.Globalization;
using EnvSecrets.Domain.Common;
using EnvSecrets.Domain.Enums;
using EnvSecrets.Domain.Exceptions;
using EnvSecrets.Domain.Rules;

namespace EnvSecrets.Domain.Entities;

/// <summary>
/// Single row of application preferences.
/// </summary>
public sealed class UserPreferences : Entity
{
    /// <summary>Interface language.</summary>
    public AppLanguage Language { get; private set; }

    /// <summary>Theme mode.</summary>
    public ThemeMode Theme { get; private set; }

    /// <summary>Accent catalog key.</summary>
    public string AccentColor { get; private set; } = "blue";

    /// <summary>Base font size.</summary>
    public FontSizeOption FontSize { get; private set; }

    /// <summary>Interface density.</summary>
    public UiDensity UiDensity { get; private set; }

    /// <summary>Start with the main window minimized.</summary>
    public bool StartMinimized { get; private set; }

    /// <summary>Minimize to the notification area.</summary>
    public bool MinimizeToTray { get; private set; }

    /// <summary>Ask before destructive deletes.</summary>
    public bool ConfirmBeforeDelete { get; private set; }

    /// <summary>Automatic lock timeout in minutes. Zero disables it.</summary>
    public int AutoLockMinutes { get; private set; }

    /// <summary>Clear the clipboard after a secret is copied.</summary>
    public bool ClearClipboardAfterCopy { get; private set; }

    /// <summary>Delay before the clipboard is cleared, in seconds.</summary>
    public int ClipboardClearDelaySeconds { get; private set; }

    /// <summary>Keep secret values hidden until the user reveals them.</summary>
    public bool HideSecretValues { get; private set; }

    /// <summary>Navigation key opened after unlock.</summary>
    public string StartupSection { get; private set; } = "dashboard";

    /// <summary>Reopen the last project after unlock.</summary>
    public bool RestoreLastProject { get; private set; }

    /// <summary>Pattern used to format dates.</summary>
    public string DateFormat { get; private set; } = "yyyy-MM-dd";

    /// <summary>Pattern used to format times.</summary>
    public string TimeFormat { get; private set; } = "HH:mm";

    /// <summary>Play the small set of interface transitions.</summary>
    public bool AnimationsEnabled { get; private set; }

    /// <summary>Last project opened by the user.</summary>
    public Guid? LastProjectId { get; private set; }

    private UserPreferences()
    {
    }

    /// <summary>Default preferences for a new vault.</summary>
    public static UserPreferences CreateDefault()
    {
        return new UserPreferences
        {
            Language = AppLanguage.EsMx,
            Theme = ThemeMode.System,
            AccentColor = "blue",
            FontSize = FontSizeOption.Medium,
            UiDensity = UiDensity.Comfortable,
            ConfirmBeforeDelete = true,
            AutoLockMinutes = 15,
            ClearClipboardAfterCopy = true,
            ClipboardClearDelaySeconds = 30,
            HideSecretValues = true,
            StartupSection = "dashboard",
            RestoreLastProject = true,
            DateFormat = "yyyy-MM-dd",
            TimeFormat = "HH:mm",
            AnimationsEnabled = true
        };
    }

    /// <summary>Replaces the editable preference set.</summary>
    public void Apply(
        AppLanguage language,
        ThemeMode theme,
        string accentColor,
        FontSizeOption fontSize,
        UiDensity uiDensity,
        bool startMinimized,
        bool minimizeToTray,
        bool confirmBeforeDelete,
        int autoLockMinutes,
        bool clearClipboardAfterCopy,
        int clipboardClearDelaySeconds,
        bool hideSecretValues,
        string startupSection,
        bool restoreLastProject,
        string dateFormat,
        string timeFormat,
        bool animationsEnabled)
    {
        if (!Enum.IsDefined(language))
        {
            throw new DomainException("Preferences.Language.Invalid");
        }

        if (!Enum.IsDefined(theme))
        {
            throw new DomainException("Preferences.Theme.Invalid");
        }

        if (!Enum.IsDefined(fontSize))
        {
            throw new DomainException("Preferences.FontSize.Invalid");
        }

        if (!Enum.IsDefined(uiDensity))
        {
            throw new DomainException("Preferences.Density.Invalid");
        }

        if (autoLockMinutes is < FieldLimits.AutoLockMinutesMin or > FieldLimits.AutoLockMinutesMax)
        {
            throw new DomainException("Preferences.AutoLock.Invalid");
        }

        if (clipboardClearDelaySeconds is < FieldLimits.ClipboardDelayMin or > FieldLimits.ClipboardDelayMax)
        {
            throw new DomainException("Preferences.ClipboardDelay.Invalid");
        }

        var accent = NamingRules.RequireColorKey(accentColor);
        var section = RequireStartup(startupSection);
        var dates = RequireFormat(dateFormat, "Preferences.DateFormat.Invalid");
        var times = RequireFormat(timeFormat, "Preferences.TimeFormat.Invalid");

        Language = language;
        Theme = theme;
        AccentColor = accent;
        FontSize = fontSize;
        UiDensity = uiDensity;
        StartMinimized = startMinimized;
        MinimizeToTray = minimizeToTray;
        ConfirmBeforeDelete = confirmBeforeDelete;
        AutoLockMinutes = autoLockMinutes;
        ClearClipboardAfterCopy = clearClipboardAfterCopy;
        ClipboardClearDelaySeconds = clipboardClearDelaySeconds;
        HideSecretValues = hideSecretValues;
        StartupSection = section;
        RestoreLastProject = restoreLastProject;
        DateFormat = dates;
        TimeFormat = times;
        AnimationsEnabled = animationsEnabled;
        MarkUpdated();
    }

    /// <summary>Remembers the last opened project.</summary>
    public void RememberProject(Guid? projectId)
    {
        if (projectId == Guid.Empty)
        {
            throw new DomainException("Project.NotFound");
        }

        if (LastProjectId == projectId)
        {
            return;
        }

        LastProjectId = projectId;
        MarkUpdated();
    }

    private static string RequireStartup(string? value)
    {
        var trimmed = value?.Trim().ToLowerInvariant();
        var allowed = trimmed is "dashboard" or "projects" or "favorites" or "recent" or "environments" or "audit" or "settings" or "about";
        if (!allowed || trimmed is null)
        {
            throw new DomainException("Preferences.Startup.Invalid");
        }

        return trimmed;
    }

    private static string RequireFormat(string? value, string code)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException(code);
        }

        var trimmed = value.Trim();
        if (trimmed.Length > FieldLimits.ColorKey)
        {
            throw new DomainException(code);
        }

        try
        {
            _ = DateTime.UnixEpoch.ToString(trimmed, CultureInfo.InvariantCulture);
        }
        catch (FormatException)
        {
            throw new DomainException(code);
        }

        return trimmed;
    }
}
