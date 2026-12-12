using EnvSecrets.Application.Abstractions;
using EnvSecrets.Domain.Entities;

namespace EnvSecrets.Application.Tests;

internal sealed class MemoryProjects : IProjectRepository
{
    private readonly MemoryDatabase _database;
    private readonly List<Action> _undo;

    public MemoryProjects(MemoryDatabase database, List<Action> undo)
    {
        _database = database;
        _undo = undo;
    }

    public Task<Project?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(_database.Projects.FirstOrDefault(project => project.Id == id));

    public Task<IReadOnlyList<Project>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Project>>(_database.Projects.ToArray());

    public Task AddAsync(Project project, CancellationToken cancellationToken)
    {
        _database.Projects.Add(project);
        _undo.Add(() => _database.Projects.Remove(project));
        return Task.CompletedTask;
    }

    public void Remove(Project project)
    {
        _database.Projects.Remove(project);
        _undo.Add(() => _database.Projects.Add(project));
    }
}

internal sealed class MemoryEnvironments : IEnvironmentRepository
{
    private readonly MemoryDatabase _database;
    private readonly List<Action> _undo;

    public MemoryEnvironments(MemoryDatabase database, List<Action> undo)
    {
        _database = database;
        _undo = undo;
    }

    public Task<ProjectEnvironment?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(_database.Environments.FirstOrDefault(environment => environment.Id == id));

    public Task<IReadOnlyList<ProjectEnvironment>> ListByProjectAsync(Guid projectId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ProjectEnvironment>>(_database.Environments.Where(environment => environment.ProjectId == projectId).ToArray());

    public Task<IReadOnlyList<ProjectEnvironment>> ListAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ProjectEnvironment>>(_database.Environments.ToArray());

    public Task<bool> NameExistsAsync(Guid projectId, string name, Guid? exceptId, CancellationToken cancellationToken) =>
        Task.FromResult(_database.Environments.Any(environment =>
            environment.ProjectId == projectId
            && environment.Id != exceptId
            && string.Equals(environment.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)));

    public Task AddAsync(ProjectEnvironment environment, CancellationToken cancellationToken)
    {
        _database.Environments.Add(environment);
        _undo.Add(() => _database.Environments.Remove(environment));
        return Task.CompletedTask;
    }

    public void Remove(ProjectEnvironment environment)
    {
        _database.Environments.Remove(environment);
        _undo.Add(() => _database.Environments.Add(environment));
    }
}

internal sealed class MemorySecrets : ISecretRepository
{
    private readonly MemoryDatabase _database;
    private readonly List<Action> _undo;

    public MemorySecrets(MemoryDatabase database, List<Action> undo)
    {
        _database = database;
        _undo = undo;
    }

    public Task<Secret?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(_database.Secrets.FirstOrDefault(secret => secret.Id == id));

    public Task<Secret?> FindByPathAsync(Guid environmentId, string path, CancellationToken cancellationToken) =>
        Task.FromResult(_database.Secrets.FirstOrDefault(secret => secret.EnvironmentId == environmentId && secret.Path == path));

