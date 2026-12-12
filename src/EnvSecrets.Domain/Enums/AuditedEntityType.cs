namespace EnvSecrets.Domain.Enums;

/// <summary>
/// Kind of record an audit event refers to.
/// </summary>
public enum AuditedEntityType
{
    /// <summary>A project.</summary>
    Project = 0,

    /// <summary>A project environment.</summary>
    Environment = 1,

    /// <summary>A secret.</summary>
    Secret = 2,

    /// <summary>User preferences.</summary>
    Preferences = 3,

    /// <summary>The local vault.</summary>
    Vault = 4,

    /// <summary>An imported or exported configuration.</summary>
    Configuration = 5
}
