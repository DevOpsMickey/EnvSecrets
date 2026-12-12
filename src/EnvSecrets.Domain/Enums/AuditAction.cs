
namespace EnvSecrets.Domain.Enums;

/// <summary>
/// Defines the actions that can be recorded in the application audit log.
/// </summary>
public enum AuditAction
{
    // Project actions

    /// <summary>
    /// Indicates that a new project was created.
    /// </summary>
    ProjectCreated = 0,

    /// <summary>
    /// Indicates that an existing project was updated.
    /// </summary>
    ProjectUpdated = 1,

    /// <summary>
    /// Indicates that a project was archived.
    /// </summary>
    ProjectArchived = 2,

    /// <summary>
    /// Indicates that an archived project was restored.
    /// </summary>
    ProjectRestored = 3,

    /// <summary>
    /// Indicates that a project was permanently deleted.
    /// </summary>
    ProjectDeleted = 4,

    // Environment actions

    /// <summary>
    /// Indicates that a new environment was created.
    /// </summary>
    EnvironmentCreated = 10,

    /// <summary>
    /// Indicates that an existing environment was updated.
    /// </summary>
    EnvironmentUpdated = 11,

    /// <summary>
    /// Indicates that an environment was deleted.
    /// </summary>
    EnvironmentDeleted = 12,

    // Secret actions

    /// <summary>
    /// Indicates that a new secret was created.
    /// </summary>
    SecretCreated = 20,

    /// <summary>
    /// Indicates that an existing secret was updated.
    /// </summary>
    SecretUpdated = 21,

    /// <summary>
    /// Indicates that a secret was deleted.
    /// </summary>
    SecretDeleted = 22,

    /// <summary>
    /// Indicates that a secret value was revealed.
    /// </summary>
    SecretViewed = 23,

    /// <summary>
    /// Indicates that a secret value was copied.
    /// </summary>
    SecretCopied = 24,

    /// <summary>
    /// Indicates that a secret was exported.
    /// </summary>
    SecretExported = 25,

    /// <summary>
    /// Indicates that a previous secret version was restored.
    /// </summary>
    SecretRestored = 26,

    // Application actions

    /// <summary>
    /// Indicates that application preferences were updated.
    /// </summary>
    PreferencesUpdated = 30,

    /// <summary>
    /// Indicates that the secret vault was unlocked.
    /// </summary>
    VaultUnlocked = 40,

    /// <summary>
    /// Indicates that the secret vault was locked.
    /// </summary>
    VaultLocked = 41,

    /// <summary>
    /// Indicates that a configuration document was imported.
    /// </summary>
    ConfigurationImported = 50,

    /// <summary>
    /// Indicates that a configuration document was exported.
    /// </summary>
    ConfigurationExported = 51
}
