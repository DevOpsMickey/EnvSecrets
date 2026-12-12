namespace EnvSecrets.Domain.Enums;

/// <summary>
/// Role of a node in an imported configuration tree.
/// </summary>
public enum ConfigurationNodeKind
{
    /// <summary>A JSON object.</summary>
    Object = 0,

    /// <summary>A JSON array.</summary>
    Array = 1,

    /// <summary>A JSON scalar value.</summary>
    Value = 2
}
