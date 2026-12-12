using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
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
        AddHandler(KeyDownEvent, (_, _) => Register(), handledEventsToo: true);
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

    private void RestoreFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }
}
