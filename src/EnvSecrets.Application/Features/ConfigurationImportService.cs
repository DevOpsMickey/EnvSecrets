using EnvSecrets.Application.Abstractions;
using EnvSecrets.Application.DTOs;
using EnvSecrets.Application.Exceptions;
using EnvSecrets.Application.ImportExport;
using EnvSecrets.Domain.Entities;
using EnvSecrets.Domain.Enums;
using EnvSecrets.Domain.Rules;

namespace EnvSecrets.Application.Features;

/// <summary>Imports JSON configuration into an environment.</summary>
public sealed class ConfigurationImportService
{
    private readonly IUnitOfWorkFactory _factory;
    private readonly SecretService _secrets;
    private readonly ProjectService _projects;

    /// <summary>Creates the service.</summary>
    public ConfigurationImportService(IUnitOfWorkFactory factory, IClock clock, IVaultSession vault)
    {
        _factory = factory;
        _secrets = new SecretService(factory, clock, vault);
        _projects = new ProjectService(factory, clock);
    }

    /// <summary>Validates JSON and returns the parsed tree.</summary>
    public IReadOnlyList<ParsedNode> Parse(string json) => JsonConfigurationCodec.Parse(json);

    /// <summary>Compares JSON with the stored tree. Sensitive values are not included in the preview.</summary>
    public async Task<IReadOnlyList<ImportDiffEntry>> PreviewAsync(Guid environmentId, string json, CancellationToken cancellationToken)
    {
        var parsed = JsonConfigurationCodec.Parse(json);
        await using var work = _factory.Create();
        var environment = await work.Environments.FindAsync(environmentId, cancellationToken) ?? throw new AppException("Environment.NotFound");
        _ = environment;
        var existing = await LoadAsync(work, environmentId, cancellationToken);
        var incoming = parsed.ToDictionary(node => node.Path, StringComparer.Ordinal);
        var rows = new List<ImportDiffEntry>();

        foreach (var node in parsed)
        {
            existing.TryGetValue(node.Path, out var current);
            var change = Classify(node, current);
            var sensitive = node.Kind == ConfigurationNodeKind.Value && Sensitivity.IsSensitiveName(node.Name, node.CanonicalValue);
            rows.Add(new ImportDiffEntry(
                node.Path,
                node.Name,
                node.Kind,
                node.ValueType,
                change,
                sensitive,
                sensitive ? null : current?.Canonical,
                sensitive ? null : node.CanonicalValue,
                change is ImportChangeKind.Added or ImportChangeKind.Modified));
        }

        foreach (var current in existing.Values.Where(node => !incoming.ContainsKey(node.Path)))
        {
            rows.Add(new ImportDiffEntry(
                current.Path,
                current.Name,
                current.Kind,
                current.ValueType,
                ImportChangeKind.Missing,
                current.IsSensitive,
                current.IsSensitive ? null : current.Canonical,
                null,
                false));
        }

        return rows;
    }

    /// <summary>Applies a confirmed selection in one transaction.</summary>
    public async Task<ImportResult> ApplyAsync(Guid environmentId, string json, ImportApplyRequest request, CancellationToken cancellationToken)
        => await ApplyCoreAsync(environmentId, json, request, "config.imported", cancellationToken);

    /// <summary>Imports dotenv entries as root-level string values.</summary>
    public async Task<ImportResult> ApplyDotEnvAsync(Guid environmentId, string content, ImportApplyRequest request, CancellationToken cancellationToken)
    {
        var entries = DotEnvCodec.Parse(content);
        var json = "{" + string.Join(',', entries.Select(entry => Quote(entry.Key) + ":" + Quote(entry.Value ?? string.Empty))) + "}";
        return await ApplyCoreAsync(environmentId, json, request, "dotenv.imported", cancellationToken);
    }

