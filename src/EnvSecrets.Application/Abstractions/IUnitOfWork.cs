namespace EnvSecrets.Application.Abstractions;

/// <summary>
/// A single persistence context shared by one use case.
/// </summary>
public interface IUnitOfWork : IAsyncDisposable
{
    /// <summary>Projects.</summary>
    IProjectRepository Projects { get; }

    /// <summary>Environments.</summary>
    IEnvironmentRepository Environments { get; }

    /// <summary>Secrets.</summary>
    ISecretRepository Secrets { get; }

    /// <summary>Secret versions.</summary>
    ISecretVersionRepository SecretVersions { get; }

    /// <summary>Configuration nodes.</summary>
    IConfigurationNodeRepository Nodes { get; }

    /// <summary>Audit events.</summary>
    IAuditRepository Audit { get; }

    /// <summary>Preferences.</summary>
    IPreferencesRepository Preferences { get; }

    /// <summary>Vault header.</summary>
    IVaultRepository Vault { get; }

    /// <summary>
    /// Runs an action in a transaction and commits only when the action completes.
    /// </summary>
    Task ExecuteAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken);
}

/// <summary>Creates a unit of work for one use case.</summary>
public interface IUnitOfWorkFactory
{
    /// <summary>Creates a unit of work.</summary>
    IUnitOfWork Create();
}

/// <summary>Copies the SQLite vault without overwriting previous backups.</summary>
public interface IVaultMaintenance
{
    /// <summary>Full path of the vault database.</summary>
    string DatabasePath { get; }

    /// <summary>Writes a new timestamped backup and returns its path.</summary>
    Task<string> CreateBackupAsync(CancellationToken cancellationToken);
}
