using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace HoSoMat.GUI.Converters;

/// <summary>Chuỗi null/rỗng ⇒ Collapsed, có nội dung ⇒ Visible. ConverterParameter=Nguoc thì đảo lại.</summary>
public sealed class ChuoiRongSangAnConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool hien = !string.IsNullOrWhiteSpace(value?.ToString());
        if (parameter as string == "Nguoc") hien = !hien;
        return hien ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}
