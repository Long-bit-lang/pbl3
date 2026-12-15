using System.Globalization;
using System.Windows.Data;

namespace HoSoMat.GUI.Converters;

/// <summary>Họ tên ⇒ 1–2 chữ cái đầu cho avatar (chữ đầu của từ đầu và từ cuối): "Phạm Văn Lộc" ⇒ "PL".</summary>
public sealed class ChuCaiDauConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var tu = (value as string ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tu.Length == 0) return "?";
        string kq = StringInfo.GetNextTextElement(tu[0]);
        if (tu.Length > 1) kq += StringInfo.GetNextTextElement(tu[^1]);
        return kq.ToUpper(culture);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}
