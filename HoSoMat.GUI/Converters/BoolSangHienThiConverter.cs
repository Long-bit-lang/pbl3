using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace HoSoMat.GUI.Converters;

/// <summary>true ⇒ Visible, ngược lại ⇒ Collapsed.</summary>
public sealed class BoolSangHienThiConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is Visibility.Visible;
}
