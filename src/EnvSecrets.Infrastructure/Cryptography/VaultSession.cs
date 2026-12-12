using System.Security.Cryptography;
using System.Text;
using EnvSecrets.Application.Abstractions;
using EnvSecrets.Application.Exceptions;
using EnvSecrets.Domain.Common;
using EnvSecrets.Domain.Entities;
using EnvSecrets.Domain.Exceptions;
using EnvSecrets.Domain.Rules;
using Konscious.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace EnvSecrets.Infrastructure.Cryptography;

/// <summary>
/// Vault session. The data key lives only in memory. Argon2id parameters are the vault header values.
/// </summary>
public sealed class VaultSession : IVaultSession
{
    public const int MemoryKiB = 64 * 1024;
    public const int Iterations = 3;
    public const int Parallelism = 1;
    private static readonly byte[] Verifier = "EnvSecrets.Vault.v1"u8.ToArray();
    private static readonly byte[] WrapAad = "envsecrets-dek"u8.ToArray();

    private readonly IUnitOfWorkFactory _factory;
    private byte[]? _dek;

    /// <summary>Creates the session.</summary>
    public VaultSession(IUnitOfWorkFactory factory)
    {
        _factory = factory;
    }

    /// <inheritdoc />
    public bool IsUnlocked => _dek is not null;

    /// <inheritdoc />
    public event EventHandler? Locked;

    /// <inheritdoc />
    public async Task<string> CreateAsync(string password, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        if (await work.Vault.GetAsync(cancellationToken) is not null)
        {
            throw new AppException("Vault.AlreadyExists");
        }

        var dek = RandomNumberGenerator.GetBytes(32);
        var recovery = RandomNumberGenerator.GetBytes(32);
        var salt = RandomNumberGenerator.GetBytes(FieldLimits.SaltLength);
        byte[]? kek = null;
        try
        {
            kek = await DeriveAsync(password, salt, MemoryKiB, Iterations, Parallelism, cancellationToken);
            var passwordWrap = Wrap(kek, dek);
            var recoveryWrap = Wrap(recovery, dek);
            var verifier = Seal(dek, Verifier, WrapAad);
            var metadata = VaultMetadata.Create(
                MemoryKiB,
                Iterations,
                Parallelism,
                salt,
                passwordWrap.Ciphertext,
                passwordWrap.Nonce,
                passwordWrap.Tag,
                recoveryWrap.Ciphertext,
                recoveryWrap.Nonce,
                recoveryWrap.Tag,
                verifier.Ciphertext,
                verifier.Nonce,
                verifier.Tag);
            await work.ExecuteAsync(async ct => await work.Vault.AddAsync(metadata, ct), cancellationToken);
            _dek = dek;
            dek = null;
            return Convert.ToBase64String(recovery);
        }
        finally
        {
            Clear(kek);
            Clear(dek);
            Clear(recovery);
            Clear(salt);
        }
    }

    /// <inheritdoc />
    public async Task UnlockAsync(string password, CancellationToken cancellationToken)
    {
        var metadata = await LoadAsync(cancellationToken);
        byte[]? kek = null;
        byte[]? dek = null;
        try
        {
            kek = await DeriveAsync(password, metadata.Salt, metadata.KdfMemoryKiB, metadata.KdfIterations, metadata.KdfParallelism, cancellationToken);
            dek = Unwrap(kek, metadata.WrappedDek, metadata.WrappedDekNonce, metadata.WrappedDekTag);
            EnsureVerifier(dek, metadata);
            ReplaceDek(dek);
            dek = null;
        }
        catch (AppException)
        {
            throw;
        }
        catch (CryptographicException)
        {
            throw new AppException("Vault.Unlock.Failed");
        }
        catch (DomainException exception)
        {
            throw new AppException(exception.Code);
        }
        finally
        {
            Clear(kek);
            Clear(dek);
        }
    }

