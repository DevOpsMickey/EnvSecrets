using EnvSecrets.Domain.Common;

namespace EnvSecrets.Application.Abstractions;

/// <summary>
/// In-memory vault session. Implementations must not persist the master password or the data key.
/// </summary>
public interface IVaultSession
{
    /// <summary>Whether a data key is currently loaded.</summary>
    bool IsUnlocked { get; }

    /// <summary>Raised after the data key is discarded.</summary>
    event EventHandler? Locked;

    /// <summary>Creates a new vault and leaves it unlocked. The recovery key is returned once.</summary>
    Task<string> CreateAsync(string password, CancellationToken cancellationToken);

    /// <summary>Unlocks an existing vault with the master password.</summary>
    Task UnlockAsync(string password, CancellationToken cancellationToken);

    /// <summary>Unlocks an existing vault with the recovery key.</summary>
    Task UnlockWithRecoveryAsync(string recoveryKey, CancellationToken cancellationToken);

    /// <summary>Rewraps the data key with a new password. The vault must be unlocked.</summary>
    Task ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken cancellationToken);

    /// <summary>Discards the data key.</summary>
    void Lock();

    /// <summary>Encrypts a value for a secret version. Fails when the vault is locked.</summary>
    ProtectedPayload Protect(Guid secretId, int versionNumber, byte[] plaintext);

    /// <summary>Decrypts a value. Fails when the vault is locked or the payload was tampered with.</summary>
    byte[] Unprotect(Guid secretId, int versionNumber, int formatVersion, byte[] ciphertext, byte[] nonce, byte[] tag);
}
