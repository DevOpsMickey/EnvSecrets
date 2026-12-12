
namespace EnvSecrets.Domain.Enums;

/// <summary>
/// Defines the reason why a new secret version was created.
/// </summary>
public enum SecretVersionChangeType
{
    /// <summary>
    /// Indicates that the secret was created for the first time.
    /// </summary>
    Created = 0,

    /// <summary>
    /// Indicates that the secret value was modified.
    /// </summary>
    Updated = 1,

    /// <summary>
    /// Indicates that a previous secret version was restored.
    /// </summary>
    Restored = 2
}
