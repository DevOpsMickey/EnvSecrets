using System.Collections.ObjectModel;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnvSecrets.Application.Abstractions;
using EnvSecrets.Application.DTOs;
using EnvSecrets.Application.Features;
using EnvSecrets.Desktop.Localization;
using EnvSecrets.Desktop.Services;
using EnvSecrets.Domain.Entities;
using EnvSecrets.Domain.Enums;

namespace EnvSecrets.Desktop.ViewModels;

/// <summary>Sidebar destination.</summary>
public partial class NavigationItem : ObservableObject
{
    /// <summary>Creates a destination.</summary>
    public NavigationItem(string key, string iconKey, string colorKey)
    {
        Key = key;
        IconKey = iconKey;
        ColorKey = colorKey;
        Title = Loc.Current.Translate("Nav." + key);
    }

    /// <summary>Stable section key.</summary>
    public string Key { get; }

    /// <summary>Icon catalog key.</summary>
    public string IconKey { get; }

    /// <summary>Tile color.</summary>
    public string ColorKey { get; }

    /// <summary>Whether this destination is the current section.</summary>
    [ObservableProperty]
    private bool isSelected;

    /// <summary>Localized title.</summary>
    [ObservableProperty]
    private string title;

    /// <summary>Refreshes the title after a language change.</summary>
    public void Refresh() => Title = Loc.Current.Translate("Nav." + Key);
}

/// <summary>Application shell.</summary>
public partial class MainWindowViewModel : DesktopViewModel
{
    private readonly IUnitOfWorkFactory _factory;
    private readonly VaultService _vault;
    private readonly PreferencesService _preferences;
    private readonly IVaultMaintenance _maintenance;
    private readonly ClipboardGuard _clipboard;
    private readonly InsightService _insights;
    private UserPreferences _settings = UserPreferences.CreateDefault();
    private DateTime _lastActivity = DateTime.UtcNow;

    /// <summary>Creates the shell.</summary>
    public MainWindowViewModel(
        IUnitOfWorkFactory factory,
        VaultService vault,
        PreferencesService preferences,
        InsightService insights,
        IVaultMaintenance maintenance,
        ProjectListViewModel projects,
        ProjectListViewModel favorites,
        ProjectListViewModel recent,
        EnvironmentListViewModel environments,
        WorkspaceViewModel workspace,
        ClipboardGuard clipboard,
        IUserInteraction interaction)
        : base(interaction)
    {
        _factory = factory;
        _vault = vault;
        _preferences = preferences;
        _insights = insights;
        _maintenance = maintenance;
        _clipboard = clipboard;
        Projects = projects;
        Favorites = favorites;
        Recent = recent;
        Environments = environments;
        Workspace = workspace;
        Navigation =
        [
            new("Dashboard", "layers", "blue"),
            new("Projects", "folder", "teal"),
            new("Favorites", "star", "amber"),
            new("Recent", "clock", "slate"),
            new("Environments", "server", "green"),
            new("Audit", "shield", "red"),
            new("Settings", "settings", "slate"),
            new("About", "globe", "blue")
        ];
        Navigation[0].IsSelected = true;
        Activity = [];
        AuditEntries = [];
        FavoritesPreview = [];
        Languages = ["es-MX", "en-US"];
        Themes = ["System", "Light", "Dark"];
        Accents = Controls.ColorMap.Keys;
        Fonts = ["Small", "Medium", "Large"];
        Densities = ["Compact", "Comfortable"];
        Sections = Navigation.Select(item => item.Key.ToLowerInvariant()).ToArray();
        Version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0";
        DatabasePath = maintenance.DatabasePath;
        Interaction.Notified += message => Status = message;
    }

    /// <summary>Projects page.</summary>
    public ProjectListViewModel Projects { get; }

    /// <summary>Favorites page.</summary>
    public ProjectListViewModel Favorites { get; }

    /// <summary>Recent page.</summary>
    public ProjectListViewModel Recent { get; }

    /// <summary>Environments page.</summary>
    public EnvironmentListViewModel Environments { get; }

    /// <summary>Open project.</summary>
    public WorkspaceViewModel Workspace { get; }

    /// <summary>Sidebar items.</summary>
    public NavigationItem[] Navigation { get; }

    /// <summary>Dashboard activity.</summary>
    public ObservableCollection<AuditLine> Activity { get; }

    /// <summary>Audit page.</summary>
    public ObservableCollection<AuditLine> AuditEntries { get; }

