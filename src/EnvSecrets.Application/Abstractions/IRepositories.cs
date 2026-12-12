using EnvSecrets.Domain.Entities;

namespace EnvSecrets.Application.Abstractions;

/// <summary>Project persistence port.</summary>
public interface IProjectRepository
{
    /// <summary>Finds a project by identifier.</summary>
    Task<Project?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Lists projects.</summary>
    Task<IReadOnlyList<Project>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Stages a project for insert.</summary>
    Task AddAsync(Project project, CancellationToken cancellationToken);

    /// <summary>Stages a project for delete.</summary>
    void Remove(Project project);
}

/// <summary>Environment persistence port.</summary>
public interface IEnvironmentRepository
{
    /// <summary>Finds an environment by identifier.</summary>
    Task<ProjectEnvironment?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Lists environments of a project.</summary>
    Task<IReadOnlyList<ProjectEnvironment>> ListByProjectAsync(Guid projectId, CancellationToken cancellationToken);

    /// <summary>Lists every environment.</summary>
    Task<IReadOnlyList<ProjectEnvironment>> ListAllAsync(CancellationToken cancellationToken);

    /// <summary>Returns true when another environment in the project already uses the name, ignoring case.</summary>
    Task<bool> NameExistsAsync(Guid projectId, string name, Guid? exceptId, CancellationToken cancellationToken);

    /// <summary>Stages an environment for insert.</summary>
    Task AddAsync(ProjectEnvironment environment, CancellationToken cancellationToken);

    /// <summary>Stages an environment for delete.</summary>
    void Remove(ProjectEnvironment environment);
}

/// <summary>Secret persistence port.</summary>
public interface ISecretRepository
{
    /// <summary>Finds a secret by identifier.</summary>
    Task<Secret?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Finds a secret by environment and JSON pointer.</summary>
    Task<Secret?> FindByPathAsync(Guid environmentId, string path, CancellationToken cancellationToken);

    /// <summary>Lists secrets in an environment.</summary>
    Task<IReadOnlyList<Secret>> ListByEnvironmentAsync(Guid environmentId, CancellationToken cancellationToken);

    /// <summary>Lists every secret.</summary>
    Task<IReadOnlyList<Secret>> ListAllAsync(CancellationToken cancellationToken);

    /// <summary>Searches name, path, and description. Results never include secret values.</summary>
    Task<IReadOnlyList<Secret>> SearchAsync(string term, CancellationToken cancellationToken);

    /// <summary>Stages a secret for insert.</summary>
    Task AddAsync(Secret secret, CancellationToken cancellationToken);

    /// <summary>Stages a secret for delete.</summary>
    void Remove(Secret secret);
}

/// <summary>Secret version persistence port.</summary>
public interface ISecretVersionRepository
{
    /// <summary>Stages a version for insert.</summary>
    Task AddAsync(SecretVersion version, CancellationToken cancellationToken);

    /// <summary>Lists versions of a secret, newest last.</summary>
    Task<IReadOnlyList<SecretVersion>> ListAsync(Guid secretId, CancellationToken cancellationToken);

    /// <summary>Finds one version.</summary>
    Task<SecretVersion?> FindAsync(Guid secretId, int versionNumber, CancellationToken cancellationToken);

    /// <summary>Stages every version of a secret for delete.</summary>
    Task RemoveForSecretAsync(Guid secretId, CancellationToken cancellationToken);
}

/// <summary>Configuration tree persistence port.</summary>
public interface IConfigurationNodeRepository
{
    /// <summary>Lists nodes of an environment.</summary>
    Task<IReadOnlyList<ConfigurationNode>> ListByEnvironmentAsync(Guid environmentId, CancellationToken cancellationToken);

    /// <summary>Finds a node by path.</summary>
    Task<ConfigurationNode?> FindByPathAsync(Guid environmentId, string path, CancellationToken cancellationToken);

    /// <summary>Stages a node for insert.</summary>
    Task AddAsync(ConfigurationNode node, CancellationToken cancellationToken);

    /// <summary>Stages a node for delete.</summary>
    void Remove(ConfigurationNode node);
}

/// <summary>Audit persistence port.</summary>
public interface IAuditRepository
{
    /// <summary>Stages an audit event for insert.</summary>
    Task AddAsync(AuditEvent auditEvent, CancellationToken cancellationToken);

    /// <summary>Returns the most recent events.</summary>
    Task<IReadOnlyList<AuditEvent>> ListRecentAsync(int take, CancellationToken cancellationToken);
}

/// <summary>Preferences persistence port.</summary>
public interface IPreferencesRepository
{
    /// <summary>Returns the single preferences row, if it exists.</summary>
    Task<UserPreferences?> GetAsync(CancellationToken cancellationToken);

    /// <summary>Stages preferences for insert.</summary>
    Task AddAsync(UserPreferences preferences, CancellationToken cancellationToken);
}

/// <summary>Vault header persistence port.</summary>
public interface IVaultRepository
{
    /// <summary>Returns the vault header, if the vault has been created.</summary>
    Task<VaultMetadata?> GetAsync(CancellationToken cancellationToken);

    /// <summary>Stages a vault header for insert.</summary>
    Task AddAsync(VaultMetadata metadata, CancellationToken cancellationToken);
}
