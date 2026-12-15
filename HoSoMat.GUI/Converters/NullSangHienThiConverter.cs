using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace HoSoMat.GUI.Converters;

/// <summary>null ⇒ Collapsed, khác null ⇒ Visible. ConverterParameter=Nguoc thì đảo lại.</summary>
public sealed class NullSangHienThiConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool hien = value is not null;
        if (parameter as string == "Nguoc") hien = !hien;
        return hien ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}
