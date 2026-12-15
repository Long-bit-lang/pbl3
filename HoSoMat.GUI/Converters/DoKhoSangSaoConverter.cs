using System.Globalization;
using System.Windows.Data;

namespace HoSoMat.GUI.Converters;

/// <summary>Độ khó 1–5 ⇒ chuỗi sao, ví dụ 3 ⇒ "★★★☆☆".</summary>
public sealed class DoKhoSangSaoConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not IConvertible so) return "";
        int doKho = Math.Clamp(so.ToInt32(CultureInfo.InvariantCulture), 0, 5);
        return new string('★', doKho) + new string('☆', 5 - doKho);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}
