using System.Globalization;
using System.Windows.Data;

namespace HoSoMat.GUI.Converters;

/// <summary>Đảo giá trị bool (vd IsEnabled="{Binding DangBan, Converter={StaticResource NguocBool}}").</summary>
public sealed class NguocBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is not true;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is not true;
}
