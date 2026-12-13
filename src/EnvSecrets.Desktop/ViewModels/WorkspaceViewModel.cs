using System.Collections.ObjectModel;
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

/// <summary>Hierarchical configuration explorer for one project.</summary>
public partial class WorkspaceViewModel : DesktopViewModel
{
    private readonly SecretService _secrets;
    private readonly EnvironmentService _environments;
    private readonly ConfigurationImportService _import;
    private readonly ConfigurationExportService _export;
    private readonly PreferencesService _preferences;
    private readonly ClipboardGuard _clipboard;
    private readonly IVaultSession _vault;

    /// <summary>Creates the workspace.</summary>
    public WorkspaceViewModel(
        SecretService secrets,
        EnvironmentService environments,
        ConfigurationImportService import,
        ConfigurationExportService export,
        PreferencesService preferences,
        ClipboardGuard clipboard,
        IVaultSession vault,
        IUserInteraction interaction)
        : base(interaction)
    {
        _secrets = secrets;
        _environments = environments;
        _import = import;
        _export = export;
        _preferences = preferences;
        _clipboard = clipboard;
        _vault = vault;
        _vault.Locked += (_, _) => RevealedValue = null;
        SecretTypes = Enum.GetValues<SecretType>();
        ValueTypes = [JsonValueType.String, JsonValueType.Number, JsonValueType.Boolean, JsonValueType.Null];
    }

    /// <summary>Project identifier.</summary>
    public Guid ProjectId { get; private set; }

    /// <summary>Environments of the project.</summary>
    public ObservableCollection<EnvironmentSummary> Environments { get; } = [];

    /// <summary>Tree roots.</summary>
    public ObservableCollection<ConfigurationTreeNode> Roots { get; } = [];

    /// <summary>Search hits. Values are never included.</summary>
    public ObservableCollection<SecretSummary> SearchResults { get; } = [];

    /// <summary>Import preview rows.</summary>
    public ObservableCollection<ImportRow> ImportRows { get; } = [];

    /// <summary>Version rows for the selected secret.</summary>
    public ObservableCollection<SecretVersionSummary> Versions { get; } = [];

    /// <summary>Secret type choices.</summary>
    public SecretType[] SecretTypes { get; }

    /// <summary>JSON type choices.</summary>
    public JsonValueType[] ValueTypes { get; }

    /// <summary>Selected environment.</summary>
    [ObservableProperty]
    private EnvironmentSummary? selectedEnvironment;

    /// <summary>Selected tree node.</summary>
    [ObservableProperty]
    private ConfigurationTreeNode? selectedNode;

    /// <summary>Metadata for the selected secret.</summary>
    [ObservableProperty]
    private SecretSummary? selectedSecret;

    /// <summary>Revealed value. Cleared on lock and hide.</summary>
    [ObservableProperty]
    private string? revealedValue;

    /// <summary>Search text.</summary>
    [ObservableProperty]
    private string search = string.Empty;

    /// <summary>Whether the import preview is open.</summary>
    [ObservableProperty]
    private bool isImporting;

    /// <summary>Whether exact sync is requested.</summary>
    [ObservableProperty]
    private bool exactSync;

    /// <summary>Comparison result for the selected version.</summary>
    [ObservableProperty]
    private string? comparison;

    /// <summary>New secret name.</summary>
    [ObservableProperty]
    private string newName = string.Empty;

    /// <summary>New secret value.</summary>
    [ObservableProperty]
    private string newValue = string.Empty;

    /// <summary>New secret type.</summary>
    [ObservableProperty]
    private SecretType newType = SecretType.Generic;

    /// <summary>New value type.</summary>
    [ObservableProperty]
    private JsonValueType newValueType = JsonValueType.String;

    /// <summary>Whether the new value is sensitive.</summary>
    [ObservableProperty]
    private bool newSensitive = true;

    /// <summary>Replacement value for the selected secret. Kept apart from the create box so an empty create field cannot wipe a secret.</summary>
    [ObservableProperty]
    private string replacementValue = string.Empty;

