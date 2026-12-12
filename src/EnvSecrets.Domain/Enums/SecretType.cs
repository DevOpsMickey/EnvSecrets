namespace EnvSecrets.Domain.Enums;

/// <summary>
/// Defines the classification of a secret stored in EnvSecrets.
/// </summary>
public enum SecretType
{
    /// <summary>
    /// Represents a general-purpose secret without a specific classification.
    /// </summary>
    Generic = 0,

    /// <summary>
    /// Represents an API key used to authenticate requests to external services.
    /// </summary>
    ApiKey = 1,

    /// <summary>
    /// Represents a password used for authentication.
    /// </summary>
    Password = 2,

    /// <summary>
    /// Represents a temporary token used to access protected resources.
    /// </summary>
    AccessToken = 3,

    /// <summary>
    /// Represents a token used to obtain a new access token.
    /// </summary>
    RefreshToken = 4,

    /// <summary>
    /// Represents a database or service connection string.
    /// </summary>
    ConnectionString = 5,

    /// <summary>
    /// Represents a digital certificate.
    /// </summary>
    Certificate = 6,

    /// <summary>
    /// Represents a private cryptographic key.
    /// </summary>
    PrivateKey = 7,

    /// <summary>
    /// Represents an SSH key used for secure authentication.
    /// </summary>
    SshKey = 8,

    /// <summary>
    /// Represents a secret that does not fit into the predefined classifications.
    /// </summary>
    Other = 9
}
