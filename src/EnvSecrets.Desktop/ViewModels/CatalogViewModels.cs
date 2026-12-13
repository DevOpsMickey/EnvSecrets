using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnvSecrets.Application.DTOs;
using EnvSecrets.Application.Features;
using EnvSecrets.Desktop.Controls;
using EnvSecrets.Desktop.Localization;
using EnvSecrets.Desktop.Services;
using EnvSecrets.Domain.Enums;
using EnvSecrets.Domain.Rules;

namespace EnvSecrets.Desktop.ViewModels;

/// <summary>Project list.</summary>
public partial class ProjectListViewModel : DesktopViewModel
{
    private readonly ProjectService _projects;
    private readonly PreferencesService _preferences;

    /// <summary>Creates the list.</summary>
    public ProjectListViewModel(ProjectService projects, PreferencesService preferences, IUserInteraction interaction, string filter)
        : base(interaction)
    {
        _projects = projects;
        _preferences = preferences;
        Filter = filter;
        Icons = IconMap.Keys;
        Colors = ColorMap.Keys;
        ArchiveLabel = Loc.Current.Translate("Common.Archive");
    }

    /// <summary>Opens a project in the workspace. The shell assigns this.</summary>
    public Func<Guid, Task> OpenProject { get; set; } = _ => Task.CompletedTask;

    /// <summary>Label for archive or restore, following the selection.</summary>
    [ObservableProperty]
    private string archiveLabel;

    /// <summary>all, favorites, or recent.</summary>
    public string Filter { get; }

    /// <summary>Rows.</summary>
    public ObservableCollection<ProjectSummary> Items { get; } = [];

    /// <summary>Icon choices.</summary>
    public IReadOnlyList<string> Icons { get; }

    /// <summary>Color choices.</summary>
    public IReadOnlyList<string> Colors { get; }

    /// <summary>Whether the list has rows.</summary>
    [ObservableProperty]
    private bool hasItems;

    /// <summary>Selected row.</summary>
    [ObservableProperty]
    private ProjectSummary? selected;

    /// <summary>Search text.</summary>
    [ObservableProperty]
    private string search = string.Empty;

    /// <summary>name or updated.</summary>
    [ObservableProperty]
    private string sort = "name";

    /// <summary>Sort choices.</summary>
    public string[] Sorts { get; } = ["name", "updated"];

    /// <summary>Include archived projects.</summary>
    [ObservableProperty]
    private bool includeArchived;

    /// <summary>Editor visibility.</summary>
    [ObservableProperty]
    private bool isEditing;

    /// <summary>Editor name.</summary>
    [ObservableProperty]
    private string editName = string.Empty;

    /// <summary>Editor description.</summary>
    [ObservableProperty]
    private string editDescription = string.Empty;

    /// <summary>Editor icon.</summary>
    [ObservableProperty]
    private string editIcon = "folder";

    /// <summary>Editor color.</summary>
    [ObservableProperty]
    private string editColor = "blue";

    /// <summary>Editor favorite flag.</summary>
    [ObservableProperty]
    private bool editFavorite;

    private Guid? _editingId;

    /// <summary>Reloads the list.</summary>
    [RelayCommand]
    public async Task LoadAsync()
    {
        await RunAsync(async () =>
        {
            var projects = await _projects.ListAsync(IncludeArchived || Filter == "recent", CancellationToken.None);
            IEnumerable<ProjectSummary> rows = projects;
            if (Filter == "favorites")
            {
                rows = rows.Where(project => project.IsFavorite);
            }

            if (!string.IsNullOrWhiteSpace(Search))
            {
                rows = rows.Where(project =>
                    project.Name.Contains(Search, StringComparison.OrdinalIgnoreCase)
                    || project.Description.Contains(Search, StringComparison.OrdinalIgnoreCase));
            }

            rows = Sort == "updated"
                ? rows.OrderByDescending(project => project.UpdatedAtUtc)
                : rows.OrderBy(project => project.Name, StringComparer.CurrentCultureIgnoreCase);
            if (Filter == "recent")
            {
                rows = rows.OrderByDescending(project => project.UpdatedAtUtc).Take(12);
            }

            Items.Clear();
            foreach (var project in rows)
            {
                Items.Add(project);
            }

            HasItems = Items.Count > 0;
        });
    }

