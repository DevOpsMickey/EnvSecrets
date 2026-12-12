using EnvSecrets.Application.Abstractions;
using EnvSecrets.Application.DTOs;
using EnvSecrets.Application.Exceptions;
using EnvSecrets.Domain.Entities;
using EnvSecrets.Domain.Enums;

namespace EnvSecrets.Application.Features;

/// <summary>Preference use cases.</summary>
public sealed class PreferencesService
{
    private readonly IUnitOfWorkFactory _factory;
    private readonly ProjectService _projects;

    /// <summary>Creates the service.</summary>
    public PreferencesService(IUnitOfWorkFactory factory, IClock clock)
    {
        _factory = factory;
        _projects = new ProjectService(factory, clock);
    }

    /// <summary>Returns stored preferences, creating the default row when needed.</summary>
    public async Task<UserPreferences> GetAsync(CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        var existing = await work.Preferences.GetAsync(cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var created = UserPreferences.CreateDefault();
        await work.ExecuteAsync(async ct => await work.Preferences.AddAsync(created, ct), cancellationToken);
        return created;
    }

    /// <summary>Saves preferences.</summary>
    public async Task SaveAsync(
        AppLanguage language,
        ThemeMode theme,
        string accentColor,
        FontSizeOption fontSize,
        UiDensity uiDensity,
        bool startMinimized,
        bool minimizeToTray,
        bool confirmBeforeDelete,
        int autoLockMinutes,
        bool clearClipboardAfterCopy,
        int clipboardClearDelaySeconds,
        bool hideSecretValues,
        string startupSection,
        bool restoreLastProject,
        string dateFormat,
        string timeFormat,
        bool animationsEnabled,
        CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        await work.ExecuteAsync(async ct =>
        {
            var preferences = await work.Preferences.GetAsync(ct);
            if (preferences is null)
            {
                preferences = UserPreferences.CreateDefault();
                await work.Preferences.AddAsync(preferences, ct);
            }

            preferences.Apply(language, theme, accentColor, fontSize, uiDensity, startMinimized, minimizeToTray, confirmBeforeDelete, autoLockMinutes, clearClipboardAfterCopy, clipboardClearDelaySeconds, hideSecretValues, startupSection, restoreLastProject, dateFormat, timeFormat, animationsEnabled);
            await work.Audit.AddAsync(_projects.Audit(null, AuditedEntityType.Preferences, preferences.Id, AuditAction.PreferencesUpdated, "Updated preferences"), ct);
        }, cancellationToken);
    }

    /// <summary>Stores the last opened project.</summary>
    public async Task RememberProjectAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        await work.ExecuteAsync(async ct =>
        {
            var preferences = await work.Preferences.GetAsync(ct) ?? throw new AppException("Preferences.NotFound");
            preferences.RememberProject(projectId);
        }, cancellationToken);
    }
}

/// <summary>Read models for the home page and the audit log.</summary>
public sealed class InsightService
{
    private readonly IUnitOfWorkFactory _factory;
    private readonly IVaultSession _vault;
    private readonly ProjectService _projects;

    /// <summary>Creates the service.</summary>
    public InsightService(IUnitOfWorkFactory factory, IClock clock, IVaultSession vault)
    {
        _factory = factory;
        _vault = vault;
        _projects = new ProjectService(factory, clock);
    }

    /// <summary>Builds the home summary from stored data.</summary>
    public async Task<DashboardSummary> GetDashboardAsync(CancellationToken cancellationToken)
    {
        var projects = await _projects.ListAsync(includeArchived: false, cancellationToken);
        await using var work = _factory.Create();
        var environments = await work.Environments.ListAllAsync(cancellationToken);
        var secrets = await work.Secrets.ListAllAsync(cancellationToken);
        var activity = await work.Audit.ListRecentAsync(12, cancellationToken);
        return new DashboardSummary(
            projects.Count,
            environments.Count,
            secrets.Count,
            _vault.IsUnlocked,
            projects.Where(project => project.IsFavorite).Take(6).ToArray(),
            projects.OrderByDescending(project => project.UpdatedAtUtc).Take(6).ToArray(),
            activity.Select(ToEntry).ToArray());
    }

    /// <summary>Returns recent audit events.</summary>
    public async Task<IReadOnlyList<AuditEntry>> ListAuditAsync(int take, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        var events = await work.Audit.ListRecentAsync(take, cancellationToken);
        return events.Select(ToEntry).ToArray();
    }

    private static AuditEntry ToEntry(AuditEvent audit) => new(
        audit.Id,
        audit.ProjectId,
        audit.EntityType,
        audit.EntityId,
        audit.Action,
        audit.Description,
        audit.OccurredAtUtc);
}

/// <summary>Vault lifecycle use cases.</summary>
public sealed class VaultService
{
    private readonly IVaultSession _session;
    private readonly IUnitOfWorkFactory _factory;
    private readonly ProjectService _projects;

    /// <summary>Creates the service.</summary>
    public VaultService(IUnitOfWorkFactory factory, IClock clock, IVaultSession session)
    {
        _factory = factory;
        _session = session;
        _projects = new ProjectService(factory, clock);
    }

    /// <summary>Whether the data key is loaded.</summary>
    public bool IsUnlocked => _session.IsUnlocked;

    /// <summary>Creates a vault. The recovery key is returned once.</summary>
    public async Task<string> CreateAsync(string password, CancellationToken cancellationToken)
    {
        RequirePassword(password);
        var recovery = await _session.CreateAsync(password, cancellationToken);
        await WriteAsync(AuditAction.VaultUnlocked, "Created and unlocked vault", cancellationToken);
        return recovery;
    }

    /// <summary>Unlocks the vault.</summary>
    public async Task UnlockAsync(string password, CancellationToken cancellationToken)
    {
        await _session.UnlockAsync(password, cancellationToken);
        await WriteAsync(AuditAction.VaultUnlocked, "Unlocked vault", cancellationToken);
    }

    /// <summary>Unlocks the vault with the recovery key.</summary>
    public async Task UnlockWithRecoveryAsync(string recoveryKey, CancellationToken cancellationToken)
    {
        await _session.UnlockWithRecoveryAsync(recoveryKey, cancellationToken);
        await WriteAsync(AuditAction.VaultUnlocked, "Unlocked vault with recovery key", cancellationToken);
    }

    /// <summary>Changes the master password.</summary>
    public Task ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        RequirePassword(newPassword);
        return _session.ChangePasswordAsync(currentPassword, newPassword, cancellationToken);
    }

    /// <summary>Locks the vault.</summary>
    public async Task LockAsync(CancellationToken cancellationToken)
    {
        _session.Lock();
        await WriteAsync(AuditAction.VaultLocked, "Locked vault", cancellationToken);
    }

    private async Task WriteAsync(AuditAction action, string description, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        await work.ExecuteAsync(async ct =>
        {
            var header = await work.Vault.GetAsync(ct);
            var id = header?.Id ?? Guid.NewGuid();
            await work.Audit.AddAsync(_projects.Audit(null, AuditedEntityType.Vault, id, action, description), ct);
        }, cancellationToken);
    }

    private static void RequirePassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Trim().Length < 12)
        {
            throw new AppException("Vault.Password.TooShort");
        }
    }
}
