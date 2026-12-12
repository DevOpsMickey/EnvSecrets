using EnvSecrets.Domain.Exceptions;
using EnvSecrets.Domain.Rules;

namespace EnvSecrets.Domain.Common;

/// <summary>
/// AES-256-GCM payload stored with a secret. The domain checks shape, not cryptographic correctness.
/// </summary>
public sealed class ProtectedPayload
{
    /// <summary>Format version of this payload.</summary>
    public int FormatVersion { get; }

    /// <summary>Ciphertext. Empty plaintext encrypts to an empty ciphertext with a tag.</summary>
    public byte[] Ciphertext { get; }

    /// <summary>12-byte nonce.</summary>
    public byte[] Nonce { get; }

    /// <summary>16-byte authentication tag.</summary>
    public byte[] Tag { get; }

    /// <summary>
    /// Copies the supplied arrays so the caller can wipe its own buffers.
    /// </summary>
    public ProtectedPayload(int formatVersion, byte[] ciphertext, byte[] nonce, byte[] tag)
    {
        if (formatVersion != FieldLimits.PayloadFormatVersion)
        {
            throw new DomainException("Secret.Cipher.VersionUnsupported");
        }

        if (ciphertext is null)
        {
            throw new DomainException("Secret.Cipher.Required");
        }

        if (nonce is null || nonce.Length != FieldLimits.NonceLength)
        {
            throw new DomainException("Secret.Cipher.NonceInvalid");
        }

        if (tag is null || tag.Length != FieldLimits.TagLength)
        {
            throw new DomainException("Secret.Cipher.TagInvalid");
        }

        FormatVersion = formatVersion;
        Ciphertext = ciphertext.ToArray();
        Nonce = nonce.ToArray();
        Tag = tag.ToArray();
    }
}