    /// <summary>Favorite projects on the dashboard.</summary>
    public ObservableCollection<ProjectSummary> FavoritesPreview { get; }

    /// <summary>Language choices.</summary>
    public string[] Languages { get; }

    /// <summary>Theme choices.</summary>
    public string[] Themes { get; }

    /// <summary>Accent choices.</summary>
    public IReadOnlyList<string> Accents { get; }

    /// <summary>Font choices.</summary>
    public string[] Fonts { get; }

    /// <summary>Density choices.</summary>
    public string[] Densities { get; }

    /// <summary>Startup sections.</summary>
    public string[] Sections { get; }

    /// <summary>Application version.</summary>
    public string Version { get; }

    /// <summary>Vault database path.</summary>
    public string DatabasePath { get; }

    /// <summary>Whether the vault is unlocked.</summary>
    [ObservableProperty]
    private bool isUnlocked;

    /// <summary>Whether the gate is creating a vault.</summary>
    [ObservableProperty]
    private bool isCreatingVault;

    /// <summary>Master password field. Cleared after use; the immutable string cannot be wiped.</summary>
    [ObservableProperty]
    private string password = string.Empty;

    /// <summary>Password confirmation.</summary>
    [ObservableProperty]
    private string confirmPassword = string.Empty;

    /// <summary>Recovery key shown once.</summary>
    [ObservableProperty]
    private string? recoveryKey;

    /// <summary>Selected section.</summary>
    [ObservableProperty]
    private string section = "Dashboard";

    /// <summary>Status line.</summary>
    [ObservableProperty]
    private string? status;

    /// <summary>Whether the overview has projects.</summary>
    [ObservableProperty]
    private bool hasProjects;

    /// <summary>Whether the overview has activity.</summary>
    [ObservableProperty]
    private bool hasActivity;

    /// <summary>Whether the audit page has rows.</summary>
    [ObservableProperty]
    private bool hasAudit;

    /// <summary>Filters the audit sentences already loaded.</summary>
    [ObservableProperty]
    private string auditSearch = string.Empty;

    /// <summary>Action group filter.</summary>
    [ObservableProperty]
    private string auditKind = "all";

    /// <summary>Period filter.</summary>
    [ObservableProperty]
    private string auditPeriod = "all";

    private readonly List<AuditLine> _auditSource = [];

    /// <summary>Dashboard counts.</summary>
    [ObservableProperty]
    private int projectCount;

    /// <summary>Environment count.</summary>
    [ObservableProperty]
    private int environmentCount;

    /// <summary>Secret count.</summary>
    [ObservableProperty]
    private int secretCount;

    /// <summary>Favorite project count.</summary>
    [ObservableProperty]
    private int favoriteCount;

    /// <summary>When true, password boxes show their characters.</summary>
    [ObservableProperty]
    private bool showPassword;

    /// <summary>Mask for the vault password fields.</summary>
    public char PasswordMask => ShowPassword ? '\0' : '*';

    /// <summary>Known date formats. The saved value is kept even if it is custom.</summary>
    public ObservableCollection<string> DateFormats { get; } = ["yyyy-MM-dd", "dd/MM/yyyy", "d MMM yyyy"];

    /// <summary>Known time formats.</summary>
    public ObservableCollection<string> TimeFormats { get; } = ["HH:mm", "h:mm tt"];

    /// <summary>Audit kind filters.</summary>
    public string[] AuditKinds { get; } = ["all", "access", "create", "edit", "delete", "security"];

    /// <summary>Audit period filters, in days. all means no limit.</summary>
    public string[] AuditPeriods { get; } = ["all", "7", "30"];

    /// <summary>Settings fields.</summary>
    [ObservableProperty] private string language = "es-MX";
    [ObservableProperty] private string theme = "System";
    [ObservableProperty] private string accent = "blue";
    [ObservableProperty] private string fontSize = "Medium";
    [ObservableProperty] private string density = "Comfortable";
    [ObservableProperty] private bool startMinimized;
    [ObservableProperty] private bool minimizeToTray;
    [ObservableProperty] private bool confirmBeforeDelete = true;
    [ObservableProperty] private int autoLockMinutes = 15;
    [ObservableProperty] private bool clearClipboard = true;
    [ObservableProperty] private int clipboardDelay = 30;
    [ObservableProperty] private bool hideValues = true;
    [ObservableProperty] private bool animations = true;
    [ObservableProperty] private string startupSection = "dashboard";
    [ObservableProperty] private string dateFormat = "yyyy-MM-dd";
    [ObservableProperty] private string timeFormat = "HH:mm";
    [ObservableProperty] private string currentPassword = string.Empty;
    [ObservableProperty] private string newPassword = string.Empty;

