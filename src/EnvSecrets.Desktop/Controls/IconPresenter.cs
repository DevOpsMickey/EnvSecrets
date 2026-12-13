using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Lucide.Avalonia;

namespace EnvSecrets.Desktop.Controls;

/// <summary>
/// Theme-aware catalog icon. The glyph follows the light or dark theme and keeps padding so the stroke is not clipped.
/// Project color is shown separately with <see cref="ColorSwatch"/>.
/// </summary>
public class IconPresenter : Border
{
    /// <summary>Domain icon key.</summary>
    public static readonly StyledProperty<string?> IconKeyProperty =
        AvaloniaProperty.Register<IconPresenter, string?>(nameof(IconKey));

    /// <summary>Kept so existing bindings compile. The glyph no longer paints a saturated tile.</summary>
    public static readonly StyledProperty<string?> ColorKeyProperty =
        AvaloniaProperty.Register<IconPresenter, string?>(nameof(ColorKey));

    private readonly LucideIcon _icon;

    /// <summary>Creates a 20 by 20 icon.</summary>
    public IconPresenter()
    {
        Width = 20;
        Height = 20;
        MinWidth = 20;
        MinHeight = 20;
        Background = Brushes.Transparent;
        BorderThickness = new Thickness(0);
        ClipToBounds = false;
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Center;
        Child = _icon = new LucideIcon
        {
            Width = 18,
            Height = 18,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        ActualThemeVariantChanged += (_, _) => Paint();
    }

    /// <summary>Domain icon key.</summary>
    public string? IconKey
    {
        get => GetValue(IconKeyProperty);
        set => SetValue(IconKeyProperty, value);
    }

    /// <summary>Unused color key retained for existing bindings.</summary>
    public string? ColorKey
    {
        get => GetValue(ColorKeyProperty);
        set => SetValue(ColorKeyProperty, value);
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Paint();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IconKeyProperty)
        {
            Paint();
        }
    }

    private void Paint()
    {
        _icon.Kind = IconMap.ToKind(IconKey);
        _icon.Foreground = TryGetResource("IconBrush", ActualThemeVariant, out var resource) && resource is IBrush brush
            ? brush
            : new SolidColorBrush(Color.Parse("#1E293B"));
    }
}

/// <summary>Small color swatch for a catalog key.</summary>
public class ColorSwatch : Border
{
    /// <summary>Domain color key.</summary>
    public static readonly StyledProperty<string?> ColorKeyProperty =
        AvaloniaProperty.Register<ColorSwatch, string?>(nameof(ColorKey));

    /// <summary>Creates a 16 by 16 swatch.</summary>
    public ColorSwatch()
    {
        Width = 16;
        Height = 16;
        MinWidth = 16;
        MinHeight = 16;
        CornerRadius = new CornerRadius(8);
        BorderThickness = new Thickness(1);
        BorderBrush = Brushes.Gray;
    }

    /// <summary>Domain color key.</summary>
    public string? ColorKey
    {
        get => GetValue(ColorKeyProperty);
        set => SetValue(ColorKeyProperty, value);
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
