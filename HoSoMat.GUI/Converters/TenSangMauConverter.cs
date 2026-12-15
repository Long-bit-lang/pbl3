using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace HoSoMat.GUI.Converters;

/// <summary>Chuỗi (họ tên) ⇒ màu nền avatar, cùng một tên luôn ra cùng một màu (chữ trên nền dùng màu trắng).</summary>
public sealed class TenSangMauConverter : IValueConverter
{
    private static readonly Brush[] BangMau =
    {
        TaoMau(0x6B, 0x4E, 0x9B), TaoMau(0x2F, 0x6F, 0x8F), TaoMau(0x8C, 0x5A, 0x2B), TaoMau(0x3E, 0x7D, 0x4F),
        TaoMau(0x9B, 0x3D, 0x4E), TaoMau(0x4A, 0x5A, 0x8C), TaoMau(0x7A, 0x6A, 0x2E), TaoMau(0x2E, 0x7C, 0x78),
    };

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        // string.GetHashCode đổi theo mỗi lần chạy nên tự băm (FNV-1a) để màu ổn định.
        uint bam = 2166136261;
        foreach (char c in value as string ?? "")
            bam = unchecked((bam ^ c) * 16777619);
        return BangMau[bam % (uint)BangMau.Length];
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;

    private static Brush TaoMau(byte r, byte g, byte b)
    {
        var co = new SolidColorBrush(Color.FromRgb(r, g, b));
        co.Freeze();
        return co;
    }
}