    /// <summary>True when the window should start minimized.</summary>
    public bool ShouldStartMinimized => _settings.StartMinimized;

    /// <summary>True when closing should hide the window.</summary>
    public bool ShouldMinimizeToTray => _settings.MinimizeToTray;

    /// <summary>Loads preferences and decides between create, unlock, and the shell.</summary>
    [RelayCommand]
    public async Task InitializeAsync()
    {
        await RunAsync(async () =>
        {
            _settings = await _preferences.GetAsync(CancellationToken.None);
            CopySettings(_settings);
            Appearance.Apply(_settings, Loc.Current);
            await using var work = _factory.Create();
            var vault = await work.Vault.GetAsync(CancellationToken.None);
            IsCreatingVault = vault is null;
            IsUnlocked = false;
        });
    }

    /// <summary>Creates the vault and shows the recovery key once.</summary>
    [RelayCommand]
    private async Task CreateVaultAsync()
    {
        if (!string.Equals(Password, ConfirmPassword, StringComparison.Ordinal))
        {
            Error = Loc.Current.Translate("Vault.PasswordMismatch");
            return;
        }

        var password = Password;
        Password = string.Empty;
        ConfirmPassword = string.Empty;
        await RunAsync(async () =>
        {
            RecoveryKey = await _vault.CreateAsync(password, CancellationToken.None);
        });
    }

    /// <summary>Copies the recovery key without scheduling a clipboard clear.</summary>
    [RelayCommand]
    private Task CopyRecoveryAsync() => _clipboard.KeepAsync(RecoveryKey);

    /// <summary>Writes the recovery key to a text file chosen by the user.</summary>
    [RelayCommand]
    private async Task SaveRecoveryAsync()
    {
        if (string.IsNullOrWhiteSpace(RecoveryKey))
        {
            return;
        }

        var saved = await Interaction.WriteTextFileAsync(
            "envsecrets-recovery.txt",
            "*.txt",
            "EnvSecrets" + Environment.NewLine + Loc.Current.Translate("Vault.RecoveryHint") + Environment.NewLine + Environment.NewLine + RecoveryKey + Environment.NewLine);
        if (saved)
        {
            Status = Loc.Current.Translate("Vault.SavedFile");
        }
    }

    /// <summary>Continues after the recovery key has been stored by the user.</summary>
    [RelayCommand]
    private async Task AcknowledgeRecoveryAsync()
    {
        RecoveryKey = null;
        IsUnlocked = true;
        await EnterAsync();
    }

    /// <summary>Unlocks an existing vault.</summary>
    [RelayCommand]
    private async Task UnlockAsync()
    {
        var password = Password;
        Password = string.Empty;
        await RunAsync(async () =>
        {
            await _vault.UnlockAsync(password, CancellationToken.None);
            IsUnlocked = true;
            await EnterAsync();
        });
    }

    /// <summary>Unlocks with the recovery key typed into the password field.</summary>
    [RelayCommand]
    private async Task UnlockRecoveryAsync()
    {
        var key = Password;
        Password = string.Empty;
        await RunAsync(async () =>
        {
            await _vault.UnlockWithRecoveryAsync(key, CancellationToken.None);
            IsUnlocked = true;
            await EnterAsync();
        });
    }

    /// <summary>Locks the vault and returns to the gate.</summary>
    [RelayCommand]
    public async Task LockAsync()
    {
        await _vault.LockAsync(CancellationToken.None);
        IsUnlocked = false;
        IsCreatingVault = false;
        Section = "Dashboard";
    }

    /// <summary>Records user activity for the auto-lock timer.</summary>
    public void RegisterActivity() => _lastActivity = DateTime.UtcNow;

    /// <summary>Locks when the idle time exceeds the preference. Called by the window timer.</summary>
    public async Task CheckAutoLockAsync()
    {
        if (!IsUnlocked || _settings.AutoLockMinutes <= 0)
        {
            return;
        }

        if (DateTime.UtcNow - _lastActivity >= TimeSpan.FromMinutes(_settings.AutoLockMinutes))
        {
            await LockAsync();
        }
    }

    /// <summary>Opens a section.</summary>
    [RelayCommand]
    public async Task NavigateAsync(string key)
    {
        Section = key;
        RegisterActivity();
        await RefreshSectionAsync();
    }