    /// <summary>Search hit chosen in the result list.</summary>
    [ObservableProperty]
    private SecretSummary? selectedSearch;

    /// <summary>Whether the tree has nodes.</summary>
    [ObservableProperty]
    private bool hasRoots;

    /// <summary>Whether the selected environment has no configuration yet.</summary>
    [ObservableProperty]
    private bool showEmptyExplorer;

    /// <summary>Whether the last search returned rows.</summary>
    [ObservableProperty]
    private bool hasSearchResults;

    private string? _importText;
    private bool _importIsDotEnv;
    private bool _suppressEnvironmentReload;

    /// <summary>Loads environments for a project.</summary>
    public async Task OpenAsync(Guid projectId)
    {
        ProjectId = projectId;
        await RunAsync(async () =>
        {
            var rows = await _environments.ListAsync(projectId, CancellationToken.None);
            Environments.Clear();
            _suppressEnvironmentReload = true;
            foreach (var row in rows)
            {
                Environments.Add(row);
            }

            SelectedEnvironment = Environments.FirstOrDefault(environment => environment.IsDefault) ?? Environments.FirstOrDefault();
            _suppressEnvironmentReload = false;
            await LoadTreeAsync();
        });
    }

    partial void OnSelectedEnvironmentChanged(EnvironmentSummary? value)
    {
        if (_suppressEnvironmentReload || value is null)
        {
            return;
        }

        _ = LoadTreeAsync();
    }

    partial void OnSelectedNodeChanged(ConfigurationTreeNode? value)
    {
        RevealedValue = null;
        _ = LoadSecretAsync(value);
    }

    /// <summary>Loads the tree for the selected environment.</summary>
    [RelayCommand]
    public async Task LoadTreeAsync()
    {
        if (SelectedEnvironment is null)
        {
            Roots.Clear();
            HasRoots = false;
            ShowEmptyExplorer = false;
            return;
        }

        await RunAsync(async () =>
        {
            var tree = await _secrets.GetTreeAsync(SelectedEnvironment.Id, CancellationToken.None);
            Roots.Clear();
            foreach (var node in tree)
            {
                Roots.Add(node);
            }

            HasRoots = Roots.Count > 0;
            ShowEmptyExplorer = !HasRoots;
        });
    }

    /// <summary>Searches metadata in the selected environment.</summary>
    [RelayCommand]
    private async Task SearchAsync()
    {
        await RunAsync(async () =>
        {
            var rows = await _secrets.SearchAsync(Search, CancellationToken.None);
            SearchResults.Clear();
            foreach (var row in rows.Where(row => SelectedEnvironment is null || row.EnvironmentId == SelectedEnvironment.Id))
            {
                SearchResults.Add(row);
            }

            HasSearchResults = SearchResults.Count > 0;
        });
    }

    /// <summary>Selects the tree node that matches the chosen search hit.</summary>
    [RelayCommand]
    private void OpenSearch()
    {
        if (SelectedSearch is null)
        {
            Error = Loc.Current.Translate("Common.SelectFirst");
            return;
        }

        var node = FindNode(Roots, SelectedSearch.Path);
        if (node is null)
        {
            Error = Loc.Current.Translate("Secret.NotFound");
            return;
        }

        SelectedNode = node;
        Error = null;
    }

    /// <summary>Creates a root secret.</summary>
    [RelayCommand]
    private async Task CreateSecretAsync()
    {
        if (SelectedEnvironment is null)
        {
            Error = Loc.Current.Translate("Environment.SelectFirst");
            return;
        }

        if (string.IsNullOrWhiteSpace(NewName))
        {
            Error = Loc.Current.Translate("Secret.Name.Required");
            return;
        }

        await RunAsync(async () =>
        {
            await _secrets.CreateAsync(SelectedEnvironment.Id, NewName, null, NewType, NewValueType, NewSensitive, NewValueType == JsonValueType.Null ? null : NewValue, CancellationToken.None);
            NewName = string.Empty;
            NewValue = string.Empty;
            await LoadTreeAsync();
        });
    }

