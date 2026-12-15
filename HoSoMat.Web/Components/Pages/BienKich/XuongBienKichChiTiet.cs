using System.Globalization;
using System.Text.Json;
using HoSoMat.DTO;

namespace HoSoMat.Web.Components.Pages.BienKich;

// Mô hình hiển thị (chỉ đọc) của một bản nháp ở Xưởng biên kịch: nội dung JSON được đọc ra và đổi các ma_tam thành tên.
// Chuyển từ bản desktop (XuongBienKichChiTiet của HoSoMat.GUI); tính một lần mỗi khi chọn bản nháp, không tính lúc vẽ.

public sealed record XuongBienKichDong(string Nhan, string NoiDung, string GhiChu);

public sealed record XuongBienKichNhanVat(
    string HoTen, string GioiThieu, string VaiTro, string TinhCach, string CachNoiChuyen,
    List<XuongBienKichDong> BiMats, List<XuongBienKichDong> KyUcs);

public sealed record XuongBienKichMuc(string Ten, string MoTa, string ThongTin);

/// <summary>Một bản nháp đang xem: thông tin chung, nội dung có cấu trúc và kết quả kiểm tra.</summary>
public sealed class XuongBienKichChiTiet
{
    private XuongBienKichChiTiet(BanNhapVuAnDTO banNhap) => BanNhap = banNhap;

    public BanNhapVuAnDTO BanNhap { get; }

    public string TenVuAn => TenHoacMacDinh(BanNhap.TenVuAn);
    public bool ChoDuyet => BanNhap.TrangThai == TrangThaiBanNhap.ChoDuyet;
    public bool ChiDoc => !ChoDuyet;
    public int SoLoi => BanNhap.KiemTra.Loi.Count;
    public int SoCanhBao => BanNhap.KiemTra.CanhBao.Count;
    public string NhanTabKiemTra => $"Kiểm tra ({SoLoi} lỗi, {SoCanhBao} cảnh báo)";

    public string TomTat { get; private set; } = "";
    public string BoiCanh { get; private set; } = "";
    public string DongCo { get; private set; } = "";
    public int DoKho { get; private set; }
    public string HungThu { get; private set; } = "(chưa có)";
    public string NanNhan { get; private set; } = "(chưa có)";
    public string YeuCau { get; private set; } = "";

    /// <summary>Khác null khi JSON không đọc được.</summary>
    public string? LoiDocJson { get; private set; }

    public List<XuongBienKichNhanVat> NhanVats { get; } = new();
    public List<XuongBienKichMuc> DiaDiems { get; } = new();
    public List<XuongBienKichMuc> ManhMois { get; } = new();
    public List<XuongBienKichDong> SuKiens { get; } = new();

    /// <summary>Tên vụ án đọc từ JSON; trống (chưa đặt hoặc JSON hỏng) thì "(Chưa đặt tên)", dùng chung với danh sách.</summary>
    public static string TenHoacMacDinh(string? ten) => string.IsNullOrWhiteSpace(ten) ? "(Chưa đặt tên)" : ten;