    /// <summary>Opens a project workspace.</summary>
    public async Task OpenProjectAsync(Guid projectId)
    {
        Section = "Workspace";
        await _preferences.RememberProjectAsync(projectId, CancellationToken.None);
        await Workspace.OpenAsync(projectId);
    }

    /// <summary>Opens a project and selects one of its environments.</summary>
    public async Task OpenEnvironmentAsync(Guid projectId, Guid environmentId)
    {
        await OpenProjectAsync(projectId);
        var match = Workspace.Environments.FirstOrDefault(item => item.Id == environmentId);
        if (match is not null && !ReferenceEquals(match, Workspace.SelectedEnvironment))
        {
            Workspace.SelectedEnvironment = match;
        }
    }

    /// <summary>Opens a favorite from the overview.</summary>
    [RelayCommand]
    private Task OpenFavoriteAsync(ProjectSummary project) => OpenProjectAsync(project.Id);

    partial void OnSectionChanged(string value)
    {
        foreach (var item in Navigation)
        {
            item.IsSelected = item.Key == value;
        }
    }

    /// <summary>Loads the dashboard.</summary>
    [RelayCommand]
    public async Task LoadDashboardAsync()
    {
        await RunAsync(async () =>
        {
            var dashboard = await _insights.GetDashboardAsync(CancellationToken.None);
            ProjectCount = dashboard.ProjectCount;
            EnvironmentCount = dashboard.EnvironmentCount;
            SecretCount = dashboard.SecretCount;
            HasProjects = dashboard.ProjectCount > 0;
            Activity.Clear();
            foreach (var entry in dashboard.RecentActivity)
            {
                var line = AuditText.Format(entry);
                Activity.Add(new AuditLine { When = line.When, Text = line.Text });
            }

            HasActivity = Activity.Count > 0;

            FavoritesPreview.Clear();
            foreach (var project in dashboard.Favorites)
            {
                FavoritesPreview.Add(project);
            }

            FavoriteCount = dashboard.Favorites.Count;
        });
    }

    /// <summary>Loads the audit log.</summary>
    [RelayCommand]
    public async Task LoadAuditAsync()
    {
        await RunAsync(async () =>
        {
            await Projects.LoadAsync();
            var names = Projects.Items.ToDictionary(project => project.Id, project => project.Name);
            var rows = await _insights.ListAuditAsync(200, CancellationToken.None);
            _auditSource.Clear();
            foreach (var row in rows)
            {
                var line = AuditText.Format(row);
                _auditSource.Add(new AuditLine
                {
                    When = line.When,
                    Text = line.Text,
                    OccurredAtUtc = row.OccurredAtUtc,
                    Kind = AuditText.KindOf(row.Action),
                    Project = row.ProjectId is Guid id && names.TryGetValue(id, out var name) ? name : "—"
                });
            }

            ApplyAuditFilter();
        });
    }

    partial void OnAuditSearchChanged(string value) => ApplyAuditFilter();

    partial void OnAuditKindChanged(string value) => ApplyAuditFilter();

    partial void OnAuditPeriodChanged(string value) => ApplyAuditFilter();

    partial void OnShowPasswordChanged(bool value) => OnPropertyChanged(nameof(PasswordMask));

