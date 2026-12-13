using Avalonia.Controls;
using Avalonia.Platform.Storage;
using EnvSecrets.Application.Exceptions;
using EnvSecrets.Desktop.Localization;
using EnvSecrets.Domain.Exceptions;

namespace EnvSecrets.Desktop.Services;

/// <summary>Desktop dialogs, file pickers, and the status line.</summary>
public interface IUserInteraction
{
    /// <summary>Owner window used by dialogs.</summary>
    Window? Owner { get; set; }

    /// <summary>Asks the user to confirm. Destructive prompts use the delete label.</summary>
    Task<bool> ConfirmAsync(string message, bool destructive = false);

    /// <summary>Shows a message.</summary>
    Task AlertAsync(string message);

    /// <summary>Reads a text file chosen by the user.</summary>
    Task<string?> ReadTextFileAsync(string pattern);

    /// <summary>Writes text to a file chosen by the user.</summary>
    Task<bool> WriteTextFileAsync(string suggestedName, string pattern, string content);

    /// <summary>Shows a non-blocking status message.</summary>
    void Notify(string message);

    /// <summary>Raised when a status message should appear.</summary>
    event Action<string>? Notified;

    /// <summary>Translates a known failure.</summary>
    string Describe(Exception exception);
}

/// <summary>Avalonia implementation of <see cref="IUserInteraction"/>.</summary>
public sealed class UserInteraction : IUserInteraction
{
    private readonly LocalizationService _localization;

    /// <summary>Creates the service.</summary>
    public UserInteraction(LocalizationService localization)
    {
        _localization = localization;
    }

    /// <inheritdoc />
    public Window? Owner { get; set; }

    /// <inheritdoc />
    public event Action<string>? Notified;

    /// <inheritdoc />
    public async Task<bool> ConfirmAsync(string message, bool destructive = false)
    {
        if (Owner is null)
        {
            return false;
        }

        var accepted = false;
        var window = CreateWindow(_localization.Translate("Common.ConfirmTitle"), message);
        var yes = new Button
        {
            Content = _localization.Translate(destructive ? "Common.Delete" : "Common.Accept"),
            MinWidth = 88,
            IsDefault = true
        };
        var no = new Button { Content = _localization.Translate("Common.Cancel"), MinWidth = 88, IsCancel = true, Margin = new Avalonia.Thickness(8, 0, 0, 0) };
        yes.Click += (_, _) =>
        {
            accepted = true;
            window.Close();
        };
        no.Click += (_, _) => window.Close();
        window.Opened += (_, _) => yes.Focus();
        ((StackPanel)window.Content!).Children.Add(Buttons(yes, no));
        await window.ShowDialog(Owner);
        return accepted;
    }

    /// <inheritdoc />
    public async Task AlertAsync(string message)
    {
        if (Owner is null)
        {
            return;
        }

        var window = CreateWindow(_localization.Translate("App.Title"), message);
        var close = new Button { Content = _localization.Translate("Common.Close"), MinWidth = 88, IsDefault = true };
        close.Click += (_, _) => window.Close();
        ((StackPanel)window.Content!).Children.Add(Buttons(close));
        await window.ShowDialog(Owner);
    }

    /// <inheritdoc />
    public async Task<string?> ReadTextFileAsync(string pattern)
    {
        if (Owner is null)
        {
            return null;
        }

        var files = await Owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(pattern) { Patterns = [pattern] }]
        });
        var file = files.FirstOrDefault();
        if (file is null)
        {
            return null;
        }

        await using var stream = await file.OpenReadAsync();
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync();
    }

    /// <inheritdoc />
    public async Task<bool> WriteTextFileAsync(string suggestedName, string pattern, string content)
    {
        if (Owner is null)
        {
            return false;
        }

        var file = await Owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = suggestedName,
            FileTypeChoices = [new FilePickerFileType(pattern) { Patterns = [pattern] }]
        });
        if (file is null)
        {
            return false;
        }

        await using var stream = await file.OpenWriteAsync();
        stream.SetLength(0);
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(content);
        return true;
    }

    /// <inheritdoc />
    public void Notify(string message) => Notified?.Invoke(message);

    /// <inheritdoc />
    public string Describe(Exception exception)
    {
        var code = exception switch
        {
            AppException app => app.Code,
            DomainException domain => domain.Code,
            _ => "Error.Unexpected"
        };
        var text = _localization.Translate(code);
        return text == code ? _localization.Translate("Error.Unexpected") : text;
    }

    private Window CreateWindow(string title, string message)
    {
        return new Window
        {
            Title = title,
            Width = 460,
            SizeToContent = SizeToContent.Height,
            MinHeight = 160,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            Padding = new Avalonia.Thickness(16),
            Content = new StackPanel
            {
                Spacing = 16,
                Children =
                {
                    new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap }
                }
            }
        };
    }

    private static StackPanel Buttons(params Button[] buttons)
    {
        var panel = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Spacing = 8
        };
        foreach (var button in buttons)
        {
            panel.Children.Add(button);
        }

        return panel;
    }
}
