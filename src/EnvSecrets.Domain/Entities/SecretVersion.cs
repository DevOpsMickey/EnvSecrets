using EnvSecrets.Domain.Common;
using EnvSecrets.Domain.Enums;
using EnvSecrets.Domain.Exceptions;
using EnvSecrets.Domain.Rules;

namespace EnvSecrets.Domain.Entities;

/// <summary>
/// Immutable historical copy of a secret value. Rows are never updated.
/// </summary>
public sealed class SecretVersion
{
    /// <summary>Version identifier.</summary>
    public Guid Id { get; private set; }

    /// <summary>Secret this version belongs to.</summary>
    public Guid SecretId { get; private set; }

    /// <summary>Sequential version number for the secret.</summary>
    public int VersionNumber { get; private set; }

    /// <summary>Why this version was written.</summary>
    public SecretVersionChangeType ChangeType { get; private set; }

    /// <summary>Protected payload format version.</summary>
    public int FormatVersion { get; private set; }

    /// <summary>Ciphertext captured for this version.</summary>
    public byte[] EncryptedValue { get; private set; } = [];

    /// <summary>AES-GCM nonce.</summary>
    public byte[] Nonce { get; private set; } = [];

    /// <summary>AES-GCM authentication tag.</summary>
    public byte[] AuthenticationTag { get; private set; } = [];

    /// <summary>Short description of the change.</summary>
    public string ChangeDescription { get; private set; } = string.Empty;

    /// <summary>Optional actor identifier. EnvSecrets is single-user, so this stays empty unless a future actor exists.</summary>
    public string? ActorId { get; private set; }

    /// <summary>UTC timestamp of the version.</summary>
    public DateTime CreatedAtUtc { get; private set; }

    private SecretVersion()
    {
    }

    /// <summary>Creates a version. Callers must not reuse the payload buffers afterwards if they still hold key material nearby.</summary>
    public static SecretVersion Create(
        Guid secretId,
        int versionNumber,
        SecretVersionChangeType changeType,
        ProtectedPayload payload,
        string changeDescription,
        string? actorId,
        DateTime createdAtUtc)
    {
        if (secretId == Guid.Empty)
        {
            throw new DomainException("Secret.NotFound");
        }

        if (versionNumber < 1)
        {
            throw new DomainException("Secret.Version.Invalid");
        }

        if (!Enum.IsDefined(changeType))
        {
            throw new DomainException("Secret.Version.ChangeTypeInvalid");
        }

        if (createdAtUtc.Kind != DateTimeKind.Utc)
        {
            throw new DomainException("Secret.Version.TimestampInvalid");
        }

        return new SecretVersion
        {
            Id = Guid.NewGuid(),
            SecretId = secretId,
            VersionNumber = versionNumber,
            ChangeType = changeType,
            FormatVersion = payload.FormatVersion,
            EncryptedValue = payload.Ciphertext,
            Nonce = payload.Nonce,
            AuthenticationTag = payload.Tag,
            ChangeDescription = NamingRules.RequireNote(changeDescription, "Secret.Version.DescriptionRequired"),
            ActorId = string.IsNullOrWhiteSpace(actorId) ? null : actorId.Trim(),
            CreatedAtUtc = createdAtUtc
        };
    }
}
