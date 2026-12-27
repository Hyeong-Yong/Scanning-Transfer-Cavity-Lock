using System.Globalization;
using Avalonia.Data.Converters;

namespace StclMonitor.ValueConverters;

public class BoolToLockTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? "LOCKED" : "UNLOCKED";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
