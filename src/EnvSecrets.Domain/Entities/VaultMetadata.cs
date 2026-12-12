using EnvSecrets.Domain.Common;
using EnvSecrets.Domain.Exceptions;
using EnvSecrets.Domain.Rules;

namespace EnvSecrets.Domain.Entities;

/// <summary>
/// Header of the portable vault. It stores key-derivation parameters and wrapped data keys, never the password or the raw data key.
/// </summary>
public sealed class VaultMetadata : Entity
{
    /// <summary>Vault file format version.</summary>
    public int FormatVersion { get; private set; }

    /// <summary>Argon2id memory cost in kibibytes.</summary>
    public int KdfMemoryKiB { get; private set; }

    /// <summary>Argon2id iterations.</summary>
    public int KdfIterations { get; private set; }

    /// <summary>Argon2id parallelism.</summary>
    public int KdfParallelism { get; private set; }

    /// <summary>Unique salt for the master password.</summary>
    public byte[] Salt { get; private set; } = [];

    /// <summary>Data key wrapped with the password-derived key.</summary>
    public byte[] WrappedDek { get; private set; } = [];

    /// <summary>Nonce used to wrap the data key with the password.</summary>
    public byte[] WrappedDekNonce { get; private set; } = [];

    /// <summary>Tag used to wrap the data key with the password.</summary>
    public byte[] WrappedDekTag { get; private set; } = [];

    /// <summary>Data key wrapped with the recovery key.</summary>
    public byte[] RecoveryWrappedDek { get; private set; } = [];

    /// <summary>Nonce used with the recovery key.</summary>
    public byte[] RecoveryNonce { get; private set; } = [];

    /// <summary>Tag used with the recovery key.</summary>
    public byte[] RecoveryTag { get; private set; } = [];

    /// <summary>Known verifier encrypted with the data key.</summary>
    public byte[] VerifierCiphertext { get; private set; } = [];

    /// <summary>Nonce of the verifier.</summary>
    public byte[] VerifierNonce { get; private set; } = [];

    /// <summary>Tag of the verifier.</summary>
    public byte[] VerifierTag { get; private set; } = [];

    private VaultMetadata()
    {
    }

    /// <summary>Creates a vault header from already wrapped key material.</summary>
    public static VaultMetadata Create(
        int kdfMemoryKiB,
        int kdfIterations,
        int kdfParallelism,
        byte[] salt,
        byte[] wrappedDek,
        byte[] wrappedDekNonce,
        byte[] wrappedDekTag,
        byte[] recoveryWrappedDek,
        byte[] recoveryNonce,
        byte[] recoveryTag,
        byte[] verifierCiphertext,
        byte[] verifierNonce,
        byte[] verifierTag)
    {
        if (kdfMemoryKiB is < FieldLimits.KdfMemoryKiBMin or > FieldLimits.KdfMemoryKiBMax
            || kdfIterations is < FieldLimits.KdfIterationsMin or > FieldLimits.KdfIterationsMax
            || kdfParallelism is < FieldLimits.KdfParallelismMin or > FieldLimits.KdfParallelismMax)
        {
            throw new DomainException("Vault.Kdf.Invalid");
        }

        return new VaultMetadata
        {
            FormatVersion = FieldLimits.PayloadFormatVersion,
            KdfMemoryKiB = kdfMemoryKiB,
            KdfIterations = kdfIterations,
            KdfParallelism = kdfParallelism,
            Salt = CopyRequired(salt, FieldLimits.SaltLength, exact: true, "Vault.Salt.Invalid"),
            WrappedDek = CopyRequired(wrappedDek, 16, exact: false, "Vault.Key.Invalid"),
            WrappedDekNonce = CopyRequired(wrappedDekNonce, FieldLimits.NonceLength, exact: true, "Vault.Key.Invalid"),
            WrappedDekTag = CopyRequired(wrappedDekTag, FieldLimits.TagLength, exact: true, "Vault.Key.Invalid"),
            RecoveryWrappedDek = CopyRequired(recoveryWrappedDek, 16, exact: false, "Vault.Recovery.Invalid"),
            RecoveryNonce = CopyRequired(recoveryNonce, FieldLimits.NonceLength, exact: true, "Vault.Recovery.Invalid"),
            RecoveryTag = CopyRequired(recoveryTag, FieldLimits.TagLength, exact: true, "Vault.Recovery.Invalid"),
            VerifierCiphertext = CopyRequired(verifierCiphertext, 1, exact: false, "Vault.Verifier.Invalid"),
            VerifierNonce = CopyRequired(verifierNonce, FieldLimits.NonceLength, exact: true, "Vault.Verifier.Invalid"),
            VerifierTag = CopyRequired(verifierTag, FieldLimits.TagLength, exact: true, "Vault.Verifier.Invalid")
        };
    }

    /// <summary>Replaces the password wrap after a password change. Recovery wrap and verifier stay in place.</summary>
    public void ReplacePasswordWrap(byte[] salt, byte[] wrappedDek, byte[] nonce, byte[] tag)
    {
        Salt = CopyRequired(salt, FieldLimits.SaltLength, exact: true, "Vault.Salt.Invalid");
        WrappedDek = CopyRequired(wrappedDek, 16, exact: false, "Vault.Key.Invalid");
        WrappedDekNonce = CopyRequired(nonce, FieldLimits.NonceLength, exact: true, "Vault.Key.Invalid");
        WrappedDekTag = CopyRequired(tag, FieldLimits.TagLength, exact: true, "Vault.Key.Invalid");
        MarkUpdated();
    }

    private static byte[] CopyRequired(byte[]? value, int length, bool exact, string code)
    {
        if (value is null || (exact ? value.Length != length : value.Length < length))
        {
            throw new DomainException(code);
        }

        return value.ToArray();
    }
}
