using Avalonia;
using Avalonia.Styling;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnvSecrets.Application.Abstractions;
using EnvSecrets.Application.Features;
using EnvSecrets.Desktop.Localization;
using EnvSecrets.Desktop.Services;
using EnvSecrets.Domain.Entities;
using EnvSecrets.Domain.Enums;

namespace EnvSecrets.Desktop.ViewModels;

/// <summary>Base view model with busy and error state.</summary>
public abstract partial class DesktopViewModel : ViewModelBase
{
    /// <summary>Creates the view model.</summary>
    protected DesktopViewModel(IUserInteraction interaction)
    {
        Interaction = interaction;
    }

    /// <summary>Dialog and status service.</summary>
    protected IUserInteraction Interaction { get; }

    /// <summary>Current error text.</summary>
    [ObservableProperty]
    private string? error;

    /// <summary>Whether a command is running.</summary>
    [ObservableProperty]
    private bool isBusy;

    /// <summary>Runs an action and surfaces failures as translated text.</summary>
    protected async Task RunAsync(Func<Task> action)
    {
        IsBusy = true;
        Error = null;
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            Error = Interaction.Describe(exception);
        }
        finally
        {
            IsBusy = false;
        }
    }
}

/// <summary>Applies theme, accent, font size, and language.</summary>
public static class Appearance
{
    /// <summary>Applies persisted preferences to the current application.</summary>
    public static void Apply(UserPreferences preferences, LocalizationService localization)
    {
        var app = Avalonia.Application.Current;
        if (app is null)
        {
            return;
        }

        app.RequestedThemeVariant = preferences.Theme switch
        {
            ThemeMode.Light => ThemeVariant.Light,
            ThemeMode.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
        localization.SetLanguage(preferences.Language == AppLanguage.EnUs ? "en-US" : "es-MX");
        app.Resources["AppFontSize"] = preferences.FontSize switch
        {
            FontSizeOption.Small => 12d,
            FontSizeOption.Large => 15d,
            _ => 13d
        };
        app.Resources["PagePadding"] = preferences.UiDensity == UiDensity.Compact ? new Thickness(12) : new Thickness(20);
        app.Resources["AccentBrush"] = new SolidColorBrush(Color.Parse(Controls.ColorMap.Hex(preferences.AccentColor)));
    }
}

/// <summary>Copies text and clears the clipboard later when preferences say so.</summary>
public sealed class ClipboardGuard
{
    private readonly IUserInteraction _interaction;
    private DispatcherTimer? _timer;

    /// <summary>Creates the guard.</summary>
    public ClipboardGuard(IUserInteraction interaction)
    {
        _interaction = interaction;
    }

    /// <summary>Copies text and schedules a clear when enabled.</summary>
    public Task CopyAsync(string? value, UserPreferences preferences) => WriteAsync(value, preferences.ClearClipboardAfterCopy ? preferences.ClipboardClearDelaySeconds : 0);

    /// <summary>Copies text and leaves it on the clipboard. Used for the one-time recovery key.</summary>
    public Task KeepAsync(string? value) => WriteAsync(value, 0);

    private async Task WriteAsync(string? value, int clearAfterSeconds)
    {
        if (_interaction.Owner is null || value is null)
        {
            return;
        }

        var clipboard = TopLevel.GetTopLevel(_interaction.Owner)?.Clipboard;
        if (clipboard is null)
        {
            return;
        }

        await clipboard.SetTextAsync(value);
        _timer?.Stop();
        _interaction.Notify(Loc.Current.Translate("Status.Copied"));
        if (clearAfterSeconds <= 0)
        {
            return;
        }

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(clearAfterSeconds) };
        _timer.Tick += async (_, _) =>
        {
            _timer?.Stop();
            await clipboard.SetTextAsync(string.Empty);
        };
        _timer.Start();
    }
}
