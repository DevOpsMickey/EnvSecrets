using EnvSecrets.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnvSecrets.Infrastructure.Persistence;

internal static class Utc
{
    public static PropertyBuilder<DateTime> AsUtc(this PropertyBuilder<DateTime> builder) =>
        builder.HasConversion(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

    public static PropertyBuilder<DateTime?> AsUtc(this PropertyBuilder<DateTime?> builder) =>
        builder.HasConversion(value => value, value => value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : value);
}

internal sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.ToTable("Projects");
        builder.HasKey(project => project.Id);
        builder.Property(project => project.Name).HasMaxLength(100).IsRequired();
        builder.Property(project => project.Description).HasMaxLength(2000).IsRequired();
        builder.Property(project => project.IconKey).HasMaxLength(64).IsRequired();
        builder.Property(project => project.ColorKey).HasMaxLength(32).IsRequired();
        builder.Property(project => project.CreatedAtUtc).AsUtc();
        builder.Property(project => project.UpdatedAtUtc).AsUtc();
    }
}

internal sealed class EnvironmentConfiguration : IEntityTypeConfiguration<ProjectEnvironment>
{
    public void Configure(EntityTypeBuilder<ProjectEnvironment> builder)
    {
        builder.ToTable("Environments");
        builder.HasKey(environment => environment.Id);
        builder.Property(environment => environment.Name).HasMaxLength(100).IsRequired();
        builder.Property(environment => environment.Description).HasMaxLength(2000).IsRequired();
        builder.Property(environment => environment.IconKey).HasMaxLength(64).IsRequired();
        builder.Property(environment => environment.ColorKey).HasMaxLength(32).IsRequired();
        builder.Property(environment => environment.CreatedAtUtc).AsUtc();
        builder.Property(environment => environment.UpdatedAtUtc).AsUtc();
        builder.HasIndex(environment => new { environment.ProjectId, environment.Name });
    }
}

internal sealed class SecretConfiguration : IEntityTypeConfiguration<Secret>
{
    public void Configure(EntityTypeBuilder<Secret> builder)
    {
        builder.ToTable("Secrets");
        builder.HasKey(secret => secret.Id);
        builder.Property(secret => secret.Name).HasMaxLength(256).IsRequired();
        builder.Property(secret => secret.Description).HasMaxLength(2000).IsRequired();
        builder.Property(secret => secret.Path).HasMaxLength(1024).IsRequired();
        builder.Property(secret => secret.EncryptedValue).IsRequired();
        builder.Property(secret => secret.Nonce).IsRequired();
        builder.Property(secret => secret.AuthenticationTag).IsRequired();
        builder.Property(secret => secret.CreatedAtUtc).AsUtc();
        builder.Property(secret => secret.UpdatedAtUtc).AsUtc();
        builder.HasIndex(secret => new { secret.EnvironmentId, secret.Path }).IsUnique();
    }
}

internal sealed class SecretVersionConfiguration : IEntityTypeConfiguration<SecretVersion>
{
    public void Configure(EntityTypeBuilder<SecretVersion> builder)
    {
        builder.ToTable("SecretVersions");
        builder.HasKey(version => version.Id);
        builder.Property(version => version.ChangeDescription).HasMaxLength(500).IsRequired();
        builder.Property(version => version.ActorId).HasMaxLength(200);
        builder.Property(version => version.EncryptedValue).IsRequired();
        builder.Property(version => version.Nonce).IsRequired();
        builder.Property(version => version.AuthenticationTag).IsRequired();
        builder.Property(version => version.CreatedAtUtc).AsUtc();
        builder.HasIndex(version => new { version.SecretId, version.VersionNumber }).IsUnique();
    }
}

internal sealed class ConfigurationNodeConfiguration : IEntityTypeConfiguration<ConfigurationNode>
{
    public void Configure(EntityTypeBuilder<ConfigurationNode> builder)
    {
        builder.ToTable("ConfigurationNodes");
        builder.HasKey(node => node.Id);
        builder.Property(node => node.Name).HasMaxLength(256).IsRequired();
        builder.Property(node => node.Path).HasMaxLength(1024).IsRequired();
        builder.Property(node => node.CreatedAtUtc).AsUtc();
        builder.Property(node => node.UpdatedAtUtc).AsUtc();
        builder.HasIndex(node => new { node.EnvironmentId, node.Path }).IsUnique();
    }
}

internal sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.ToTable("AuditEvents");
        builder.HasKey(audit => audit.Id);
        builder.Property(audit => audit.Description).HasMaxLength(500).IsRequired();
        builder.Property(audit => audit.ActorId).HasMaxLength(200);
        builder.Property(audit => audit.OccurredAtUtc).AsUtc();
        builder.HasIndex(audit => audit.OccurredAtUtc);
    }
}

internal sealed class UserPreferencesConfiguration : IEntityTypeConfiguration<UserPreferences>
{
    public void Configure(EntityTypeBuilder<UserPreferences> builder)
    {
        builder.ToTable("UserPreferences");
        builder.HasKey(preferences => preferences.Id);
        builder.Property(preferences => preferences.AccentColor).HasMaxLength(32).IsRequired();
        builder.Property(preferences => preferences.StartupSection).HasMaxLength(32).IsRequired();
        builder.Property(preferences => preferences.DateFormat).HasMaxLength(32).IsRequired();
        builder.Property(preferences => preferences.TimeFormat).HasMaxLength(32).IsRequired();
        builder.Property(preferences => preferences.CreatedAtUtc).AsUtc();
        builder.Property(preferences => preferences.UpdatedAtUtc).AsUtc();
    }
}

internal sealed class VaultMetadataConfiguration : IEntityTypeConfiguration<VaultMetadata>
{
    public void Configure(EntityTypeBuilder<VaultMetadata> builder)
    {
        builder.ToTable("VaultMetadata");
        builder.HasKey(vault => vault.Id);
        builder.Property(vault => vault.CreatedAtUtc).AsUtc();
        builder.Property(vault => vault.UpdatedAtUtc).AsUtc();
    }
}