    public Task<IReadOnlyList<Secret>> ListByEnvironmentAsync(Guid environmentId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Secret>>(_database.Secrets.Where(secret => secret.EnvironmentId == environmentId).ToArray());

    public Task<IReadOnlyList<Secret>> ListAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Secret>>(_database.Secrets.ToArray());

    public Task<IReadOnlyList<Secret>> SearchAsync(string term, CancellationToken cancellationToken)
    {
        var query = term.Trim();
        var matches = _database.Secrets.Where(secret =>
            secret.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
            || secret.Path.Contains(query, StringComparison.OrdinalIgnoreCase)
            || secret.Description.Contains(query, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult<IReadOnlyList<Secret>>(matches.ToArray());
    }

    public Task AddAsync(Secret secret, CancellationToken cancellationToken)
    {
        _database.Secrets.Add(secret);
        _undo.Add(() => _database.Secrets.Remove(secret));
        return Task.CompletedTask;
    }

    public void Remove(Secret secret)
    {
        _database.Secrets.Remove(secret);
        _undo.Add(() => _database.Secrets.Add(secret));
    }
}

internal sealed class MemoryVersions : ISecretVersionRepository
{
    private readonly MemoryDatabase _database;
    private readonly List<Action> _undo;

    public MemoryVersions(MemoryDatabase database, List<Action> undo)
    {
        _database = database;
        _undo = undo;
    }

    public Task AddAsync(SecretVersion version, CancellationToken cancellationToken)
    {
        _database.Versions.Add(version);
        _undo.Add(() => _database.Versions.Remove(version));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<SecretVersion>> ListAsync(Guid secretId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SecretVersion>>(_database.Versions.Where(version => version.SecretId == secretId).OrderBy(version => version.VersionNumber).ToArray());

    public Task<SecretVersion?> FindAsync(Guid secretId, int versionNumber, CancellationToken cancellationToken) =>
        Task.FromResult(_database.Versions.FirstOrDefault(version => version.SecretId == secretId && version.VersionNumber == versionNumber));

    public Task RemoveForSecretAsync(Guid secretId, CancellationToken cancellationToken)
    {
        var doomed = _database.Versions.Where(version => version.SecretId == secretId).ToArray();
        foreach (var version in doomed)
        {
            _database.Versions.Remove(version);
            _undo.Add(() => _database.Versions.Add(version));
        }

        return Task.CompletedTask;
    }
}

internal sealed class MemoryNodes : IConfigurationNodeRepository
{
    private readonly MemoryDatabase _database;
    private readonly List<Action> _undo;

    public MemoryNodes(MemoryDatabase database, List<Action> undo)
    {
        _database = database;
        _undo = undo;
    }

    public Task<IReadOnlyList<ConfigurationNode>> ListByEnvironmentAsync(Guid environmentId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ConfigurationNode>>(_database.Nodes.Where(node => node.EnvironmentId == environmentId).ToArray());

    public Task<ConfigurationNode?> FindByPathAsync(Guid environmentId, string path, CancellationToken cancellationToken) =>
        Task.FromResult(_database.Nodes.FirstOrDefault(node => node.EnvironmentId == environmentId && node.Path == path));

    public Task AddAsync(ConfigurationNode node, CancellationToken cancellationToken)
    {
        _database.Nodes.Add(node);
        _undo.Add(() => _database.Nodes.Remove(node));
        return Task.CompletedTask;
    }

    public void Remove(ConfigurationNode node)
    {
        _database.Nodes.Remove(node);
        _undo.Add(() => _database.Nodes.Add(node));
    }
}

internal sealed class MemoryAudit : IAuditRepository
{
    private readonly MemoryDatabase _database;
    private readonly List<Action> _undo;

    public MemoryAudit(MemoryDatabase database, List<Action> undo)
    {
        _database = database;
        _undo = undo;
    }

    public Task AddAsync(AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        _database.Audit.Add(auditEvent);
        _undo.Add(() => _database.Audit.Remove(auditEvent));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AuditEvent>> ListRecentAsync(int take, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AuditEvent>>(_database.Audit.OrderByDescending(audit => audit.OccurredAtUtc).Take(take).ToArray());
}

internal sealed class MemoryPreferences : IPreferencesRepository
{
    private readonly MemoryDatabase _database;
    private readonly List<Action> _undo;

    public MemoryPreferences(MemoryDatabase database, List<Action> undo)
    {
        _database = database;
        _undo = undo;
    }

    public Task<UserPreferences?> GetAsync(CancellationToken cancellationToken) =>
        Task.FromResult(_database.Preferences.FirstOrDefault());

    public Task AddAsync(UserPreferences preferences, CancellationToken cancellationToken)
    {
        _database.Preferences.Add(preferences);
        _undo.Add(() => _database.Preferences.Remove(preferences));
        return Task.CompletedTask;
    }
}

internal sealed class MemoryVault : IVaultRepository
{
    private readonly MemoryDatabase _database;
    private readonly List<Action> _undo;

    public MemoryVault(MemoryDatabase database, List<Action> undo)
    {
        _database = database;
        _undo = undo;
    }

    public Task<VaultMetadata?> GetAsync(CancellationToken cancellationToken) =>
        Task.FromResult(_database.Vaults.FirstOrDefault());

    public Task AddAsync(VaultMetadata metadata, CancellationToken cancellationToken)
    {
        _database.Vaults.Add(metadata);
        _undo.Add(() => _database.Vaults.Remove(metadata));
        return Task.CompletedTask;
    }
}
