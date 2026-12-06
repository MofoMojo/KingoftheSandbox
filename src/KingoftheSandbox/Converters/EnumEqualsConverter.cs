using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using KingoftheSandbox.Models;

namespace KingoftheSandbox.Converters;

public sealed class EnumEqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null || parameter is null) return false;
        return string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is true && parameter is not null)
        {
            var paramText = parameter.ToString()!;
            if (targetType == typeof(string))
                return paramText;
            return Enum.Parse(targetType, paramText, ignoreCase: true);
        }
        return Binding.DoNothing;
    }
}

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var flag = value is bool b && b;
        if (Invert) flag = !flag;
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class SeverityToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is DiagnosticSeverity severity)
        {
            return severity switch
            {
                DiagnosticSeverity.Error => new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44)),
                DiagnosticSeverity.Warning => new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                _ => new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8))
            };
        }
        return new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class PolicyLiveStateToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is PolicyState state)
        {
            return state switch
            {
                PolicyState.Enabled => new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E)),
                PolicyState.Disabled => new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44)),
                _ => new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B))
            };
        }
        return new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
