using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.MarkupExtensions;

namespace EnvSecrets.Desktop.Localization;

/// <summary>Binds a stable resource key and refreshes when the language changes.</summary>
public sealed class TrExtension : MarkupExtension
{
    /// <summary>Creates the extension.</summary>
    public TrExtension()
    {
    }

    /// <summary>Creates the extension for a key.</summary>
    public TrExtension(string key) => Key = key;

    /// <summary>Resource key.</summary>
    public string Key { get; set; } = string.Empty;

    /// <inheritdoc />
    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new ReflectionBindingExtension("[" + Key + "]")
        {
            Source = Loc.Current,
            Mode = BindingMode.OneWay
        };
        return binding.ProvideValue(serviceProvider);
    }
}

/// <summary>True when the bound text equals the converter parameter.</summary>
public sealed class EqConverter : IValueConverter
{
    /// <summary>Shared instance.</summary>
    public static readonly EqConverter Instance = new();

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => string.Equals(value?.ToString(), parameter?.ToString(), StringComparison.Ordinal);

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => BindingOperations.DoNothing;
}

/// <summary>True when the bound value has text.</summary>
public sealed class NotEmptyConverter : IValueConverter
{
    /// <summary>Shared instance.</summary>
    public static readonly NotEmptyConverter Instance = new();

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => !string.IsNullOrEmpty(value?.ToString());

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => BindingOperations.DoNothing;
}

/// <summary>Translates a stored key with a fixed prefix, such as Color.blue.</summary>
public sealed class KeyLabelConverter : IValueConverter
{
    /// <summary>Resource prefix, including the trailing dot.</summary>
    public string Prefix { get; set; } = string.Empty;

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Loc.Current.Translate(Prefix + value);

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => BindingOperations.DoNothing;
}

/// <summary>True when the bound value is null or empty.</summary>
public sealed class EmptyConverter : IValueConverter
{
    /// <summary>Shared instance.</summary>
    public static readonly EmptyConverter Instance = new();

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => string.IsNullOrEmpty(value?.ToString());

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => BindingOperations.DoNothing;
}