    /// <summary>Đọc lại yêu cầu đã gửi cho agent; null nếu chuỗi lưu bị hỏng.</summary>
    public static YeuCauSinhVuAnDTO? DocYeuCau(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try
        {
            return JsonSerializer.Deserialize<YeuCauSinhVuAnDTO>(json, JsonVuAnNhap.TuyChon);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static XuongBienKichChiTiet Tu(BanNhapVuAnDTO banNhap)
    {
        var ct = new XuongBienKichChiTiet(banNhap);
        if (DocYeuCau(banNhap.YeuCauDauVao) is { } yc)
        {
            ct.YeuCau = $"Bối cảnh: {yc.BoiCanh}\nThời đại: {yc.ThoiDai}  •  {yc.SoNghiPham} nghi phạm  •  độ khó {yc.DoKho}"
                        + (string.IsNullOrWhiteSpace(yc.GhiChuThem) ? "" : $"\nGhi chú: {yc.GhiChuThem}");
        }

        if (!JsonVuAnNhap.ThuDoc(banNhap.NoiDungJson, out var vuAn, out var loi) || vuAn is null)
        {
            ct.LoiDocJson = loi;
            return ct;
        }
        ct.Doc(vuAn);
        return ct;
    }

    // JSON do mô hình sinh hoặc sửa tay: mọi danh sách, phần tử, chuỗi đều có thể là null.
    private static IEnumerable<T> An<T>(List<T>? ds) where T : class => (ds ?? new()).Where(x => x is not null);

    private static string Gop(params string?[] phan) => string.Join("  •  ", phan.Where(p => !string.IsNullOrWhiteSpace(p)));

    private static Dictionary<string, string> BangTen<T>(IEnumerable<T> ds, Func<T, string?> ma, Func<T, string?> ten)
    {
        var bang = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var x in ds)
            bang[(ma(x) ?? "").Trim()] = ten(x) ?? "";
        return bang;
    }

    /// <summary>ma_tam → tên; rỗng → ""; không tìm thấy thì giữ mã để biên kịch biết chỗ cần sửa.</summary>
    private static string Ten(Dictionary<string, string> bang, string? ma)
    {
        var m = (ma ?? "").Trim();
        if (m.Length == 0)
            return "";
        return bang.TryGetValue(m, out var ten) && ten.Length > 0 ? ten : $"{m} (không tồn tại)";
    }

    private void Doc(VuAnNhapDTO vuAn)
    {
        TomTat = vuAn.TomTat ?? "";
        BoiCanh = vuAn.BoiCanh ?? "";
        DongCo = vuAn.DongCo ?? "";
        DoKho = vuAn.DoKho;

        var nhanVat = BangTen(An(vuAn.NhanVat), n => n.MaTam, n => n.HoTen);
        var diaDiem = BangTen(An(vuAn.DiaDiem), d => d.MaTam, d => d.TenDiaDiem);
        var manhMoi = BangTen(An(vuAn.ManhMoi), m => m.MaTam, m => m.TenManhMoi);

        string CanManhMoi(string nhan, string? ma) => Ten(manhMoi, ma) is { Length: > 0 } t ? $"{nhan}: {t}" : "";

        var hungThu = string.Join(", ", An(vuAn.NhanVat).Where(n => n.LaHungThu).Select(n => n.HoTen));
        var nanNhan = string.Join(", ", An(vuAn.NhanVat).Where(n => n.LaNanNhan).Select(n => n.HoTen));
        if (hungThu.Length > 0)
            HungThu = hungThu;
        if (nanNhan.Length > 0)
            NanNhan = nanNhan;

        foreach (var n in An(vuAn.NhanVat))
        {
            NhanVats.Add(new XuongBienKichNhanVat(
                n.HoTen ?? "",
                Gop(n.Tuoi > 0 ? $"{n.Tuoi} tuổi" : null, n.NgheNghiep, n.QuanHeNanNhan),
                Gop(n.LaHungThu ? "HUNG THỦ" : null, n.LaNanNhan ? "NẠN NHÂN" : null),
                n.TinhCach ?? "",
                n.CachNoiChuyen ?? "",
                An(n.BiMat).Select(b => new XuongBienKichDong(
                    $"Mức {b.MucDo}", b.NoiDung ?? "", CanManhMoi("Mở khóa bằng", b.ManhMoiMoKhoa))).ToList(),
                An(n.KyUc).Select(k => new XuongBienKichDong(
                    k.ChuDe ?? "", k.NoiDung ?? "",
                    Gop(k.LaSuThat ? null : "LỜI KHAI GIẢ", CanManhMoi("Cần manh mối", k.ManhMoiDieuKien)))).ToList()));
        }

        DiaDiems.AddRange(An(vuAn.DiaDiem).Select(d => new XuongBienKichMuc(d.TenDiaDiem ?? "", d.MoTa ?? "", "")));

        ManhMois.AddRange(An(vuAn.ManhMoi).Select(m => new XuongBienKichMuc(
            m.TenManhMoi ?? "",
            m.MoTa ?? "",
            Gop(HienThi.Chu(m.Loai),
                Ten(diaDiem, m.DiaDiem) is { Length: > 0 } dd ? $"tại {dd}" : null,
                Ten(nhanVat, m.NhanVatNguon) is { Length: > 0 } nv ? $"do {nv} cung cấp" : null,
                m.LaBatBuoc ? "BẮT BUỘC" : null))));

        // Sắp theo giờ để đọc như một dòng thời gian; thời điểm sai định dạng xếp cuối (OrderBy giữ thứ tự gốc).
        var suKien = An(vuAn.DongThoiGian).OrderBy(s =>
            TimeOnly.TryParse(s.ThoiDiem, CultureInfo.InvariantCulture, out var t) ? t : TimeOnly.MaxValue);
        SuKiens.AddRange(suKien.Select(s => new XuongBienKichDong(
            s.ThoiDiem ?? "",
            s.MoTa ?? "",
            Gop(Ten(nhanVat, s.NhanVat), Ten(diaDiem, s.DiaDiem), s.LaSuThat ? null : "theo lời khai"))));
    }
}
