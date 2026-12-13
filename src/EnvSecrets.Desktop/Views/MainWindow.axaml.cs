using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using EnvSecrets.Desktop.Localization;
using EnvSecrets.Desktop.ViewModels;

namespace EnvSecrets.Desktop.Views;

/// <summary>Main window. Owns idle lock, activity tracking, and the notification icon.</summary>
public partial class MainWindow : Window
{
    private readonly DispatcherTimer _idle = new() { Interval = TimeSpan.FromSeconds(15) };
    private TrayIcon? _tray;
    private bool _allowClose;

    /// <summary>Creates the window.</summary>
    public MainWindow()
    {
        InitializeComponent();
        _idle.Tick += async (_, _) =>
        {
            if (DataContext is MainWindowViewModel model)
            {
                await model.CheckAutoLockAsync();
            }
        };
        _idle.Start();
        AddHandler(PointerPressedEvent, (_, _) => Register(), handledEventsToo: true);
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
        Opened += (_, _) => EnsureTray();
        DataContextChanged += (_, _) => WatchVaultSize();
    }

    private MainWindowViewModel? _sizedModel;

    private void WatchVaultSize()
    {
        if (_sizedModel is not null)
        {
            _sizedModel.PropertyChanged -= OnVaultStateChanged;
        }

        _sizedModel = DataContext as MainWindowViewModel;
        if (_sizedModel is not null)
        {
            _sizedModel.PropertyChanged += OnVaultStateChanged;
            ApplyVaultSize(_sizedModel.IsUnlocked);
        }
    }

    private void OnVaultStateChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if ((e.PropertyName is nameof(MainWindowViewModel.IsUnlocked) or null) && sender is MainWindowViewModel model)
        {
            ApplyVaultSize(model.IsUnlocked);
        }
    }

    private void ApplyVaultSize(bool unlocked)
    {
        if (unlocked)
        {
            MinWidth = 860;
            MinHeight = 560;
            if (Width < 700)
            {
                Width = 1000;
                Height = 640;
            }

            return;
        }

        MinWidth = 400;
        MinHeight = 520;
        Width = 440;
        Height = 600;
    }

    /// <inheritdoc />
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!_allowClose && DataContext is MainWindowViewModel model && model.ShouldMinimizeToTray)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        _idle.Stop();
        _tray?.Dispose();
        base.OnClosing(e);
    }

    private void Register()
    {
        if (DataContext is MainWindowViewModel model)
        {
            model.RegisterActivity();
        }
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        Register();
        if (DataContext is not MainWindowViewModel model)
        {
            return;
        }

        if (model.IsUnlocked && HandleShortcut(model, e))
        {
            return;
        }

        if (e.Key != Key.Enter || e.KeyModifiers != KeyModifiers.None || model.IsUnlocked)
        {
            return;
        }

        if (e.Source is TextBox { AcceptsReturn: true })
        {
            return;
        }

        e.Handled = true;
        if (!string.IsNullOrEmpty(model.RecoveryKey))
        {
            _ = model.AcknowledgeRecoveryCommand.ExecuteAsync(null);
        }
        else if (model.IsCreatingVault)
        {
            _ = model.CreateVaultCommand.ExecuteAsync(null);
        }
        else
        {
            _ = model.UnlockCommand.ExecuteAsync(null);
        }
    }

    private void EnsureTray()
    {
        if (_tray is not null)
        {
            return;
        }

        var menu = new NativeMenu();
        var show = new NativeMenuItem(Loc.Current.Translate("App.Title"));
        show.Click += (_, _) => RestoreFromTray();
        var exit = new NativeMenuItem(Loc.Current.Translate("Common.Exit"));
        exit.Click += (_, _) =>
        {
            _allowClose = true;
            Close();
        };
        menu.Add(show);
        menu.Add(exit);
        _tray = new TrayIcon
        {
            Icon = Icon,
            ToolTipText = "EnvSecrets",
            Menu = menu,
            IsVisible = true
        };
        _tray.Clicked += (_, _) => RestoreFromTray();
    }

    private bool HandleShortcut(MainWindowViewModel model, KeyEventArgs e)
    {
        var typing = e.Source is TextBox;
        if (e.Key == Key.Escape && !typing)
        {
            CancelCurrentEditor(model);
            e.Handled = true;
            return true;
        }

        if (e.KeyModifiers != KeyModifiers.Control)
        {
            if (e.Key == Key.Delete && !typing)
            {
                DeleteCurrent(model);
                e.Handled = true;
                return true;
            }

            return false;
        }

        switch (e.Key)
        {
            case Key.F:
                FocusSearch();
                e.Handled = true;
                return true;
            case Key.N when !typing:
                CreateCurrent(model);
                e.Handled = true;
                return true;
            case Key.S:
                SaveCurrent(model);
                e.Handled = true;
                return true;
            default:
                return false;
        }
    }

    private void FocusSearch()
    {
        var box = this.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(item => item.IsEffectivelyVisible && Equals(item.Tag, "search"));
        box?.Focus();
    }

    private static ProjectListViewModel? CurrentProjects(MainWindowViewModel model) => model.Section switch
    {
        "Projects" => model.Projects,
        "Favorites" => model.Favorites,
        "Recent" => model.Recent,
        _ => null
    };

    private static void CreateCurrent(MainWindowViewModel model)
    {
        if (model.Section == "Projects")
        {
            model.Projects.BeginCreateCommand.Execute(null);
        }
    }

    private static void SaveCurrent(MainWindowViewModel model)
    {
        var projects = CurrentProjects(model);
        if (projects?.IsEditing == true)
        {
            projects.SaveCommand.Execute(null);
            return;
        }

        if (model.Section == "Environments" && model.Environments.IsEditing)
        {
            model.Environments.SaveCommand.Execute(null);
            return;
        }

        if (model.Section == "Settings")
        {
            model.SaveSettingsCommand.Execute(null);
        }
    }

    private static void CancelCurrentEditor(MainWindowViewModel model)
    {
        var projects = CurrentProjects(model);
        if (projects?.IsEditing == true)
        {
            projects.CancelEditCommand.Execute(null);
            return;
        }

        if (model.Section == "Environments" && model.Environments.IsEditing)
        {
            model.Environments.CancelEditCommand.Execute(null);
        }
    }

    private static void DeleteCurrent(MainWindowViewModel model)
    {
        var projects = CurrentProjects(model);
        if (projects is not null)
        {
            projects.DeleteCommand.Execute(null);
            return;
        }

        if (model.Section == "Environments")
        {
            model.Environments.DeleteCommand.Execute(null);
            return;
        }

        if (model.Section == "Workspace")
        {
            model.Workspace.DeleteSecretCommand.Execute(null);
        }
    }

    private void OnRowPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not ListBox list || !e.GetCurrentPoint(list).Properties.IsRightButtonPressed)
        {
            return;
        }

        if ((e.Source as Control)?.FindAncestorOfType<ListBoxItem>() is { DataContext: not null } item)
        {
            list.SelectedItem = item.DataContext;
        }
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }
}
