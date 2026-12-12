using System.Text;
using EnvSecrets.Application.Abstractions;
using EnvSecrets.Application.DTOs;
using EnvSecrets.Application.Exceptions;
using EnvSecrets.Application.ImportExport;
using EnvSecrets.Domain.Common;
using EnvSecrets.Domain.Entities;
using EnvSecrets.Domain.Enums;
using EnvSecrets.Domain.Rules;

namespace EnvSecrets.Application.Features;

/// <summary>Secret and configuration-tree use cases.</summary>
public sealed class SecretService
{
    private readonly IUnitOfWorkFactory _factory;
    private readonly IVaultSession _vault;
    private readonly ProjectService _projects;

    /// <summary>Creates the service.</summary>
    public SecretService(IUnitOfWorkFactory factory, IClock clock, IVaultSession vault)
    {
        _factory = factory;
        _vault = vault;
        _projects = new ProjectService(factory, clock);
    }

    /// <summary>Returns the configuration tree of an environment.</summary>
    public async Task<IReadOnlyList<ConfigurationTreeNode>> GetTreeAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        _ = await RequireEnvironment(work, environmentId, cancellationToken);
        var nodes = await work.Nodes.ListByEnvironmentAsync(environmentId, cancellationToken);
        var secrets = await work.Secrets.ListByEnvironmentAsync(environmentId, cancellationToken);
        var secretMap = secrets.ToDictionary(secret => secret.Id);
        var lookup = nodes.ToLookup(node => node.ParentId);
        ConfigurationTreeNode Build(ConfigurationNode node)
        {
            secretMap.TryGetValue(node.SecretId ?? Guid.Empty, out var secret);
            var treeNode = new ConfigurationTreeNode
            {
                Id = node.Id,
                ParentId = node.ParentId,
                SecretId = node.SecretId,
                Name = node.Name,
                Path = node.Path,
                Kind = node.Kind,
                ValueType = node.ValueType,
                IsSensitive = secret?.IsSensitive ?? false,
                SortOrder = node.SortOrder
            };
            foreach (var child in lookup[node.Id].OrderBy(child => child.SortOrder))
            {
                treeNode.Children.Add(Build(child));
            }

            return treeNode;
        }

