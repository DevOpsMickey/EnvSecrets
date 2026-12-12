using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Lucide.Avalonia;

namespace EnvSecrets.Desktop.Controls;

/// <summary>Shows a catalog icon at a small desktop size.</summary>
public class IconPresenter : ContentControl
{
    /// <summary>Domain icon key.</summary>
    public static readonly StyledProperty<string?> IconKeyProperty =
        AvaloniaProperty.Register<IconPresenter, string?>(nameof(IconKey));

    /// <summary>Domain icon key.</summary>
    public string? IconKey
    {
        get => GetValue(IconKeyProperty);
        set => SetValue(IconKeyProperty, value);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IconKeyProperty)
        {
            Content = new LucideIcon
            {
                Kind = IconMap.ToKind(IconKey),
                Width = 18,
                Height = 18,
                Foreground = Foreground ?? new SolidColorBrush(Color.Parse("#1E293B"))
            };
        }
    }
}

/// <summary>Small color swatch for a catalog key.</summary>
public class ColorSwatch : Border
{
    /// <summary>Domain color key.</summary>
    public static readonly StyledProperty<string?> ColorKeyProperty =
        AvaloniaProperty.Register<ColorSwatch, string?>(nameof(ColorKey));

    /// <summary>Domain color key.</summary>
    public string? ColorKey
    {
        get => GetValue(ColorKeyProperty);
        set => SetValue(ColorKeyProperty, value);
    }

    /// <summary>Creates a 12 by 12 swatch.</summary>
    public ColorSwatch()
    {
        Width = 16;
        Height = 16;
        CornerRadius = new CornerRadius(8);
        BorderThickness = new Thickness(1);
        BorderBrush = Brushes.Gray;
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ColorKeyProperty)
        {
            Background = new SolidColorBrush(Color.Parse(ColorMap.Hex(ColorKey)));
        }
    }
}
