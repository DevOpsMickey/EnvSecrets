using EnvSecrets.Domain.Common;
using EnvSecrets.Domain.Enums;
using EnvSecrets.Domain.Exceptions;
using EnvSecrets.Domain.Rules;

namespace EnvSecrets.Domain.Entities;

/// <summary>
/// A configuration value that belongs to one environment.
/// The value is stored only as a protected payload.
/// </summary>
public sealed class Secret : Entity
{
    /// <summary>Owning environment.</summary>
    public Guid EnvironmentId { get; private set; }

    /// <summary>Leaf name.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Optional description.</summary>
    public string Description { get; private set; } = string.Empty;

    /// <summary>Classification such as password or connection string.</summary>
    public SecretType SecretType { get; private set; }

    /// <summary>JSON pointer of this value inside the environment tree.</summary>
    public string Path { get; private set; } = string.Empty;

    /// <summary>Original JSON scalar type.</summary>
    public JsonValueType ValueType { get; private set; }

    /// <summary>When true, the interface hides the value and sanitized export redacts it.</summary>
    public bool IsSensitive { get; private set; }

    /// <summary>Protected payload format version.</summary>
    public int FormatVersion { get; private set; }

    /// <summary>Ciphertext.</summary>
    public byte[] EncryptedValue { get; private set; } = [];

    /// <summary>AES-GCM nonce.</summary>
    public byte[] Nonce { get; private set; } = [];

    /// <summary>AES-GCM authentication tag.</summary>
    public byte[] AuthenticationTag { get; private set; } = [];

    /// <summary>Current version number. The first stored value is version 1.</summary>
    public int CurrentVersionNumber { get; private set; }

    private Secret()
    {
    }

    /// <summary>Creates a secret that already has a protected value.</summary>
    public static Secret Create(
        Guid environmentId,
        string name,
        string path,
        string? description,
        SecretType secretType,
        JsonValueType valueType,
        bool isSensitive,
        ProtectedPayload payload,
        Guid? id = null)
    {
        if (environmentId == Guid.Empty)
        {
            throw new DomainException("Secret.Environment.Required");
        }

        if (!Enum.IsDefined(secretType))
        {
            throw new DomainException("Secret.Type.Invalid");
        }

        if (valueType is JsonValueType.None || !Enum.IsDefined(valueType))
        {
            throw new DomainException("Secret.ValueType.Invalid");
        }

        if (id == Guid.Empty)
        {
            throw new DomainException("Secret.NotFound");
        }

        var secret = new Secret
        {
            EnvironmentId = environmentId,
            Name = NamingRules.RequireSecretName(name),
            Path = NamingRules.RequirePath(path),
            Description = NamingRules.NormalizeDescription(description),
            SecretType = secretType,
            ValueType = valueType,
            IsSensitive = isSensitive,
            FormatVersion = payload.FormatVersion,
            EncryptedValue = payload.Ciphertext,
            Nonce = payload.Nonce,
            AuthenticationTag = payload.Tag,
            CurrentVersionNumber = 1
        };

        if (id is Guid assigned)
        {
            secret.Id = assigned;
        }

        return secret;
    }

    /// <summary>Replaces the protected value and advances the version number.</summary>
    public int ReplaceProtectedValue(ProtectedPayload payload)
    {
        FormatVersion = payload.FormatVersion;
        EncryptedValue = payload.Ciphertext;
        Nonce = payload.Nonce;
        AuthenticationTag = payload.Tag;
        CurrentVersionNumber++;
        MarkUpdated();
        return CurrentVersionNumber;
    }

    /// <summary>Updates descriptive fields. A value change goes through <see cref="ReplaceProtectedValue"/>.</summary>
    public void UpdateMetadata(string name, string? description, SecretType secretType, bool isSensitive)
    {
        if (!Enum.IsDefined(secretType))
        {
            throw new DomainException("Secret.Type.Invalid");
        }

        var renamed = NamingRules.RequireSecretName(name);
        var described = NamingRules.NormalizeDescription(description);
        if (renamed == Name && described == Description && secretType == SecretType && isSensitive == IsSensitive)
        {
            return;
        }

        Name = renamed;
        Description = described;
        SecretType = secretType;
        IsSensitive = isSensitive;
        MarkUpdated();
    }

    /// <summary>Changes the stored JSON scalar type.</summary>
    public void ChangeValueType(JsonValueType valueType)
    {
        if (valueType is JsonValueType.None || !Enum.IsDefined(valueType))
        {
            throw new DomainException("Secret.ValueType.Invalid");
        }

        if (ValueType == valueType)
        {
            return;
        }

        ValueType = valueType;
        MarkUpdated();
    }

    /// <summary>Moves the secret to another JSON pointer inside the same environment.</summary>
    public void Move(string path, string name)
    {
        var nextPath = NamingRules.RequirePath(path);
        var nextName = NamingRules.RequireSecretName(name);
        if (nextPath == Path && nextName == Name)
        {
            return;
        }

        Path = nextPath;
        Name = nextName;
        MarkUpdated();
    }
}
