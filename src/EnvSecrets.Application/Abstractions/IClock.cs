namespace EnvSecrets.Application.Abstractions;

/// <summary>
/// Clock used by application services so tests can control timestamps.
/// </summary>
public interface IClock
{
    /// <summary>Current UTC time.</summary>
    DateTime UtcNow { get; }
}
