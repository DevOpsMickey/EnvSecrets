using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace EnvSecrets.Desktop.Controls;

/// <summary>Enter and double-click invoke the bound command. Multiline boxes keep their own Enter.</summary>
public class InputActions
{
    /// <summary>Command run when Enter is pressed.</summary>
    public static readonly AttachedProperty<ICommand?> EnterCommandProperty =
        AvaloniaProperty.RegisterAttached<InputActions, InputElement, ICommand?>("EnterCommand");

    /// <summary>Command run on double-click.</summary>
    public static readonly AttachedProperty<ICommand?> DoubleCommandProperty =
        AvaloniaProperty.RegisterAttached<InputActions, Control, ICommand?>("DoubleCommand");

    static InputActions()
    {
        EnterCommandProperty.Changed.AddClassHandler<InputElement>(OnEnterCommandChanged);
        DoubleCommandProperty.Changed.AddClassHandler<Control>(OnDoubleCommandChanged);
    }

    /// <summary>Gets the Enter command.</summary>
    public static ICommand? GetEnterCommand(InputElement element) => element.GetValue(EnterCommandProperty);

    /// <summary>Sets the Enter command.</summary>
    public static void SetEnterCommand(InputElement element, ICommand? value) => element.SetValue(EnterCommandProperty, value);

    /// <summary>Gets the double-click command.</summary>
    public static ICommand? GetDoubleCommand(Control element) => element.GetValue(DoubleCommandProperty);

    /// <summary>Sets the double-click command.</summary>
    public static void SetDoubleCommand(Control element, ICommand? value) => element.SetValue(DoubleCommandProperty, value);

    private static void OnEnterCommandChanged(InputElement element, AvaloniaPropertyChangedEventArgs args)
    {
        element.RemoveHandler(InputElement.KeyDownEvent, OnEnter);
        if (args.NewValue is ICommand)
        {
            element.AddHandler(InputElement.KeyDownEvent, OnEnter, RoutingStrategies.Tunnel);
        }
    }

    private static void OnDoubleCommandChanged(Control element, AvaloniaPropertyChangedEventArgs args)
    {
        element.RemoveHandler(InputElement.DoubleTappedEvent, OnDouble);
        if (args.NewValue is ICommand)
        {
            element.AddHandler(InputElement.DoubleTappedEvent, OnDouble, RoutingStrategies.Bubble);
        }
    }

    private static void OnEnter(object? sender, KeyEventArgs args)
    {
        if (args.Key != Key.Enter || args.KeyModifiers != KeyModifiers.None || sender is not InputElement element)
        {
            return;
        }

        if (element is TextBox { AcceptsReturn: true })
        {
            return;
        }

        Invoke(element.GetValue(EnterCommandProperty), Parameter(sender));
        args.Handled = true;
    }

    private static void OnDouble(object? sender, TappedEventArgs args)
    {
        if (sender is not Control element)
        {
            return;
        }

        Invoke(element.GetValue(DoubleCommandProperty), Parameter(sender));
    }

    private static object? Parameter(object? sender) =>
        sender is SelectingItemsControl list ? list.SelectedItem : null;

    private static void Invoke(ICommand? command, object? parameter)
    {
        if (command is null || !command.CanExecute(parameter))
        {
            return;
        }

        command.Execute(parameter);
    }
}
