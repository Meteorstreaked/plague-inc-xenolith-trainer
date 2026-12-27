using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace PlagueTrainer.Controls;

/// <summary>Visibility for persistent page views: visible only when CurrentPageKey equals ConverterParameter.</summary>
public sealed class PageKeyVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => string.Equals(value as string, parameter as string, StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}
