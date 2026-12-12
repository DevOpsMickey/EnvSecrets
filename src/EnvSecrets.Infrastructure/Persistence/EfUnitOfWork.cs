using EnvSecrets.Application.Abstractions;
using EnvSecrets.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EnvSecrets.Infrastructure.Persistence;

internal sealed class EfUnitOfWorkFactory : IUnitOfWorkFactory
{
    private readonly IDbContextFactory<EnvSecretsDbContext> _contexts;

    public EfUnitOfWorkFactory(IDbContextFactory<EnvSecretsDbContext> contexts)
    {
        _contexts = contexts;
    }

    public IUnitOfWork Create() => new EfUnitOfWork(_contexts.CreateDbContext());
}

internal sealed class EfUnitOfWork : IUnitOfWork
{
    private readonly EnvSecretsDbContext _db;

    public EfUnitOfWork(EnvSecretsDbContext db)
    {
        _db = db;
        Projects = new ProjectRepository(db);
        Environments = new EnvironmentRepository(db);
        Secrets = new SecretRepository(db);
        SecretVersions = new SecretVersionRepository(db);
        Nodes = new ConfigurationNodeRepository(db);
        Audit = new AuditRepository(db);
        Preferences = new PreferencesRepository(db);
        Vault = new VaultRepository(db);
    }

    public IProjectRepository Projects { get; }
    public IEnvironmentRepository Environments { get; }
    public ISecretRepository Secrets { get; }
    public ISecretVersionRepository SecretVersions { get; }
    public IConfigurationNodeRepository Nodes { get; }
    public IAuditRepository Audit { get; }
    public IPreferencesRepository Preferences { get; }
    public IVaultRepository Vault { get; }

    public async Task ExecuteAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await action(cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public ValueTask DisposeAsync() => _db.DisposeAsync();
}

internal sealed class ProjectRepository : IProjectRepository
{
    private readonly EnvSecretsDbContext _db;

    public ProjectRepository(EnvSecretsDbContext db) => _db = db;

    public Task<Project?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Projects.FirstOrDefaultAsync(project => project.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Project>> ListAsync(CancellationToken cancellationToken) =>
        await _db.Projects.ToListAsync(cancellationToken);

    public Task AddAsync(Project project, CancellationToken cancellationToken) =>
        _db.Projects.AddAsync(project, cancellationToken).AsTask();

    public void Remove(Project project) => _db.Projects.Remove(project);
}

internal sealed class EnvironmentRepository : IEnvironmentRepository
{
    private readonly EnvSecretsDbContext _db;

    public EnvironmentRepository(EnvSecretsDbContext db) => _db = db;

