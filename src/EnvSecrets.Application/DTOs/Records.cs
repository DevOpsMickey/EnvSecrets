using EnvSecrets.Domain.Enums;

namespace EnvSecrets.Application.DTOs;

/// <summary>Project row for lists.</summary>
public sealed record ProjectSummary(
    Guid Id,
    string Name,
    string Description,
    string IconKey,
    string ColorKey,
    bool IsFavorite,
    bool IsArchived,
    int EnvironmentCount,
    int SecretCount,
    DateTime UpdatedAtUtc);

/// <summary>Environment row for lists.</summary>
public sealed record EnvironmentSummary(
    Guid Id,
    Guid ProjectId,
    string ProjectName,
    string Name,
    string Description,
    string IconKey,
    string ColorKey,
    bool IsDefault,
    bool IsArchived,
    int SecretCount,
    DateTime UpdatedAtUtc);

/// <summary>Secret metadata. Values are never included.</summary>
public sealed record SecretSummary(
    Guid Id,
    Guid EnvironmentId,
    string Name,
    string Description,
    string Path,
    SecretType SecretType,
    JsonValueType ValueType,
    bool IsSensitive,
    int CurrentVersionNumber,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

/// <summary>One node of the configuration explorer.</summary>
public sealed class ConfigurationTreeNode
{
    /// <summary>Node identifier.</summary>
    public required Guid Id { get; init; }

    /// <summary>Parent node identifier.</summary>
    public Guid? ParentId { get; init; }

    /// <summary>Linked secret for value nodes.</summary>
    public Guid? SecretId { get; init; }

    /// <summary>Display name.</summary>
    public required string Name { get; init; }

    /// <summary>JSON pointer.</summary>
    public required string Path { get; init; }

    /// <summary>Node kind.</summary>
    public ConfigurationNodeKind Kind { get; init; }

    /// <summary>Scalar type.</summary>
    public JsonValueType ValueType { get; init; }

    /// <summary>Whether the value is treated as a secret.</summary>
    public bool IsSensitive { get; init; }

    /// <summary>Sibling order.</summary>
    public int SortOrder { get; init; }

    /// <summary>Child nodes.</summary>
    public List<ConfigurationTreeNode> Children { get; } = [];
}

/// <summary>Version metadata. Ciphertext is not exposed.</summary>
public sealed record SecretVersionSummary(
    Guid Id,
    int VersionNumber,
    SecretVersionChangeType ChangeType,
    string ChangeDescription,
    string? ActorId,
    DateTime CreatedAtUtc,
    bool IsCurrent);

/// <summary>Side-by-side version comparison without revealing sensitive plaintext unless requested.</summary>
public sealed record SecretVersionComparison(
    int LeftVersion,
    int RightVersion,
    bool AreEqual,
    bool ValuesHidden,
    string? LeftDisplay,
    string? RightDisplay);

/// <summary>Audit row.</summary>
public sealed record AuditEntry(
    Guid Id,
    Guid? ProjectId,
    AuditedEntityType EntityType,
    Guid EntityId,
    AuditAction Action,
    string Description,
    DateTime OccurredAtUtc);

/// <summary>Dashboard counts and recent activity.</summary>
public sealed record DashboardSummary(
    int ProjectCount,
    int EnvironmentCount,
    int SecretCount,
    bool VaultUnlocked,
    IReadOnlyList<ProjectSummary> Favorites,
    IReadOnlyList<ProjectSummary> RecentProjects,
    IReadOnlyList<AuditEntry> RecentActivity);

/// <summary>How an imported path differs from the stored tree.</summary>
public enum ImportChangeKind
{
    /// <summary>The path is not stored yet.</summary>
    Added,

    /// <summary>The stored value differs.</summary>
    Modified,

    /// <summary>The stored value matches.</summary>
    Unchanged,

    /// <summary>The path exists in the vault and is absent from the file.</summary>
    Missing
}

/// <summary>One preview row. Sensitive values are omitted.</summary>
public sealed record ImportDiffEntry(
    string Path,
    string Name,
    ConfigurationNodeKind Kind,
    JsonValueType ValueType,
    ImportChangeKind Change,
    bool IsSensitive,
    string? CurrentDisplay,
    string? NewDisplay,
    bool Selected);

/// <summary>Selection applied to an import.</summary>
public sealed record ImportApplyRequest(
    IReadOnlyCollection<string> SelectedPaths,
    bool ExactSync,
    bool ExactSyncConfirmed,
    IReadOnlyDictionary<string, bool>? SensitivityOverrides);

/// <summary>Result of an import.</summary>
public sealed record ImportResult(int Created, int Updated, int Deleted);

/// <summary>Result of a dotenv preview.</summary>
public sealed record DotEnvEntry(string Key, string? Value, bool IsSensitive, bool Duplicate, int LineNumber);
