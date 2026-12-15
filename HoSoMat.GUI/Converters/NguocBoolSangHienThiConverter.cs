using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace HoSoMat.GUI.Converters;

/// <summary>true ⇒ Collapsed, ngược lại ⇒ Visible.</summary>
public sealed class NguocBoolSangHienThiConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is not Visibility.Visible;
}