    partial void OnIncludeArchivedChanged(bool value) => _ = LoadAsync();

    partial void OnSortChanged(string value) => _ = LoadAsync();

    partial void OnSelectedChanged(ProjectSummary? value) =>
        ArchiveLabel = Loc.Current.Translate(value?.IsArchived == true ? "Common.Restore" : "Common.Archive");

    /// <summary>Starts a new project.</summary>
    [RelayCommand]
    private void BeginCreate()
    {
        _editingId = null;
        EditName = string.Empty;
        EditDescription = string.Empty;
        EditIcon = "folder";
        EditColor = "blue";
        EditFavorite = false;
        IsEditing = true;
        Error = null;
    }

    /// <summary>Starts editing the selection.</summary>
    [RelayCommand]
    private void BeginEdit()
    {
        if (!RequireSelection())
        {
            return;
        }

        _editingId = Selected!.Id;
        EditName = Selected.Name;
        EditDescription = Selected.Description;
        EditIcon = Selected.IconKey;
        EditColor = Selected.ColorKey;
        EditFavorite = Selected.IsFavorite;
        IsEditing = true;
    }

    /// <summary>Closes the editor.</summary>
    [RelayCommand]
    private void CancelEdit() => IsEditing = false;

    /// <summary>Saves the editor.</summary>
    [RelayCommand]
    private async Task SaveAsync()
    {
        await RunAsync(async () =>
        {
            if (_editingId is Guid id)
            {
                await _projects.UpdateAsync(id, EditName, EditDescription, EditIcon, EditColor, EditFavorite, CancellationToken.None);
            }
            else
            {
                var created = await _projects.CreateAsync(EditName, EditDescription, EditIcon, EditColor, CancellationToken.None);
                if (EditFavorite)
                {
                    await _projects.SetFavoriteAsync(created, true, CancellationToken.None);
                }
            }

            IsEditing = false;
            await LoadAsync();
        });
    }

    /// <summary>Opens the selected project.</summary>
    [RelayCommand]
    private async Task OpenAsync()
    {
        if (!RequireSelection())
        {
            return;
        }

        await OpenProject(Selected!.Id);
    }

    /// <summary>Toggles the favorite flag.</summary>
    [RelayCommand]
    private async Task FavoriteAsync()
    {
        if (!RequireSelection())
        {
            return;
        }

        var selected = Selected!;
        await RunAsync(async () =>
        {
            await _projects.SetFavoriteAsync(selected.Id, !selected.IsFavorite, CancellationToken.None);
            await LoadAsync();
        });
    }

    /// <summary>Archives or restores the selection.</summary>
    [RelayCommand]
    private async Task ArchiveAsync()
    {
        if (!RequireSelection())
        {
            return;
        }

        var selected = Selected!;
        var archived = selected.IsArchived;
        await RunAsync(async () =>
        {
            await _projects.SetArchivedAsync(selected.Id, !archived, CancellationToken.None);
            await LoadAsync();
        });
    }

    /// <summary>Deletes the selection after confirmation.</summary>
    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (!RequireSelection())
        {
            return;
        }

        var preferences = await _preferences.GetAsync(CancellationToken.None);
        if (preferences.ConfirmBeforeDelete && !await Interaction.ConfirmAsync(Loc.Current.Translate("Project.DeleteConfirm"), true))
        {
            return;
        }

        var id = Selected!.Id;
        await RunAsync(async () =>
        {
            await _projects.DeleteAsync(id, CancellationToken.None);
            await LoadAsync();
        });
    }

    private bool RequireSelection()
    {
        if (Selected is not null)
        {
            return true;
        }

        Error = Loc.Current.Translate("Common.SelectFirst");
        return false;
    }
}
public partial class EnvironmentListViewModel : DesktopViewModel
{
    private readonly EnvironmentService _environments;
    private readonly ProjectService _projects;
    private readonly PreferencesService _preferences;
    private readonly ConfigurationImportService _import;
    private readonly ConfigurationExportService _export;

    /// <summary>Creates the list.</summary>
    public EnvironmentListViewModel(
        EnvironmentService environments,
        ProjectService projects,
        PreferencesService preferences,
        ConfigurationImportService import,
        ConfigurationExportService export,
        IUserInteraction interaction)
        : base(interaction)
    {
        _environments = environments;
        _projects = projects;
        _preferences = preferences;
        _import = import;
        _export = export;
        Icons = IconMap.Keys;
        Colors = ColorMap.Keys;
    }

