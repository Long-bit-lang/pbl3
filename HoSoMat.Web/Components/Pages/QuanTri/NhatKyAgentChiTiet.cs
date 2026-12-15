using System.Text.Encodings.Web;
using System.Text.Json;
using HoSoMat.DTO;

namespace HoSoMat.Web.Components.Pages.QuanTri;

/// <summary>
/// Dòng nhật ký agent đang chọn, định dạng sẵn một lần khi chọn (không tính lại mỗi lần vẽ). Đầu vào và kết quả là chữ
/// người chơi gõ và chữ mô hình sinh: trang chỉ hiện chúng dưới dạng chữ.
/// </summary>
public sealed record NhatKyAgentChiTiet(AgentLogDTO Dong, string TomTat, string DauVao, string KetQua)
{
    /// <summary>Cột "Công cụ / mô hình" của dòng gọi mô hình (TenTool null).</summary>
    public const string GoiMoHinh = "gọi mô hình";

    private static readonly JsonSerializerOptions TuyChonJson = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // giữ nguyên tiếng Việt, không thành \uXXXX
    };

    public static NhatKyAgentChiTiet Tu(AgentLogDTO dong) => new(dong,
        $"{dong.ThoiDiem:dd/MM/yyyy HH:mm:ss} · {dong.TenDangNhap} · {HienThi.Chu(dong.LoaiAgent)} · "
        + $"{dong.TenTool ?? GoiMoHinh} · {dong.Model}"
        + (dong.MaLuotChoi is int ma ? $" · lượt chơi #{ma}" : ""),
        DinhDang(dong.DauVao),
        DinhDang(dong.KetQua));

    /// <summary>Trống thì "(trống)"; JSON hợp lệ thì thụt lề cho dễ đọc; còn lại giữ nguyên.</summary>
    public static string DinhDang(string? noiDung)
    {
        if (string.IsNullOrWhiteSpace(noiDung))
            return "(trống)";
        try
        {
            using var tai = JsonDocument.Parse(noiDung);
            return JsonSerializer.Serialize(tai.RootElement, TuyChonJson);
        }
        catch (JsonException)
        {
            return noiDung;
        }
    }
}
