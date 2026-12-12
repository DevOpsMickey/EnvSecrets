namespace EnvSecrets.Domain.Enums;

/// <summary>
/// JSON scalar type stored for a configuration value.
/// Structural nodes use <see cref="None"/>.
/// </summary>
public enum JsonValueType
{
    /// <summary>The node does not store a JSON scalar.</summary>
    None = 0,

    /// <summary>A JSON string.</summary>
    String = 1,

    /// <summary>A JSON number, preserved in its canonical textual form.</summary>
    Number = 2,

    /// <summary>A JSON boolean.</summary>
    Boolean = 3,

    /// <summary>A JSON null.</summary>
    Null = 4
}