    /// <summary>Rows.</summary>
    public ObservableCollection<EnvironmentSummary> Items { get; } = [];

    /// <summary>Projects available when creating an environment.</summary>
    public ObservableCollection<ProjectSummary> Projects { get; } = [];

    /// <summary>Icon choices.</summary>
    public IReadOnlyList<string> Icons { get; }

    /// <summary>Color choices.</summary>
    public IReadOnlyList<string> Colors { get; }

    /// <summary>Template choices.</summary>
    public IReadOnlyList<string> Templates { get; } = ["Empty", "Basic", "Complete", "Custom"];

    /// <summary>Whether the list has rows.</summary>
    [ObservableProperty]
    private bool hasItems;

    /// <summary>Selected row.</summary>
    [ObservableProperty]
    private EnvironmentSummary? selected;

    /// <summary>Selected project for creation.</summary>
    [ObservableProperty]
    private ProjectSummary? selectedProject;

    /// <summary>Selected template.</summary>
    [ObservableProperty]
    private string template = "Basic";

    /// <summary>Custom names, one per line.</summary>
    [ObservableProperty]
    private string customNames = string.Empty;

    /// <summary>Editor name.</summary>
    [ObservableProperty]
    private string editName = string.Empty;

    /// <summary>Editor description.</summary>
    [ObservableProperty]
    private string editDescription = string.Empty;

    /// <summary>Editor icon.</summary>
    [ObservableProperty]
    private string editIcon = "code";

    /// <summary>Editor color.</summary>
    [ObservableProperty]
    private string editColor = "green";

    /// <summary>Editor default flag.</summary>
    [ObservableProperty]
    private bool editDefault;

    /// <summary>Name for a single new environment.</summary>
    [ObservableProperty]
    private string newName = string.Empty;

    /// <summary>Filters the loaded rows by name.</summary>
    [ObservableProperty]
    private string search = string.Empty;

    private readonly List<EnvironmentSummary> _all = [];

    /// <summary>Whether at least one project exists.</summary>
    [ObservableProperty]
    private bool hasProjects;

    /// <summary>Opens the environment's project. The shell assigns this.</summary>
    public Func<Guid, Guid, Task> OpenEnvironment { get; set; } = (_, _) => Task.CompletedTask;

    /// <summary>Whether the editor is visible.</summary>
    [ObservableProperty]
    private bool isEditing;

    /// <summary>Reloads environments and projects.</summary>
    [RelayCommand]
    public async Task LoadAsync()
    {
        await RunAsync(async () =>
        {
            var projects = await _projects.ListAsync(false, CancellationToken.None);
            Projects.Clear();
            foreach (var project in projects)
            {
                Projects.Add(project);
            }

            SelectedProject ??= Projects.FirstOrDefault();
            HasProjects = Projects.Count > 0;
            _all.Clear();
            _all.AddRange(await _environments.ListAsync(null, CancellationToken.None));
            ApplyFilter();
        });
    }

    partial void OnSearchChanged(string value) => ApplyFilter();

    partial void OnSelectedProjectChanged(ProjectSummary? value) => ApplyFilter();

    private void ApplyFilter()
    {
        Items.Clear();
        foreach (var row in _all)
        {
            if (SelectedProject is not null && row.ProjectId != SelectedProject.Id)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(Search)
                && !row.Name.Contains(Search, StringComparison.CurrentCultureIgnoreCase)
                && !row.Description.Contains(Search, StringComparison.CurrentCultureIgnoreCase))
            {
                continue;
            }

            Items.Add(row);
        }