    /// <summary>Reveals the selected secret.</summary>
    [RelayCommand]
    private async Task RevealAsync()
    {
        if (SelectedSecret is null)
        {
            Error = Loc.Current.Translate("Explorer.Select");
            return;
        }

        await RunAsync(async () =>
        {
            RevealedValue = await _secrets.RevealAsync(SelectedSecret.Id, CancellationToken.None) ?? "null";
        });
    }

    /// <summary>Reveals the selected tree node when it is a secret. Folders only expand.</summary>
    [RelayCommand]
    private async Task RevealSelectedAsync()
    {
        if (SelectedNode?.SecretId is null)
        {
            return;
        }

        await RevealAsync();
    }

    /// <summary>Hides the revealed value.</summary>
    [RelayCommand]
    private void Hide() => RevealedValue = null;

    /// <summary>Copies the selected secret and schedules clipboard clearing.</summary>
    [RelayCommand]
    private async Task CopyAsync()
    {
        if (SelectedSecret is null)
        {
            Error = Loc.Current.Translate("Explorer.Select");
            return;
        }

        await RunAsync(async () =>
        {
            var value = await _secrets.CopyAsync(SelectedSecret.Id, CancellationToken.None);
            var preferences = await _preferences.GetAsync(CancellationToken.None);
            await _clipboard.CopyAsync(value, preferences);
        });
    }

    /// <summary>Deletes the selected secret.</summary>
    [RelayCommand]
    private async Task DeleteSecretAsync()
    {
        if (SelectedSecret is null)
        {
            Error = Loc.Current.Translate("Explorer.Select");
            return;
        }

        var preferences = await _preferences.GetAsync(CancellationToken.None);
        if (preferences.ConfirmBeforeDelete && !await Interaction.ConfirmAsync(Loc.Current.Translate("Secret.DeleteConfirm"), true))
        {
            return;
        }

        var id = SelectedSecret.Id;
        await RunAsync(async () =>
        {
            await _secrets.DeleteAsync(id, CancellationToken.None);
            SelectedSecret = null;
            await LoadTreeAsync();
        });
    }

    /// <summary>Replaces the selected secret value and writes a new version.</summary>
    [RelayCommand]
    private async Task UpdateValueAsync()
    {
        if (SelectedSecret is null)
        {
            Error = Loc.Current.Translate("Explorer.Select");
            return;
        }

        if (string.IsNullOrWhiteSpace(ReplacementValue))
        {
            Error = Loc.Current.Translate("Secret.Value.Required");
            return;
        }

        var secret = SelectedSecret;
        var replacement = ReplacementValue;
        await RunAsync(async () =>
        {
            await _secrets.UpdateAsync(secret.Id, secret.Name, secret.Description, secret.SecretType, secret.IsSensitive, replacement, true, CancellationToken.None);
            ReplacementValue = string.Empty;
            RevealedValue = null;
            await LoadTreeAsync();
        });
    }

    /// <summary>Duplicates the selected secret under a new root name.</summary>
    [RelayCommand]
    private async Task DuplicateAsync()
    {
        if (SelectedSecret is null)
        {
            Error = Loc.Current.Translate("Explorer.Select");
            return;
        }

        if (string.IsNullOrWhiteSpace(NewName))
        {
            Error = Loc.Current.Translate("Secret.Name.Required");
            return;
        }

        var id = SelectedSecret.Id;
        await RunAsync(async () =>
        {
            await _secrets.DuplicateAsync(id, NewName, CancellationToken.None);
            NewName = string.Empty;
            await LoadTreeAsync();
        });
    }

