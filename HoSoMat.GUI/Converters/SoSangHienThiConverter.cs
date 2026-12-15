using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace HoSoMat.GUI.Converters;

/// <summary>
/// Số (thường là Count của danh sách) bằng 0 hoặc null ⇒ Collapsed, ngược lại ⇒ Visible.
/// ConverterParameter=Nguoc thì đảo lại (dùng cho dòng "Chưa có dữ liệu").
/// </summary>
public sealed class SoSangHienThiConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool hien = value is IConvertible so && so.ToDouble(CultureInfo.InvariantCulture) != 0;
        if (parameter as string == "Nguoc") hien = !hien;
        return hien ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}