    /// <inheritdoc />
    public async Task UnlockWithRecoveryAsync(string recoveryKey, CancellationToken cancellationToken)
    {
        byte[] recovery;
        try
        {
            recovery = Convert.FromBase64String(recoveryKey.Trim());
        }
        catch (FormatException)
        {
            throw new AppException("Vault.Unlock.Failed");
        }

        var metadata = await LoadAsync(cancellationToken);
        byte[]? dek = null;
        try
        {
            if (recovery.Length != 32)
            {
                throw new AppException("Vault.Unlock.Failed");
            }

            dek = Unwrap(recovery, metadata.RecoveryWrappedDek, metadata.RecoveryNonce, metadata.RecoveryTag);
            EnsureVerifier(dek, metadata);
            ReplaceDek(dek);
            dek = null;
        }
        catch (AppException)
        {
            throw;
        }
        catch (CryptographicException)
        {
            throw new AppException("Vault.Unlock.Failed");
        }
        finally
        {
            Clear(recovery);
            Clear(dek);
        }
    }

    /// <inheritdoc />
    public async Task ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        if (_dek is null)
        {
            throw new AppException("Vault.Locked");
        }

        await using var work = _factory.Create();
        var metadata = await work.Vault.GetAsync(cancellationToken) ?? throw new AppException("Vault.NotFound");
        byte[]? currentKek = null;
        byte[]? newKek = null;
        var salt = RandomNumberGenerator.GetBytes(FieldLimits.SaltLength);
        try
        {
            currentKek = await DeriveAsync(currentPassword, metadata.Salt, metadata.KdfMemoryKiB, metadata.KdfIterations, metadata.KdfParallelism, cancellationToken);
            var check = Unwrap(currentKek, metadata.WrappedDek, metadata.WrappedDekNonce, metadata.WrappedDekTag);
            Clear(check);
            newKek = await DeriveAsync(newPassword, salt, metadata.KdfMemoryKiB, metadata.KdfIterations, metadata.KdfParallelism, cancellationToken);
            var wrap = Wrap(newKek, _dek);
            metadata.ReplacePasswordWrap(salt, wrap.Ciphertext, wrap.Nonce, wrap.Tag);
            await work.ExecuteAsync(_ => Task.CompletedTask, cancellationToken);
        }
        catch (CryptographicException)
        {
            throw new AppException("Vault.Unlock.Failed");
        }
        finally
        {
            Clear(currentKek);
            Clear(newKek);
            Clear(salt);
        }
    }

    /// <inheritdoc />
    public void Lock()
    {
        Clear(_dek);
        _dek = null;
        Locked?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public ProtectedPayload Protect(Guid secretId, int versionNumber, byte[] plaintext)
    {
        var dek = RequireDek();
        var aad = AssociatedData(secretId, versionNumber);
        try
        {
            return Seal(dek, plaintext, aad);
        }
        finally
        {
            Clear(aad);
        }
    }

    /// <inheritdoc />
    public byte[] Unprotect(Guid secretId, int versionNumber, int formatVersion, byte[] ciphertext, byte[] nonce, byte[] tag)
    {
        if (formatVersion != FieldLimits.PayloadFormatVersion)
        {
            throw new AppException("Secret.Cipher.VersionUnsupported");
        }

        var dek = RequireDek();
        var aad = AssociatedData(secretId, versionNumber);
        try
        {
            return Open(dek, ciphertext, nonce, tag, aad);
        }
        catch (CryptographicException)
        {
            throw new AppException("Secret.Cipher.AuthenticationFailed");
        }
        finally
        {
            Clear(aad);
        }
    }

    private async Task<VaultMetadata> LoadAsync(CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        var metadata = await work.Vault.GetAsync(cancellationToken) ?? throw new AppException("Vault.NotFound");
        if (metadata.KdfMemoryKiB is < FieldLimits.KdfMemoryKiBMin or > FieldLimits.KdfMemoryKiBMax
            || metadata.KdfIterations is < FieldLimits.KdfIterationsMin or > FieldLimits.KdfIterationsMax
            || metadata.KdfParallelism is < FieldLimits.KdfParallelismMin or > FieldLimits.KdfParallelismMax)
        {
            throw new AppException("Vault.Kdf.Invalid");
        }

        return metadata;
    }

    private void EnsureVerifier(byte[] dek, VaultMetadata metadata)
    {
        var opened = Open(dek, metadata.VerifierCiphertext, metadata.VerifierNonce, metadata.VerifierTag, WrapAad);
        try
        {
            if (!opened.AsSpan().SequenceEqual(Verifier))
            {
                throw new AppException("Vault.Unlock.Failed");
            }
        }
        finally
        {
            Clear(opened);
        }
    }

    private void ReplaceDek(byte[] dek)
    {
        Clear(_dek);
        _dek = dek.ToArray();
    }

    private byte[] RequireDek()
    {
        if (_dek is null)
        {
            throw new AppException("Vault.Locked");
        }

        return _dek;
    }

    private static async Task<byte[]> DeriveAsync(string password, byte[] salt, int memoryKiB, int iterations, int parallelism, CancellationToken cancellationToken)
    {
        var passwordBytes = Encoding.UTF8.GetBytes(password);
        try
        {
            return await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var argon2 = new Argon2id(passwordBytes)
                {
                    Salt = salt,
                    MemorySize = memoryKiB,
                    Iterations = iterations,
                    DegreeOfParallelism = parallelism
                };
                return argon2.GetBytes(32);
            }, cancellationToken);
        }
        finally
        {
            Clear(passwordBytes);
        }
    }

    private static ProtectedPayload Wrap(byte[] key, byte[] dek)
    {
        return Seal(key, dek, WrapAad);
    }

    private static byte[] Unwrap(byte[] key, byte[] ciphertext, byte[] nonce, byte[] tag)
    {
        return Open(key, ciphertext, nonce, tag, WrapAad);
    }

    private static ProtectedPayload Seal(byte[] key, byte[] plaintext, byte[] aad)
    {
        var nonce = RandomNumberGenerator.GetBytes(FieldLimits.NonceLength);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[FieldLimits.TagLength];
        using var aes = new AesGcm(key, FieldLimits.TagLength);
        aes.Encrypt(nonce, plaintext, ciphertext, tag, aad);
        return new ProtectedPayload(FieldLimits.PayloadFormatVersion, ciphertext, nonce, tag);
    }

    private static byte[] Open(byte[] key, byte[] ciphertext, byte[] nonce, byte[] tag, byte[] aad)
    {
        var plaintext = new byte[ciphertext.Length];
        using var aes = new AesGcm(key, FieldLimits.TagLength);
        aes.Decrypt(nonce, ciphertext, tag, plaintext, aad);
        return plaintext;
    }

    private static byte[] AssociatedData(Guid secretId, int versionNumber)
    {
        var aad = new byte[20];
        secretId.ToByteArray().CopyTo(aad, 0);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(aad.AsSpan(16), versionNumber);
        return aad;
    }

    private static void Clear(byte[]? buffer)
    {
        if (buffer is not null)
        {
            CryptographicOperations.ZeroMemory(buffer);
        }
    }
}

/// <summary>Copies the SQLite file with the online backup API. Previous backups are kept.</summary>
public sealed class VaultMaintenance : IVaultMaintenance
{
    private readonly string _databasePath;

    /// <summary>Creates maintenance for a database path.</summary>
    public VaultMaintenance(string databasePath)
    {
        _databasePath = databasePath;
    }

    /// <inheritdoc />
    public string DatabasePath => _databasePath;

    /// <inheritdoc />
    public async Task<string> CreateBackupAsync(CancellationToken cancellationToken)
    {
        var directory = Path.Combine(Path.GetDirectoryName(_databasePath)!, "backups");
        Directory.CreateDirectory(directory);
        var destination = Path.Combine(directory, "vault-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + ".db");
        var suffix = 1;
        while (File.Exists(destination))
        {
            destination = Path.Combine(directory, "vault-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + "-" + suffix + ".db");
            suffix++;
        }

        await using var source = new SqliteConnection("Data Source=" + _databasePath);
        await source.OpenAsync(cancellationToken);
        await using var target = new SqliteConnection("Data Source=" + destination);
        await target.OpenAsync(cancellationToken);
        source.BackupDatabase(target);
        return destination;
    }
}
