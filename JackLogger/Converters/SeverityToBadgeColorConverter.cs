using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using JackLogger.Services;
using JackLoggerClient;

namespace JackLogger.Converters;

/// <summary>
/// Converts a <see cref="LogLevel"/> to a solid <see cref="SolidColorBrush"/> representing
/// the configured badge background color for that severity level.
/// </summary>
[ValueConversion(typeof(LogLevel), typeof(SolidColorBrush))]
public sealed class SeverityToBadgeColorConverter : IValueConverter
{
    /// <inheritdoc/>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is LogLevel level)
            return LevelColorService.GetBrush(level);
        return new SolidColorBrush(Colors.Gray);
    }

    /// <inheritdoc/>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}
