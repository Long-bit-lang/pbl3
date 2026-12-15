using System.Globalization;
using HoSoMat.DTO;

namespace HoSoMat.Web;

/// <summary>Chuyển dữ liệu sang chữ hiển thị, dùng chung cho các trang.</summary>
public static class HienThi
{
    /// <summary>Điểm chưa có (lượt chưa kết luận...).</summary>
    public const string KhongCo = "—";

    private static readonly CultureInfo TiengViet = CultureInfo.GetCultureInfo("vi-VN");

    private static readonly Dictionary<string, string> TenCuaMa = new()
    {
        [VaiTroTen.NguoiChoi] = "Người chơi",
        [VaiTroTen.BienKich] = "Biên kịch",
        [VaiTroTen.QuanTri] = "Quản trị viên",
        [TrangThaiVuAn.Nhap] = "Bản nháp",
        [TrangThaiVuAn.XuatBan] = "Đã xuất bản",
        [TrangThaiVuAn.An] = "Đã ẩn",
        [TrangThaiLuotChoi.DangChoi] = "Đang điều tra",
        [TrangThaiLuotChoi.Thang] = "Phá án thành công",
        [TrangThaiLuotChoi.Thua] = "Phá án thất bại",
        [TrangThaiLuotChoi.Bo] = "Đã bỏ cuộc",
        [TrangThaiCuaNguoiChoi.ChuaChoi] = "Chưa chơi",
        [TrangThaiCuaNguoiChoi.DaPha] = "Đã phá án",
        [TrangThaiCuaNguoiChoi.ThatBai] = "Thất bại",
        [TrangThaiBanNhap.ChoDuyet] = "Chờ duyệt",
        [TrangThaiBanNhap.DaDuyet] = "Đã duyệt",
        [TrangThaiBanNhap.TuChoi] = "Từ chối",
        [LoaiManhMoi.VatChung] = "Vật chứng",
        [LoaiManhMoi.LoiKhai] = "Lời khai",
        [LoaiManhMoi.TaiLieu] = "Tài liệu",
        [NguonThuManhMoi.KhamPha] = "Khám phá hiện trường",
        [NguonThuManhMoi.ThamVan] = "Thẩm vấn",
        [NguonThuManhMoi.GoiY] = "Gợi ý",
        [LoaiAgent.NPC] = "Nghi phạm",
        [LoaiAgent.TroLy] = "Trợ lý",
        [LoaiAgent.ThamPhan] = "Thẩm phán",
    };

    // Màu nền ảnh đại diện, giống bản desktop.
    private static readonly string[] BangMau =
        ["#6B4E9B", "#2F6F8F", "#8C5A2B", "#3E7D4F", "#9B3D4E", "#4A5A8C", "#7A6A2E", "#2E7C78"];

    /// <summary>Mã trạng thái, vai trò, loại manh mối... sang tiếng Việt; mã lạ giữ nguyên, null thành "".</summary>
    public static string Chu(string? ma) => ma is null ? "" : TenCuaMa.GetValueOrDefault(ma, ma);

    /// <summary>Độ khó 1–5 thành sao: "★★★☆☆".</summary>
    public static string Sao(int doKho)
    {
        var soSao = Math.Clamp(doKho, 0, 5);
        return new string('★', soSao) + new string('☆', 5 - soSao);
    }

    /// <summary>Chữ cái đầu của từ đầu và từ cuối ("Phạm Văn Lộc" → "PL"), "?" khi trống.</summary>
    public static string ChuCaiDau(string? hoTen)
    {
        var tu = (hoTen ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tu.Length == 0)
            return "?";
        var chu = StringInfo.GetNextTextElement(tu[0]);
        if (tu.Length > 1)
            chu += StringInfo.GetNextTextElement(tu[^1]);
        return chu.ToUpper(TiengViet);
    }

    /// <summary>Màu cố định theo họ tên (băm FNV-1a; string.GetHashCode đổi theo mỗi lần chạy).</summary>
    public static string MauTheoTen(string? hoTen)
    {
        uint bam = 2166136261;
        foreach (var c in hoTen ?? "")
            bam = unchecked((bam ^ c) * 16777619);
        return BangMau[bam % (uint)BangMau.Length];
    }

    /// <summary>"Quản gia · 52 tuổi" (bỏ phần trống).</summary>
    public static string MoTaNgan(NhanVatCongKhaiDTO nhanVat)
        => string.Join(" · ", new[] { nhanVat.NgheNghiep, nhanVat.Tuoi is int tuoi ? $"{tuoi} tuổi" : null }
            .Where(s => !string.IsNullOrWhiteSpace(s)));

    /// <summary>Thời gian điều tra "giờ:phút:giây", giờ không quay vòng sau 24.</summary>
    public static string DongHo(TimeSpan thoiGian)
    {
        if (thoiGian < TimeSpan.Zero)
            thoiGian = TimeSpan.Zero;
        return $"{(int)thoiGian.TotalHours:00}:{thoiGian.Minutes:00}:{thoiGian.Seconds:00}";
    }
}