        return lookup[null].OrderBy(node => node.SortOrder).Select(Build).ToArray();
    }

    /// <summary>Searches secret metadata. Values are not returned.</summary>
    public async Task<IReadOnlyList<SecretSummary>> SearchAsync(string term, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        var secrets = await work.Secrets.SearchAsync(term, cancellationToken);
        return secrets.Select(ToSummary).ToArray();
    }

    /// <summary>Returns metadata for one secret.</summary>
    public async Task<SecretSummary> GetAsync(Guid secretId, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        var secret = await RequireSecret(work, secretId, cancellationToken);
        return ToSummary(secret);
    }

    /// <summary>Creates a root-level secret.</summary>
    public async Task<Guid> CreateAsync(
        Guid environmentId,
        string name,
        string? description,
        SecretType secretType,
        JsonValueType valueType,
        bool isSensitive,
        string? canonicalValue,
        CancellationToken cancellationToken)
    {
        RequireUnlocked();
        var path = JsonPointer.Combine(null, name);
        await using var work = _factory.Create();
        Guid id = Guid.Empty;
        await work.ExecuteAsync(async ct =>
        {
            var environment = await RequireEnvironment(work, environmentId, ct);
            if (await work.Secrets.FindByPathAsync(environmentId, path, ct) is not null)
            {
                throw new AppException("Secret.Path.Duplicate");
            }

            var secret = CreateSecret(environmentId, name, path, description, secretType, valueType, isSensitive, canonicalValue);
            var node = ConfigurationNode.CreateValue(environmentId, null, secret.Id, name, path, await NextSort(work, environmentId, null, ct), valueType);
            await work.Secrets.AddAsync(secret, ct);
            await work.SecretVersions.AddAsync(Version(secret, 1, SecretVersionChangeType.Created, "Created"), ct);
            await work.Nodes.AddAsync(node, ct);
            await work.Audit.AddAsync(_projects.Audit(environment.ProjectId, AuditedEntityType.Secret, secret.Id, AuditAction.SecretCreated, $"Created secret {secret.Path}"), ct);
            id = secret.Id;
        }, cancellationToken);
        return id;
    }

    /// <summary>Updates metadata. A value change also writes a new version.</summary>
    public async Task UpdateAsync(
        Guid secretId,
        string name,
        string? description,
        SecretType secretType,
        bool isSensitive,
        string? canonicalValue,
        bool valueChanged,
        CancellationToken cancellationToken)
    {
        RequireUnlocked();
        await using var work = _factory.Create();
        await work.ExecuteAsync(async ct =>
        {
            var secret = await RequireSecret(work, secretId, ct);
            var environment = await RequireEnvironment(work, secret.EnvironmentId, ct);
            secret.UpdateMetadata(name, description, secretType, isSensitive);
            if (valueChanged)
            {
                var version = secret.ReplaceProtectedValue(Protect(secret.Id, secret.CurrentVersionNumber + 1, secret.ValueType, canonicalValue));
                await work.SecretVersions.AddAsync(Version(secret, version, SecretVersionChangeType.Updated, "Updated value"), ct);
            }

            await work.Audit.AddAsync(_projects.Audit(environment.ProjectId, AuditedEntityType.Secret, secret.Id, AuditAction.SecretUpdated, $"Updated secret {secret.Path}"), ct);
        }, cancellationToken);
    }

    /// <summary>Reveals a value. The returned string cannot be wiped; callers should drop it when the field is hidden.</summary>
    public async Task<string?> RevealAsync(Guid secretId, CancellationToken cancellationToken)
    {
        RequireUnlocked();
        await using var work = _factory.Create();
        string? revealed = null;
        await work.ExecuteAsync(async ct =>
        {
            var secret = await RequireSecret(work, secretId, ct);
            var environment = await RequireEnvironment(work, secret.EnvironmentId, ct);
            revealed = ReadCanonical(secret);
            await work.Audit.AddAsync(_projects.Audit(environment.ProjectId, AuditedEntityType.Secret, secret.Id, AuditAction.SecretViewed, $"Viewed secret {secret.Path}"), ct);
        }, cancellationToken);
        return revealed;
    }

    /// <summary>Returns the value for a clipboard copy and records the action.</summary>
    public async Task<string?> CopyAsync(Guid secretId, CancellationToken cancellationToken)
    {
        RequireUnlocked();
        await using var work = _factory.Create();
        string? revealed = null;
        await work.ExecuteAsync(async ct =>
        {
            var secret = await RequireSecret(work, secretId, ct);
            var environment = await RequireEnvironment(work, secret.EnvironmentId, ct);
            revealed = ReadCanonical(secret);
            await work.Audit.AddAsync(_projects.Audit(environment.ProjectId, AuditedEntityType.Secret, secret.Id, AuditAction.SecretCopied, $"Copied secret {secret.Path}"), ct);
        }, cancellationToken);
        return revealed;
    }

    /// <summary>Deletes a secret and its node and history.</summary>
    public async Task DeleteAsync(Guid secretId, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        await work.ExecuteAsync(async ct =>
        {
            var secret = await RequireSecret(work, secretId, ct);
            var environment = await RequireEnvironment(work, secret.EnvironmentId, ct);
            var nodes = await work.Nodes.ListByEnvironmentAsync(secret.EnvironmentId, ct);
            var node = nodes.FirstOrDefault(item => item.SecretId == secret.Id);
            await work.SecretVersions.RemoveForSecretAsync(secret.Id, ct);
            if (node is not null)
            {
                work.Nodes.Remove(node);
            }

            work.Secrets.Remove(secret);
            await work.Audit.AddAsync(_projects.Audit(environment.ProjectId, AuditedEntityType.Secret, secret.Id, AuditAction.SecretDeleted, $"Deleted secret {secret.Path}"), ct);
        }, cancellationToken);
    }

    /// <summary>Lists version metadata.</summary>
    public async Task<IReadOnlyList<SecretVersionSummary>> ListVersionsAsync(Guid secretId, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        var secret = await RequireSecret(work, secretId, cancellationToken);
        var versions = await work.SecretVersions.ListAsync(secretId, cancellationToken);
        return versions
            .OrderBy(version => version.VersionNumber)
            .Select(version => new SecretVersionSummary(
                version.Id,
                version.VersionNumber,
                version.ChangeType,
                version.ChangeDescription,
                version.ActorId,
                version.CreatedAtUtc,
                version.VersionNumber == secret.CurrentVersionNumber))
            .ToArray();
    }

    /// <summary>Compares two versions. Sensitive values stay hidden unless <paramref name="reveal"/> is true.</summary>
    public async Task<SecretVersionComparison> CompareAsync(Guid secretId, int leftVersion, int rightVersion, bool reveal, CancellationToken cancellationToken)
    {
        if (reveal)
        {
            RequireUnlocked();
        }

        await using var work = _factory.Create();
        var secret = await RequireSecret(work, secretId, cancellationToken);
        var versions = await work.SecretVersions.ListAsync(secretId, cancellationToken);
        var left = versions.FirstOrDefault(version => version.VersionNumber == leftVersion) ?? throw new AppException("Secret.Version.NotFound");
        var right = versions.FirstOrDefault(version => version.VersionNumber == rightVersion) ?? throw new AppException("Secret.Version.NotFound");
        if (!reveal)
        {
            return new SecretVersionComparison(leftVersion, rightVersion, false, true, null, null);
        }

        var leftText = ReadVersion(secret, left);
        var rightText = ReadVersion(secret, right);
        return new SecretVersionComparison(
            leftVersion,
            rightVersion,
            string.Equals(leftText, rightText, StringComparison.Ordinal),
            false,
            leftText,
            rightText);
    }

    /// <summary>Restores a previous value by writing a new version.</summary>
    public async Task RestoreAsync(Guid secretId, int versionNumber, CancellationToken cancellationToken)
    {
        RequireUnlocked();
        await using var work = _factory.Create();
        await work.ExecuteAsync(async ct =>
        {
            var secret = await RequireSecret(work, secretId, ct);
            var environment = await RequireEnvironment(work, secret.EnvironmentId, ct);
            var versions = await work.SecretVersions.ListAsync(secretId, ct);
            var source = versions.FirstOrDefault(version => version.VersionNumber == versionNumber) ?? throw new AppException("Secret.Version.NotFound");
            var canonical = ReadVersion(secret, source);
            var next = secret.ReplaceProtectedValue(Protect(secret.Id, secret.CurrentVersionNumber + 1, secret.ValueType, canonical));
            await work.SecretVersions.AddAsync(Version(secret, next, SecretVersionChangeType.Restored, $"Restored version {versionNumber}"), ct);
            await work.Audit.AddAsync(_projects.Audit(environment.ProjectId, AuditedEntityType.Secret, secret.Id, AuditAction.SecretRestored, $"Restored secret {secret.Path} from version {versionNumber}"), ct);
        }, cancellationToken);
    }

    /// <summary>Duplicates a secret at a new root path.</summary>
    public Task<Guid> DuplicateAsync(Guid secretId, string newName, CancellationToken cancellationToken)
    {
        RequireUnlocked();
        return DuplicateCoreAsync(secretId, newName, cancellationToken);
    }

    private async Task<Guid> DuplicateCoreAsync(Guid secretId, string newName, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        Guid created = Guid.Empty;
        await work.ExecuteAsync(async ct =>
        {
            var secret = await RequireSecret(work, secretId, ct);
            var canonical = ReadCanonical(secret);
            created = Guid.Empty;
            var path = JsonPointer.Combine(null, newName);
            if (await work.Secrets.FindByPathAsync(secret.EnvironmentId, path, ct) is not null)
            {
                throw new AppException("Secret.Path.Duplicate");
            }

            var copy = CreateSecret(secret.EnvironmentId, newName, path, secret.Description, secret.SecretType, secret.ValueType, secret.IsSensitive, canonical);
            var node = ConfigurationNode.CreateValue(secret.EnvironmentId, null, copy.Id, newName, path, await NextSort(work, secret.EnvironmentId, null, ct), secret.ValueType);
            await work.Secrets.AddAsync(copy, ct);
            await work.SecretVersions.AddAsync(Version(copy, 1, SecretVersionChangeType.Created, "Duplicated"), ct);
            await work.Nodes.AddAsync(node, ct);
            var environment = await RequireEnvironment(work, secret.EnvironmentId, ct);
            await work.Audit.AddAsync(_projects.Audit(environment.ProjectId, AuditedEntityType.Secret, copy.Id, AuditAction.SecretCreated, $"Duplicated secret {secret.Path}"), ct);
            created = copy.Id;
        }, cancellationToken);
        return created;
    }

    internal Secret CreateSecret(Guid environmentId, string name, string path, string? description, SecretType secretType, JsonValueType valueType, bool isSensitive, string? canonicalValue)
    {
        var secretId = Guid.NewGuid();
        var payload = Protect(secretId, 1, valueType, canonicalValue);
        return Secret.Create(environmentId, name, path, description, secretType, valueType, isSensitive, payload, secretId);
    }

    internal ProtectedPayload Protect(Guid secretId, int version, JsonValueType valueType, string? canonicalValue)
    {
        var text = valueType == JsonValueType.Null ? string.Empty : canonicalValue ?? string.Empty;
        var bytes = Encoding.UTF8.GetBytes(text);
        try
        {
            return _vault.Protect(secretId, version, bytes);
        }
        finally
        {
            CryptographicClear(bytes);
        }
    }

    internal string? ReadCanonical(Secret secret)
    {
        var plaintext = _vault.Unprotect(secret.Id, secret.CurrentVersionNumber, secret.FormatVersion, secret.EncryptedValue, secret.Nonce, secret.AuthenticationTag);
        try
        {
            return secret.ValueType == JsonValueType.Null ? null : Encoding.UTF8.GetString(plaintext);
        }
        finally
        {
            CryptographicClear(plaintext);
        }
    }

    private string? ReadVersion(Secret secret, SecretVersion version)
    {
        var plaintext = _vault.Unprotect(secret.Id, version.VersionNumber, version.FormatVersion, version.EncryptedValue, version.Nonce, version.AuthenticationTag);
        try
        {
            return secret.ValueType == JsonValueType.Null ? null : Encoding.UTF8.GetString(plaintext);
        }
        finally
        {
            CryptographicClear(plaintext);
        }
    }

    private SecretVersion Version(Secret secret, int number, SecretVersionChangeType changeType, string description)
    {
        var payload = new ProtectedPayload(secret.FormatVersion, secret.EncryptedValue, secret.Nonce, secret.AuthenticationTag);
        return SecretVersion.Create(secret.Id, number, changeType, payload, description, null, _projects.Audit(null, AuditedEntityType.Secret, secret.Id, AuditAction.SecretCreated, description).OccurredAtUtc);
    }

    private void RequireUnlocked()
    {
        if (!_vault.IsUnlocked)
        {
            throw new AppException("Vault.Locked");
        }
    }

    private static async Task<int> NextSort(IUnitOfWork work, Guid environmentId, Guid? parentId, CancellationToken cancellationToken)
    {
        var nodes = await work.Nodes.ListByEnvironmentAsync(environmentId, cancellationToken);
        var siblings = nodes.Where(node => node.ParentId == parentId).ToArray();
        return siblings.Length == 0 ? 0 : siblings.Max(node => node.SortOrder) + 1;
    }

    private static async Task<ProjectEnvironment> RequireEnvironment(IUnitOfWork work, Guid id, CancellationToken cancellationToken)
    {
        return await work.Environments.FindAsync(id, cancellationToken) ?? throw new AppException("Environment.NotFound");
    }

    private static async Task<Secret> RequireSecret(IUnitOfWork work, Guid id, CancellationToken cancellationToken)
    {
        return await work.Secrets.FindAsync(id, cancellationToken) ?? throw new AppException("Secret.NotFound");
    }

    private static SecretSummary ToSummary(Secret secret) => new(
        secret.Id,
        secret.EnvironmentId,
        secret.Name,
        secret.Description,
        secret.Path,
        secret.SecretType,
        secret.ValueType,
        secret.IsSensitive,
        secret.CurrentVersionNumber,
        secret.CreatedAtUtc,
        secret.UpdatedAtUtc);

    private static void CryptographicClear(byte[] bytes)
    {
        System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes);
    }
}