    /// <summary>Compares a stored version with the current one. Sensitive plaintext stays hidden.</summary>
    [RelayCommand]
    private async Task CompareAsync(int versionNumber)
    {
        if (SelectedSecret is null)
        {
            return;
        }

        var secret = SelectedSecret;
        await RunAsync(async () =>
        {
            var preferences = await _preferences.GetAsync(CancellationToken.None);
            var reveal = !preferences.HideSecretValues && !secret.IsSensitive;
            var result = await _secrets.CompareAsync(secret.Id, versionNumber, secret.CurrentVersionNumber, reveal, CancellationToken.None);
            Comparison = result.ValuesHidden
                ? Loc.Current.Translate("Secret.Hidden")
                : result.AreEqual
                    ? Loc.Current.Translate("Secret.Equal")
                    : Loc.Current.Translate("Secret.Different") + " " + result.LeftDisplay + " / " + result.RightDisplay;
        });
    }

    /// <summary>Loads version metadata.</summary>
    [RelayCommand]
    private async Task LoadHistoryAsync()
    {
        if (SelectedSecret is null)
        {
            Error = Loc.Current.Translate("Explorer.Select");
            return;
        }

        await RunAsync(async () =>
        {
            var versions = await _secrets.ListVersionsAsync(SelectedSecret.Id, CancellationToken.None);
            Versions.Clear();
            foreach (var version in versions)
            {
                Versions.Add(version);
            }
        });
    }

    /// <summary>Restores a version.</summary>
    [RelayCommand]
    private async Task RestoreAsync(int versionNumber)
    {
        if (SelectedSecret is null)
        {
            return;
        }

        if (!await Interaction.ConfirmAsync(Loc.Current.Translate("Secret.RestoreConfirm")))
        {
            return;
        }

        var id = SelectedSecret.Id;
        await RunAsync(async () =>
        {
            await _secrets.RestoreAsync(id, versionNumber, CancellationToken.None);
            RevealedValue = null;
            await LoadHistoryAsync();
            await LoadTreeAsync();
        });
    }

    /// <summary>Opens a JSON import preview.</summary>
    [RelayCommand]
    private async Task BeginJsonImportAsync() => await BeginImportAsync(false);

    /// <summary>Opens a dotenv import preview.</summary>
    [RelayCommand]
    private async Task BeginDotEnvImportAsync() => await BeginImportAsync(true);

    /// <summary>Applies the selected import rows.</summary>
    [RelayCommand]
    private async Task ApplyImportAsync()
    {
        if (SelectedEnvironment is null || _importText is null)
        {
            return;
        }

        if (ExactSync && !await Interaction.ConfirmAsync(Loc.Current.Translate("Import.ExactWarning")))
        {
            return;
        }

        await RunAsync(async () =>
        {
            var request = new ImportApplyRequest(
                ImportRows.Where(row => row.IsSelected).Select(row => row.Path).ToArray(),
                ExactSync,
                ExactSync,
                null);
            if (_importIsDotEnv)
            {
                await _import.ApplyDotEnvAsync(SelectedEnvironment.Id, _importText, request, CancellationToken.None);
            }
            else
            {
                await _import.ApplyAsync(SelectedEnvironment.Id, _importText, request, CancellationToken.None);
            }

            IsImporting = false;
            _importText = null;
            await LoadTreeAsync();
        });
    }

    /// <summary>Exports sanitized JSON.</summary>
    [RelayCommand]
    private async Task ExportSanitizedAsync() => await ExportAsync(includeSecrets: false, dotenv: false);

    /// <summary>Exports JSON with real values after confirmation.</summary>
    [RelayCommand]
    private async Task ExportRealAsync() => await ExportAsync(includeSecrets: true, dotenv: false);

    /// <summary>Exports sanitized dotenv.</summary>
    [RelayCommand]
    private async Task ExportDotEnvSanitizedAsync() => await ExportAsync(includeSecrets: false, dotenv: true);

    /// <summary>Exports dotenv with real values after confirmation.</summary>
    [RelayCommand]
    private async Task ExportDotEnvRealAsync() => await ExportAsync(includeSecrets: true, dotenv: true);