    private async Task<ImportResult> ApplyCoreAsync(Guid environmentId, string json, ImportApplyRequest request, string auditCode, CancellationToken cancellationToken)
    {
        if (request.ExactSync && !request.ExactSyncConfirmed)
        {
            throw new AppException("Configuration.Sync.ConfirmationRequired");
        }

        var parsed = JsonConfigurationCodec.Parse(json);
        var selected = request.SelectedPaths.ToHashSet(StringComparer.Ordinal);
        var created = 0;
        var updated = 0;
        var deleted = 0;

        await using var work = _factory.Create();
        await work.ExecuteAsync(async ct =>
        {
            var environment = await work.Environments.FindAsync(environmentId, ct) ?? throw new AppException("Environment.NotFound");
            var existing = await LoadAsync(work, environmentId, ct);
            var ids = existing.ToDictionary(pair => pair.Key, pair => pair.Value.Node.Id, StringComparer.Ordinal);
            var needed = new HashSet<string>(selected, StringComparer.Ordinal);
            foreach (var path in selected.ToArray())
            {
                var parent = path;
                while (!string.IsNullOrEmpty(parent))
                {
                    needed.Add(parent);
                    parent = JsonPointer.Parent(parent);
                }
            }

            foreach (var node in parsed.Where(node => needed.Contains(node.Path)))
            {
                var sensitive = ResolveSensitive(node, request);
                if (!existing.TryGetValue(node.Path, out var current))
                {
                    var parentId = node.ParentPath is null ? (Guid?)null : ids[node.ParentPath];
                    if (node.Kind == ConfigurationNodeKind.Value)
                    {
                        var secret = _secrets.CreateSecret(environmentId, node.Name, node.Path, null, ClassifyType(node.Name, sensitive), node.ValueType, sensitive, node.CanonicalValue);
                        var createdNode = ConfigurationNode.CreateValue(environmentId, parentId, secret.Id, node.Name, node.Path, node.SortOrder, node.ValueType);
                        await work.Secrets.AddAsync(secret, ct);
                        await work.SecretVersions.AddAsync(SecretVersion.Create(secret.Id, 1, SecretVersionChangeType.Created, new Domain.Common.ProtectedPayload(secret.FormatVersion, secret.EncryptedValue, secret.Nonce, secret.AuthenticationTag), "Imported", null, _projects.Audit(null, AuditedEntityType.Secret, secret.Id, AuditAction.SecretCreated, "Imported").OccurredAtUtc), ct);
                        await work.Nodes.AddAsync(createdNode, ct);
                        ids[node.Path] = createdNode.Id;
                        existing[node.Path] = new StoredNode(createdNode, secret, node.CanonicalValue, sensitive);
                        created++;
                    }
                    else
                    {
                        var kind = node.Kind;
                        var createdNode = ConfigurationNode.CreateStructure(environmentId, parentId, node.Name, node.Path, node.SortOrder, kind);
                        await work.Nodes.AddAsync(createdNode, ct);
                        ids[node.Path] = createdNode.Id;
                        existing[node.Path] = new StoredNode(createdNode, null, null, false);
                        created++;
                    }
                }
                else if (node.Kind == ConfigurationNodeKind.Value && selected.Contains(node.Path))
                {
                    var secret = current.Secret ?? throw new AppException("Configuration.Node.SecretMissing");
                    var typeChanged = current.ValueType != node.ValueType;
                    var valueChanged = typeChanged || !string.Equals(current.Canonical, node.CanonicalValue, StringComparison.Ordinal);
                    if (valueChanged || current.IsSensitive != sensitive)
                    {
                        secret.UpdateMetadata(node.Name, secret.Description, ClassifyType(node.Name, sensitive), sensitive);
                        secret.ChangeValueType(node.ValueType);
                        current.Node.SetValueType(node.ValueType);
                        if (valueChanged)
                        {
                            var version = secret.ReplaceProtectedValue(_secrets.Protect(secret.Id, secret.CurrentVersionNumber + 1, node.ValueType, node.CanonicalValue));
                            await work.SecretVersions.AddAsync(SecretVersion.Create(secret.Id, version, SecretVersionChangeType.Updated, new Domain.Common.ProtectedPayload(secret.FormatVersion, secret.EncryptedValue, secret.Nonce, secret.AuthenticationTag), "Imported update", null, _projects.Audit(null, AuditedEntityType.Secret, secret.Id, AuditAction.SecretUpdated, "Imported update").OccurredAtUtc), ct);
                        }

                        updated++;
                    }
                }
            }

            if (request.ExactSync)
            {
                var incoming = parsed.Select(node => node.Path).ToHashSet(StringComparer.Ordinal);
                foreach (var stale in existing.Values.Where(node => !incoming.Contains(node.Path)).OrderByDescending(node => node.Path.Length))
                {
                    if (stale.Secret is not null)
                    {
                        await work.SecretVersions.RemoveForSecretAsync(stale.Secret.Id, ct);
                        work.Secrets.Remove(stale.Secret);
                    }

                    work.Nodes.Remove(stale.Node);
                    deleted++;
                }
            }

            await work.Audit.AddAsync(_projects.Audit(environment.ProjectId, AuditedEntityType.Configuration, environment.Id, AuditAction.ConfigurationImported, auditCode), ct);
        }, cancellationToken);

        return new ImportResult(created, updated, deleted);
    }

