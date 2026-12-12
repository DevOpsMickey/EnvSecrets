using EnvSecrets.Application.Abstractions;
using EnvSecrets.Application.Exceptions;
using EnvSecrets.Domain.Common;
using EnvSecrets.Domain.Entities;

namespace EnvSecrets.Application.Tests;

internal sealed class FixedClock : IClock
{
    public DateTime UtcNow { get; set; } = new(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
}

internal sealed class MemoryDatabase
{
    public List<Project> Projects { get; } = [];
    public List<ProjectEnvironment> Environments { get; } = [];
    public List<Secret> Secrets { get; } = [];
    public List<SecretVersion> Versions { get; } = [];
    public List<ConfigurationNode> Nodes { get; } = [];
    public List<AuditEvent> Audit { get; } = [];
    public List<UserPreferences> Preferences { get; } = [];
    public List<VaultMetadata> Vaults { get; } = [];
}

internal sealed class MemoryFactory : IUnitOfWorkFactory
{
    private readonly MemoryDatabase _database = new();

    public IUnitOfWork Create() => new MemoryUnitOfWork(_database);
}

internal sealed class MemoryUnitOfWork : IUnitOfWork
{
    private readonly MemoryDatabase _database;
    private readonly List<Action> _undo = [];

    public MemoryUnitOfWork(MemoryDatabase database)
    {
        _database = database;
        Projects = new MemoryProjects(database, _undo);
        Environments = new MemoryEnvironments(database, _undo);
        Secrets = new MemorySecrets(database, _undo);
        SecretVersions = new MemoryVersions(database, _undo);
        Nodes = new MemoryNodes(database, _undo);
        Audit = new MemoryAudit(database, _undo);
        Preferences = new MemoryPreferences(database, _undo);
        Vault = new MemoryVault(database, _undo);
    }

    public IProjectRepository Projects { get; }
    public IEnvironmentRepository Environments { get; }
    public ISecretRepository Secrets { get; }
    public ISecretVersionRepository SecretVersions { get; }
    public IConfigurationNodeRepository Nodes { get; }
    public IAuditRepository Audit { get; }
    public IPreferencesRepository Preferences { get; }
    public IVaultRepository Vault { get; }

    public Task ExecuteAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        return ExecuteCore(action, cancellationToken);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private async Task ExecuteCore(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        try
        {
            await action(cancellationToken);
            _undo.Clear();
        }
        catch
        {
            for (var index = _undo.Count - 1; index >= 0; index--)
            {
                _undo[index]();
            }

            throw;
        }
    }
}

internal sealed class FakeVault : IVaultSession
{
    public bool IsUnlocked { get; private set; }
    public event EventHandler? Locked;

    public Task<string> CreateAsync(string password, CancellationToken cancellationToken)
    {
        IsUnlocked = true;
        return Task.FromResult("RECOVERY-KEY-SYNTHETIC");
    }

    public void UnlockForTests() => IsUnlocked = true;

    public Task UnlockAsync(string password, CancellationToken cancellationToken)
    {
        IsUnlocked = true;
        return Task.CompletedTask;
    }

    public Task UnlockWithRecoveryAsync(string recoveryKey, CancellationToken cancellationToken)
    {
        IsUnlocked = true;
        return Task.CompletedTask;
    }

    public Task ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public void Lock()
    {
        IsUnlocked = false;
        Locked?.Invoke(this, EventArgs.Empty);
    }

    public ProtectedPayload Protect(Guid secretId, int versionNumber, byte[] plaintext)
    {
        if (!IsUnlocked)
        {
            throw new AppException("Vault.Locked");
        }

        var cipher = plaintext.ToArray();
        for (var index = 0; index < cipher.Length; index++)
        {
            cipher[index] = (byte)(cipher[index] ^ (byte)(versionNumber + 3));
        }

        var nonce = new byte[12];
        nonce[0] = (byte)versionNumber;
        nonce[1] = (byte)secretId.GetHashCode();
        var tag = new byte[16];
        tag[0] = (byte)versionNumber;
        tag[1] = cipher.Length == 0 ? (byte)0 : cipher[0];
        return new ProtectedPayload(1, cipher, nonce, tag);
    }

    public byte[] Unprotect(Guid secretId, int versionNumber, int formatVersion, byte[] ciphertext, byte[] nonce, byte[] tag)
    {
        if (!IsUnlocked)
        {
            throw new AppException("Vault.Locked");
        }

        if (tag.Length != 16 || tag[0] != (byte)versionNumber)
        {
            throw new AppException("Secret.Cipher.AuthenticationFailed");
        }

        var plain = ciphertext.ToArray();
        for (var index = 0; index < plain.Length; index++)
        {
            plain[index] = (byte)(plain[index] ^ (byte)(versionNumber + 3));
        }

        return plain;
    }
}
