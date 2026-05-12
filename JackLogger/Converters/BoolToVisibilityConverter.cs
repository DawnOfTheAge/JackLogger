using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace JackLogger.Converters;

/// <summary>Converts a <see cref="bool"/> to a <see cref="Visibility"/> value.</summary>
[ValueConversion(typeof(bool), typeof(Visibility))]
public sealed class BoolToVisibilityConverter : IValueConverter
{
    /// <summary>When <c>true</c>, returns <see cref="Visibility.Collapsed"/> for <c>true</c> input (inversion).</summary>
    public bool Invert { get; set; }

    /// <inheritdoc/>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool b = value is bool bv && bv;
        if (Invert) b = !b;
        return b ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <inheritdoc/>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Visibility v && v == Visibility.Visible;
}