    private async Task<Dictionary<string, StoredNode>> LoadAsync(IUnitOfWork work, Guid environmentId, CancellationToken cancellationToken)
    {
        var nodes = await work.Nodes.ListByEnvironmentAsync(environmentId, cancellationToken);
        var secrets = await work.Secrets.ListByEnvironmentAsync(environmentId, cancellationToken);
        var secretMap = secrets.ToDictionary(secret => secret.Id);
        var result = new Dictionary<string, StoredNode>(StringComparer.Ordinal);
        foreach (var node in nodes)
        {
            Secret? secret = null;
            string? canonical = null;
            var sensitive = false;
            if (node.SecretId is Guid secretId && secretMap.TryGetValue(secretId, out secret))
            {
                sensitive = secret.IsSensitive;
                canonical = _secrets.ReadCanonical(secret);
            }

            result[node.Path] = new StoredNode(node, secret, canonical, sensitive);
        }

        return result;
    }

    private static ImportChangeKind Classify(ParsedNode node, StoredNode? current)
    {
        if (current is null)
        {
            return ImportChangeKind.Added;
        }

        if (node.Kind != current.Kind || node.ValueType != current.ValueType)
        {
            return ImportChangeKind.Modified;
        }

        if (node.Kind != ConfigurationNodeKind.Value)
        {
            return ImportChangeKind.Unchanged;
        }

        return string.Equals(node.CanonicalValue, current.Canonical, StringComparison.Ordinal)
            ? ImportChangeKind.Unchanged
            : ImportChangeKind.Modified;
    }

    private static bool ResolveSensitive(ParsedNode node, ImportApplyRequest request)
    {
        if (request.SensitivityOverrides is not null && request.SensitivityOverrides.TryGetValue(node.Path, out var overridden))
        {
            return overridden;
        }

        return node.Kind == ConfigurationNodeKind.Value && Sensitivity.IsSensitiveName(node.Name, node.CanonicalValue);
    }

    private static SecretType ClassifyType(string name, bool sensitive)
    {
        if (!sensitive)
        {
            return SecretType.Generic;
        }

        var compact = new string(name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        if (compact.Contains("password", StringComparison.Ordinal) || compact.Contains("pwd", StringComparison.Ordinal))
        {
            return SecretType.Password;
        }

        if (compact.Contains("connectionstring", StringComparison.Ordinal))
        {
            return SecretType.ConnectionString;
        }

        if (compact.Contains("private", StringComparison.Ordinal))
        {
            return SecretType.PrivateKey;
        }

        if (compact.Contains("token", StringComparison.Ordinal))
        {
            return SecretType.AccessToken;
        }

        return SecretType.Generic;
    }

    private static string Quote(string value) => "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal).Replace("\r", "\\r", StringComparison.Ordinal) + "\"";

    private sealed record StoredNode(ConfigurationNode Node, Secret? Secret, string? Canonical, bool IsSensitive)
    {
        public string Path => Node.Path;
        public string Name => Node.Name;
        public ConfigurationNodeKind Kind => Node.Kind;
        public JsonValueType ValueType => Node.ValueType;
    }
}