        HasItems = Items.Count > 0;
    }

    /// <summary>Creates environments from the selected template.</summary>
    [RelayCommand]
    private async Task CreateAsync()
    {
        if (SelectedProject is null)
        {
            Error = Loc.Current.Translate("Environment.NeedProject");
            return;
        }

        await RunAsync(async () =>
        {
            if (!string.IsNullOrWhiteSpace(NewName))
            {
                await _environments.CreateAsync(SelectedProject.Id, EnvironmentTemplate.Custom, [NewName.Trim()], CancellationToken.None);
                NewName = string.Empty;
            }
            else
            {
                var kind = Enum.Parse<EnvironmentTemplate>(Template);
                var names = CustomNames.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (kind == EnvironmentTemplate.Custom && names.Length == 0)
                {
                    Error = Loc.Current.Translate("Environment.Name.Required");
                    return;
                }

                await _environments.CreateAsync(SelectedProject.Id, kind, names, CancellationToken.None);
            }

            await LoadAsync();
        });
    }

    /// <summary>Opens the selected environment inside its project.</summary>
    [RelayCommand]
    private async Task OpenAsync()
    {
        if (Selected is null)
        {
            Error = Loc.Current.Translate("Environment.SelectFirst");
            return;
        }

        await OpenEnvironment(Selected.ProjectId, Selected.Id);
    }

    /// <summary>Opens the editor for the selection.</summary>
    [RelayCommand]
    private void BeginEdit()
    {
        if (Selected is null)
        {
            Error = Loc.Current.Translate("Environment.SelectFirst");
            return;
        }

        EditName = Selected.Name;
        EditDescription = Selected.Description;
        EditIcon = Selected.IconKey;
        EditColor = Selected.ColorKey;
        EditDefault = Selected.IsDefault;
        IsEditing = true;
    }

    /// <summary>Closes the editor without saving.</summary>
    [RelayCommand]
    private void CancelEdit() => IsEditing = false;

    /// <summary>Saves the editor.</summary>
    [RelayCommand]
    private async Task SaveAsync()
    {
        if (Selected is null)
        {
            Error = Loc.Current.Translate("Environment.SelectFirst");
            return;
        }

        var id = Selected.Id;
        await RunAsync(async () =>
        {
            await _environments.UpdateAsync(id, EditName, EditDescription, EditIcon, EditColor, EditDefault, CancellationToken.None);
            IsEditing = false;
            await LoadAsync();
        });
    }

    /// <summary>Deletes the selection.</summary>
    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (Selected is null)
        {
            Error = Loc.Current.Translate("Environment.SelectFirst");
            return;
        }

        var preferences = await _preferences.GetAsync(CancellationToken.None);
        if (preferences.ConfirmBeforeDelete && !await Interaction.ConfirmAsync(Loc.Current.Translate("Environment.DeleteConfirm"), true))
        {
            return;
        }

        var id = Selected.Id;
        var hasSecrets = Selected.SecretCount > 0;
        var deleteSecrets = false;
        if (hasSecrets)
        {
            deleteSecrets = await Interaction.ConfirmAsync(Loc.Current.Translate("Environment.DeleteSecrets"), true);
            if (!deleteSecrets)
            {
                return;
            }
        }

        await RunAsync(async () =>
        {
            await _environments.DeleteAsync(id, deleteSecrets, CancellationToken.None);
            await LoadAsync();
        });
    }

    /// <summary>Loads a .env file into the selected environment.</summary>
    [RelayCommand]
    private async Task ImportDotEnvAsync()
    {
        if (Selected is null)
        {
            Error = Loc.Current.Translate("Environment.SelectFirst");
            return;
        }

        var text = await Interaction.ReadTextFileAsync("*.env");
        if (text is null)
        {
            return;
        }

        var id = Selected.Id;
        await RunAsync(async () =>
        {
            var paths = Application.ImportExport.DotEnvCodec.Parse(text)
                .Select(entry => JsonPointer.Combine(null, entry.Key))
                .ToArray();
            await _import.ApplyDotEnvAsync(id, text, new ImportApplyRequest(paths, false, false, null), CancellationToken.None);
            await LoadAsync();
        });
    }

    /// <summary>Exports the selected environment as a .env file with real values.</summary>
    [RelayCommand]
    private async Task ExportDotEnvAsync()
    {
        if (Selected is null)
        {
            Error = Loc.Current.Translate("Environment.SelectFirst");
            return;
        }

        if (!await Interaction.ConfirmAsync(Loc.Current.Translate("Export.Warning")))
        {
            return;
        }

        var id = Selected.Id;
        var name = Selected.Name;
        await RunAsync(async () =>
        {
            var content = await _export.ExportDotEnvAsync(id, true, true, CancellationToken.None);
            await Interaction.WriteTextFileAsync(name + ".env", "*.env", content);
        });
    }
}
