using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using JackLogger.Services;
using JackLoggerClient;

namespace JackLogger.Converters;

/// <summary>
/// Converts a <see cref="LogLevel"/> to a semi-transparent <see cref="SolidColorBrush"/>
/// suitable for tinting a DataGrid row background.
/// </summary>
[ValueConversion(typeof(LogLevel), typeof(SolidColorBrush))]
public sealed class SeverityToColorConverter : IValueConverter
{
    /// <inheritdoc/>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is LogLevel level)
            return LevelColorService.GetRowTintBrush(level);
        return new SolidColorBrush(Colors.Transparent);
    }

    /// <inheritdoc/>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}
