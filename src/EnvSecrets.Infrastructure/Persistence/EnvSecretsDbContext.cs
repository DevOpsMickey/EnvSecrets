using EnvSecrets.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EnvSecrets.Infrastructure.Persistence;

/// <summary>
/// SQLite database for the local vault. Secret values are stored only as ciphertext.
/// </summary>
public sealed class EnvSecretsDbContext : DbContext
{
    /// <summary>Creates the context.</summary>
    public EnvSecretsDbContext(DbContextOptions<EnvSecretsDbContext> options)
        : base(options)
    {
    }

    /// <summary>Projects.</summary>
    public DbSet<Project> Projects => Set<Project>();

    /// <summary>Environments.</summary>
    public DbSet<ProjectEnvironment> Environments => Set<ProjectEnvironment>();

    /// <summary>Secrets.</summary>
    public DbSet<Secret> Secrets => Set<Secret>();

    /// <summary>Secret versions.</summary>
    public DbSet<SecretVersion> SecretVersions => Set<SecretVersion>();

    /// <summary>Configuration nodes.</summary>
    public DbSet<ConfigurationNode> ConfigurationNodes => Set<ConfigurationNode>();

    /// <summary>Audit events.</summary>
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    /// <summary>Preferences.</summary>
    public DbSet<UserPreferences> Preferences => Set<UserPreferences>();

    /// <summary>Vault header.</summary>
    public DbSet<VaultMetadata> Vaults => Set<VaultMetadata>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EnvSecretsDbContext).Assembly);
    }
}