    private async Task BeginImportAsync(bool dotenv)
    {
        if (SelectedEnvironment is null)
        {
            Error = Loc.Current.Translate("Environment.SelectFirst");
            return;
        }

        var text = await Interaction.ReadTextFileAsync(dotenv ? "*.env" : "*.json");
        if (text is null)
        {
            return;
        }

        _importText = text;
        _importIsDotEnv = dotenv;
        await RunAsync(async () =>
        {
            var preview = dotenv
                ? await _import.PreviewAsync(SelectedEnvironment.Id, ToJson(text), CancellationToken.None)
                : await _import.PreviewAsync(SelectedEnvironment.Id, text, CancellationToken.None);
            ImportRows.Clear();
            foreach (var row in preview)
            {
                ImportRows.Add(new ImportRow(row));
            }

            IsImporting = true;
        });
    }

    private async Task ExportAsync(bool includeSecrets, bool dotenv)
    {
        if (SelectedEnvironment is null)
        {
            Error = Loc.Current.Translate("Environment.SelectFirst");
            return;
        }

        if (includeSecrets && !await Interaction.ConfirmAsync(Loc.Current.Translate("Export.Warning")))
        {
            return;
        }

        await RunAsync(async () =>
        {
            var content = dotenv
                ? await _export.ExportDotEnvAsync(SelectedEnvironment.Id, includeSecrets, includeSecrets, CancellationToken.None)
                : await _export.ExportJsonAsync(SelectedEnvironment.Id, includeSecrets, includeSecrets, null, CancellationToken.None);
            var name = dotenv ? SelectedEnvironment.Name + ".env" : SelectedEnvironment.Name + ".json";
            await Interaction.WriteTextFileAsync(name, dotenv ? "*.env" : "*.json", content);
        });
    }

    private async Task LoadSecretAsync(ConfigurationTreeNode? node)
    {
        SelectedSecret = null;
        Versions.Clear();
        if (node?.SecretId is not Guid id)
        {
            return;
        }

        await RunAsync(async () => SelectedSecret = await _secrets.GetAsync(id, CancellationToken.None));
    }

    private static ConfigurationTreeNode? FindNode(IEnumerable<ConfigurationTreeNode> nodes, string path)
    {
        foreach (var node in nodes)
        {
            if (string.Equals(node.Path, path, StringComparison.Ordinal))
            {
                return node;
            }

            var child = FindNode(node.Children, path);
            if (child is not null)
            {
                return child;
            }
        }

        return null;
    }

    private static string ToJson(string dotenv)
    {
        var entries = Application.ImportExport.DotEnvCodec.Parse(dotenv);
        var body = string.Join(',', entries.Select(entry => "\"" + entry.Key.Replace("\"", "\\\"", StringComparison.Ordinal) + "\":\"" + (entry.Value ?? string.Empty).Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\""));
        return "{" + body + "}";
    }
}

/// <summary>Mutable import preview row.</summary>
public partial class ImportRow : ObservableObject
{
    /// <summary>Creates a row from a diff entry.</summary>
    public ImportRow(ImportDiffEntry entry)
    {
        Path = entry.Path;
        Name = entry.Name;
        Change = entry.Change.ToString();
        Kind = entry.Kind.ToString();
        ValueType = entry.ValueType.ToString();
        IsSensitive = entry.IsSensitive;
        CurrentDisplay = entry.IsSensitive ? null : entry.CurrentDisplay;
        NewDisplay = entry.IsSensitive ? null : entry.NewDisplay;
        IsSelected = entry.Selected;
    }

    /// <summary>JSON pointer.</summary>
    public string Path { get; }

    /// <summary>Display name.</summary>
    public string Name { get; }

    /// <summary>Change kind.</summary>
    public string Change { get; }

    /// <summary>Node kind.</summary>
    public string Kind { get; }

    /// <summary>Value type.</summary>
    public string ValueType { get; }

    /// <summary>Whether the value is sensitive.</summary>
    public bool IsSensitive { get; }

    /// <summary>Current non-sensitive value.</summary>
    public string? CurrentDisplay { get; }

    /// <summary>Incoming non-sensitive value.</summary>
    public string? NewDisplay { get; }

    /// <summary>Whether the row will be applied.</summary>
    [ObservableProperty]
    private bool isSelected;
}