    private void ApplyAuditFilter()
    {
        var cutoff = AuditPeriod switch
        {
            "7" => DateTime.UtcNow.AddDays(-7),
            "30" => DateTime.UtcNow.AddDays(-30),
            _ => DateTime.MinValue
        };
        AuditEntries.Clear();
        foreach (var line in _auditSource)
        {
            if (AuditKind != "all" && line.Kind != AuditKind)
            {
                continue;
            }

            if (line.OccurredAtUtc < cutoff)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(AuditSearch)
                && !line.Text.Contains(AuditSearch, StringComparison.OrdinalIgnoreCase)
                && !line.When.Contains(AuditSearch, StringComparison.OrdinalIgnoreCase)
                && !line.Project.Contains(AuditSearch, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            AuditEntries.Add(line);
        }

        HasAudit = AuditEntries.Count > 0;
    }

    /// <summary>Opens Projects and the create form.</summary>
    [RelayCommand]
    private async Task StartProjectAsync()
    {
        await NavigateAsync("Projects");
        Projects.BeginCreateCommand.Execute(null);
    }

    /// <summary>Shows or hides password characters.</summary>
    [RelayCommand]
    private void TogglePassword() => ShowPassword = !ShowPassword;

    /// <summary>Opens the public repository.</summary>
    [RelayCommand]
    private void OpenRepository()
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = "https://github.com/DevOpsMickey/EnvSecrets",
            UseShellExecute = true
        });
    }

    /// <summary>Opens the folder that holds the vault database.</summary>
    [RelayCommand]
    private void OpenDatabaseFolder()
    {
        var folder = Path.GetDirectoryName(DatabasePath);
        if (string.IsNullOrWhiteSpace(folder))
        {
            return;
        }

        Directory.CreateDirectory(folder);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = folder,
            UseShellExecute = true
        });
    }

    /// <summary>Saves settings and applies them immediately.</summary>
    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        await RunAsync(async () =>
        {
            await _preferences.SaveAsync(
                Language.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? AppLanguage.EnUs : AppLanguage.EsMx,
                Enum.Parse<ThemeMode>(Theme),
                Accent,
                Enum.Parse<FontSizeOption>(FontSize),
                Enum.Parse<UiDensity>(Density),
                StartMinimized,
                MinimizeToTray,
                ConfirmBeforeDelete,
                AutoLockMinutes,
                ClearClipboard,
                ClipboardDelay,
                HideValues,
                StartupSection,
                true,
                DateFormat,
                TimeFormat,
                Animations,
                CancellationToken.None);
            _settings = await _preferences.GetAsync(CancellationToken.None);
            Appearance.Apply(_settings, Loc.Current);
            foreach (var item in Navigation)
            {
                item.Refresh();
            }

            Status = Loc.Current.Translate("Status.Saved");
        });
    }

    /// <summary>Changes the master password.</summary>
    [RelayCommand]
    private async Task ChangePasswordAsync()
    {
        var current = CurrentPassword;
        var next = NewPassword;
        await RunAsync(async () =>
        {
            await _vault.ChangePasswordAsync(current, next, CancellationToken.None);
            CurrentPassword = string.Empty;
            NewPassword = string.Empty;
            Status = Loc.Current.Translate("Status.Saved");
        });
    }

    /// <summary>Creates a timestamped database backup.</summary>
    [RelayCommand]
    private async Task BackupAsync()
    {
        await RunAsync(async () =>
        {
            var path = await _maintenance.CreateBackupAsync(CancellationToken.None);
            Status = Loc.Current.Translate("Status.Backup") + " " + path;
        });
    }

    private async Task EnterAsync()
    {
        RegisterActivity();
        var start = _settings.StartupSection;
        Section = string.Equals(start, "dashboard", StringComparison.OrdinalIgnoreCase) ? "Dashboard" : char.ToUpperInvariant(start[0]) + start[1..];
        if (!Navigation.Any(item => item.Key == Section))
        {
            Section = "Dashboard";
        }

        await RefreshSectionAsync();
        if (_settings.RestoreLastProject && _settings.LastProjectId is Guid projectId)
        {
            await OpenProjectAsync(projectId);
        }
    }

    private async Task RefreshSectionAsync()
    {
        switch (Section)
        {
            case "Dashboard":
                await LoadDashboardAsync();
                break;
            case "Projects":
                await Projects.LoadAsync();
                break;
            case "Favorites":
                await Favorites.LoadAsync();
                break;
            case "Recent":
                await Recent.LoadAsync();
                break;
            case "Environments":
                await Environments.LoadAsync();
                break;
            case "Audit":
                await LoadAuditAsync();
                break;
        }
    }

    private void CopySettings(UserPreferences preferences)
    {
        Language = preferences.Language == AppLanguage.EnUs ? "en-US" : "es-MX";
        Theme = preferences.Theme.ToString();
        Accent = preferences.AccentColor;
        FontSize = preferences.FontSize.ToString();
        Density = preferences.UiDensity.ToString();
        StartMinimized = preferences.StartMinimized;
        MinimizeToTray = preferences.MinimizeToTray;
        ConfirmBeforeDelete = preferences.ConfirmBeforeDelete;
        AutoLockMinutes = preferences.AutoLockMinutes;
        ClearClipboard = preferences.ClearClipboardAfterCopy;
        ClipboardDelay = preferences.ClipboardClearDelaySeconds;
        HideValues = preferences.HideSecretValues;
        Animations = preferences.AnimationsEnabled;
        StartupSection = preferences.StartupSection;
        DateFormat = preferences.DateFormat;
        TimeFormat = preferences.TimeFormat;
        if (!DateFormats.Contains(DateFormat))
        {
            DateFormats.Insert(0, DateFormat);
        }

        if (!TimeFormats.Contains(TimeFormat))
        {
            TimeFormats.Insert(0, TimeFormat);
        }
    }
}
