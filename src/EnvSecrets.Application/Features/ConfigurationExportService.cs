using EnvSecrets.Application.Abstractions;
using EnvSecrets.Application.DTOs;
using EnvSecrets.Application.Exceptions;
using EnvSecrets.Application.ImportExport;
using EnvSecrets.Domain.Enums;
using EnvSecrets.Domain.Rules;

namespace EnvSecrets.Application.Features;

/// <summary>Exports configuration. Sanitized export does not decrypt sensitive values.</summary>
public sealed class ConfigurationExportService
{
    private readonly IUnitOfWorkFactory _factory;
    private readonly SecretService _secrets;
    private readonly ProjectService _projects;

    /// <summary>Creates the service.</summary>
    public ConfigurationExportService(IUnitOfWorkFactory factory, IClock clock, IVaultSession vault)
    {
        _factory = factory;
        _secrets = new SecretService(factory, clock, vault);
        _projects = new ProjectService(factory, clock);
    }

    /// <summary>Exports one environment as JSON.</summary>
    public async Task<string> ExportJsonAsync(
        Guid environmentId,
        bool includeSecrets,
        bool confirmed,
        IReadOnlyCollection<string>? selectedPaths,
        CancellationToken cancellationToken)
    {
        if (includeSecrets && !confirmed)
        {
            throw new AppException("Configuration.Export.ConfirmationRequired");
        }

        await using var work = _factory.Create();
        string json = "{}";
        await work.ExecuteAsync(async ct =>
        {
            var environment = await work.Environments.FindAsync(environmentId, ct) ?? throw new AppException("Environment.NotFound");
            var nodes = await work.Nodes.ListByEnvironmentAsync(environmentId, ct);
            var secrets = await work.Secrets.ListByEnvironmentAsync(environmentId, ct);
            var secretMap = secrets.ToDictionary(secret => secret.Id);
            var included = IncludePaths(nodes.Select(node => node.Path), selectedPaths);
            var exportNodes = new List<ExportNode>();
            foreach (var node in nodes.Where(node => included.Contains(node.Path)).OrderBy(node => node.SortOrder))
            {
                string? canonical = null;
                if (node.Kind == ConfigurationNodeKind.Value)
                {
                    var secret = secretMap[node.SecretId ?? throw new AppException("Configuration.Node.SecretMissing")];
                    if (secret.IsSensitive && !includeSecrets)
                    {
                        canonical = secret.ValueType switch
                        {
                            JsonValueType.Number => "0",
                            JsonValueType.Boolean => "false",
                            JsonValueType.Null => null,
                            _ => string.Empty
                        };
                    }
                    else
                    {
                        canonical = _secrets.ReadCanonical(secret);
                    }
                }

                exportNodes.Add(new ExportNode(node.Path, JsonPointer.Parent(node.Path) is { Length: > 0 } parent ? parent : null, node.Name, node.SortOrder, node.Kind, node.ValueType, canonical));
            }

            json = JsonConfigurationCodec.Write(exportNodes);
            await work.Audit.AddAsync(_projects.Audit(environment.ProjectId, AuditedEntityType.Configuration, environment.Id, AuditAction.ConfigurationExported, includeSecrets ? "Exported JSON with values" : "Exported sanitized JSON"), ct);
        }, cancellationToken);
        return json;
    }

    /// <summary>Exports root-level values as dotenv text.</summary>
    public async Task<string> ExportDotEnvAsync(Guid environmentId, bool includeSecrets, bool confirmed, CancellationToken cancellationToken)
    {
        if (includeSecrets && !confirmed)
        {
            throw new AppException("Configuration.Export.ConfirmationRequired");
        }

        await using var work = _factory.Create();
        string text = string.Empty;
        await work.ExecuteAsync(async ct =>
        {
            var environment = await work.Environments.FindAsync(environmentId, ct) ?? throw new AppException("Environment.NotFound");
            var nodes = await work.Nodes.ListByEnvironmentAsync(environmentId, ct);
            var secrets = (await work.Secrets.ListByEnvironmentAsync(environmentId, ct)).ToDictionary(secret => secret.Id);
            var pairs = new List<KeyValuePair<string, string>>();
            foreach (var node in nodes.Where(node => node.ParentId is null && node.Kind == ConfigurationNodeKind.Value).OrderBy(node => node.SortOrder))
            {
                var secret = secrets[node.SecretId ?? throw new AppException("Configuration.Node.SecretMissing")];
                var value = secret.IsSensitive && !includeSecrets
                    ? string.Empty
                    : _secrets.ReadCanonical(secret) ?? string.Empty;
                pairs.Add(new KeyValuePair<string, string>(node.Name, value));
            }

            text = DotEnvCodec.Write(pairs);
            await work.Audit.AddAsync(_projects.Audit(environment.ProjectId, AuditedEntityType.Configuration, environment.Id, AuditAction.ConfigurationExported, includeSecrets ? "Exported dotenv with values" : "Exported sanitized dotenv"), ct);
        }, cancellationToken);
        return text;
    }

    private static HashSet<string> IncludePaths(IEnumerable<string> available, IReadOnlyCollection<string>? selected)
    {
        if (selected is null)
        {
            return available.ToHashSet(StringComparer.Ordinal);
        }

        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in selected)
        {
            var current = path;
            while (!string.IsNullOrEmpty(current))
            {
                set.Add(current);
                current = JsonPointer.Parent(current);
            }
        }

        return set;
    }
}