    public Task<ProjectEnvironment?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Environments.FirstOrDefaultAsync(environment => environment.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ProjectEnvironment>> ListByProjectAsync(Guid projectId, CancellationToken cancellationToken) =>
        await _db.Environments.Where(environment => environment.ProjectId == projectId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ProjectEnvironment>> ListAllAsync(CancellationToken cancellationToken) =>
        await _db.Environments.ToListAsync(cancellationToken);

    public Task<bool> NameExistsAsync(Guid projectId, string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        var trimmed = name.Trim().ToLower();
        return _db.Environments.AnyAsync(
            environment => environment.ProjectId == projectId
                && environment.Id != exceptId
                && environment.Name.ToLower() == trimmed,
            cancellationToken);
    }

    public Task AddAsync(ProjectEnvironment environment, CancellationToken cancellationToken) =>
        _db.Environments.AddAsync(environment, cancellationToken).AsTask();

    public void Remove(ProjectEnvironment environment) => _db.Environments.Remove(environment);
}

internal sealed class SecretRepository : ISecretRepository
{
    private readonly EnvSecretsDbContext _db;

    public SecretRepository(EnvSecretsDbContext db) => _db = db;

    public Task<Secret?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Secrets.FirstOrDefaultAsync(secret => secret.Id == id, cancellationToken);

    public Task<Secret?> FindByPathAsync(Guid environmentId, string path, CancellationToken cancellationToken) =>
        _db.Secrets.FirstOrDefaultAsync(secret => secret.EnvironmentId == environmentId && secret.Path == path, cancellationToken);

    public async Task<IReadOnlyList<Secret>> ListByEnvironmentAsync(Guid environmentId, CancellationToken cancellationToken) =>
        await _db.Secrets.Where(secret => secret.EnvironmentId == environmentId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Secret>> ListAllAsync(CancellationToken cancellationToken) =>
        await _db.Secrets.ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Secret>> SearchAsync(string term, CancellationToken cancellationToken)
    {
        var query = term.Trim().ToLower();
        return await _db.Secrets
            .Where(secret => secret.Name.ToLower().Contains(query)
                || secret.Path.ToLower().Contains(query)
                || secret.Description.ToLower().Contains(query))
            .ToListAsync(cancellationToken);
    }

    public Task AddAsync(Secret secret, CancellationToken cancellationToken) =>
        _db.Secrets.AddAsync(secret, cancellationToken).AsTask();

    public void Remove(Secret secret) => _db.Secrets.Remove(secret);
}

internal sealed class SecretVersionRepository : ISecretVersionRepository
{
    private readonly EnvSecretsDbContext _db;

    public SecretVersionRepository(EnvSecretsDbContext db) => _db = db;

    public Task AddAsync(SecretVersion version, CancellationToken cancellationToken) =>
        _db.SecretVersions.AddAsync(version, cancellationToken).AsTask();

    public async Task<IReadOnlyList<SecretVersion>> ListAsync(Guid secretId, CancellationToken cancellationToken) =>
        await _db.SecretVersions.Where(version => version.SecretId == secretId).OrderBy(version => version.VersionNumber).ToListAsync(cancellationToken);

    public Task<SecretVersion?> FindAsync(Guid secretId, int versionNumber, CancellationToken cancellationToken) =>
        _db.SecretVersions.FirstOrDefaultAsync(version => version.SecretId == secretId && version.VersionNumber == versionNumber, cancellationToken);

    public async Task RemoveForSecretAsync(Guid secretId, CancellationToken cancellationToken)
    {
        var versions = await _db.SecretVersions.Where(version => version.SecretId == secretId).ToListAsync(cancellationToken);
        _db.SecretVersions.RemoveRange(versions);
    }
}

internal sealed class ConfigurationNodeRepository : IConfigurationNodeRepository
{
    private readonly EnvSecretsDbContext _db;

    public ConfigurationNodeRepository(EnvSecretsDbContext db) => _db = db;

    public async Task<IReadOnlyList<ConfigurationNode>> ListByEnvironmentAsync(Guid environmentId, CancellationToken cancellationToken) =>
        await _db.ConfigurationNodes.Where(node => node.EnvironmentId == environmentId).ToListAsync(cancellationToken);

    public Task<ConfigurationNode?> FindByPathAsync(Guid environmentId, string path, CancellationToken cancellationToken) =>
        _db.ConfigurationNodes.FirstOrDefaultAsync(node => node.EnvironmentId == environmentId && node.Path == path, cancellationToken);

    public Task AddAsync(ConfigurationNode node, CancellationToken cancellationToken) =>
        _db.ConfigurationNodes.AddAsync(node, cancellationToken).AsTask();

    public void Remove(ConfigurationNode node) => _db.ConfigurationNodes.Remove(node);
}

internal sealed class AuditRepository : IAuditRepository
{
    private readonly EnvSecretsDbContext _db;

    public AuditRepository(EnvSecretsDbContext db) => _db = db;

    public Task AddAsync(AuditEvent auditEvent, CancellationToken cancellationToken) =>
        _db.AuditEvents.AddAsync(auditEvent, cancellationToken).AsTask();

    public async Task<IReadOnlyList<AuditEvent>> ListRecentAsync(int take, CancellationToken cancellationToken) =>
        await _db.AuditEvents.OrderByDescending(audit => audit.OccurredAtUtc).Take(take).ToListAsync(cancellationToken);
}

internal sealed class PreferencesRepository : IPreferencesRepository
{
    private readonly EnvSecretsDbContext _db;

    public PreferencesRepository(EnvSecretsDbContext db) => _db = db;

    public Task<UserPreferences?> GetAsync(CancellationToken cancellationToken) =>
        _db.Preferences.FirstOrDefaultAsync(cancellationToken);

    public Task AddAsync(UserPreferences preferences, CancellationToken cancellationToken) =>
        _db.Preferences.AddAsync(preferences, cancellationToken).AsTask();
}

internal sealed class VaultRepository : IVaultRepository
{
    private readonly EnvSecretsDbContext _db;

    public VaultRepository(EnvSecretsDbContext db) => _db = db;

    public Task<VaultMetadata?> GetAsync(CancellationToken cancellationToken) =>
        _db.Vaults.FirstOrDefaultAsync(cancellationToken);

    public Task AddAsync(VaultMetadata metadata, CancellationToken cancellationToken) =>
        _db.Vaults.AddAsync(metadata, cancellationToken).AsTask();
}
