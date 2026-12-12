namespace EnvSecrets.Domain.Enums;

/// <summary>
/// Defines the theme mode for the application.
/// </summary>
public enum ThemeMode
{
    /// <summary>
    /// Indicates that the theme mode is set to follow the system's theme settings.
    /// </summary>
    System,
    /// <summary>
    /// Indicates that the theme mode is set to light mode, regardless of the system's theme settings.
    /// </summary>
    Light,
    /// <summary>
    /// Indicates that the theme mode is set to dark mode, regardless of the system's theme settings.
    /// </summary>
    Dark
}