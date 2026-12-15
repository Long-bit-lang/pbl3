using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HoSoMat.DTO;

/// <summary>Yêu cầu của biên kịch gửi cho agent biên kịch.</summary>
public class YeuCauSinhVuAnDTO
{
    public string BoiCanh { get; set; } = "";
    public string ThoiDai { get; set; } = "Hiện đại";
    /// <summary>Số nghi phạm 3–5 (không tính nạn nhân).</summary>
    public int SoNghiPham { get; set; } = 4;
    /// <summary>Độ khó 1–5.</summary>
    public int DoKho { get; set; } = 3;
    public string? GhiChuThem { get; set; }
}

public class BanNhapVuAnDTO
{
    public int MaBanNhap { get; set; }
    public int MaNguoiYeuCau { get; set; }
    public string TenNguoiYeuCau { get; set; } = "";
    public string YeuCauDauVao { get; set; } = "";
    public string NoiDungJson { get; set; } = "{}";
    public string? KetQuaKiemTra { get; set; }
    public string TrangThai { get; set; } = TrangThaiBanNhap.ChoDuyet;
    public int? MaNguoiDuyet { get; set; }
    public string? GhiChuDuyet { get; set; }
    public int? MaVuAnTao { get; set; }
    public DateTime NgayTao { get; set; }
    public DateTime? NgayDuyet { get; set; }
    /// <summary>Tên vụ án đọc từ NoiDungJson (để hiển thị danh sách).</summary>
    public string TenVuAn { get; set; } = "";
    public KetQuaKiemTraDTO KiemTra { get; set; } = new();
    public bool CoTheDuyet => TrangThai == TrangThaiBanNhap.ChoDuyet && KiemTra.HopLe;
}

/// <summary>Kết quả kiểm tra tính nhất quán (CaseValidator). Được lưu dạng JSON vào BanNhapVuAn.KetQuaKiemTra.</summary>
public class KetQuaKiemTraDTO
{
    [JsonPropertyName("hop_le")] public bool HopLe { get; set; }
    [JsonPropertyName("loi")] public List<string> Loi { get; set; } = new();
    [JsonPropertyName("canh_bao")] public List<string> CanhBao { get; set; } = new();
}

// ---------------------------------------------------------------------------
// Nội dung vụ án dạng JSON do agent biên kịch sinh (structured output).
// Tham chiếu giữa các phần dùng "ma_tam" (vd "NV1", "DD1", "MM1"); chuỗi rỗng = không có.
// ---------------------------------------------------------------------------

public class VuAnNhapDTO
{
    [JsonPropertyName("ten_vu_an")] public string TenVuAn { get; set; } = "";
    [JsonPropertyName("tom_tat")] public string TomTat { get; set; } = "";
    [JsonPropertyName("boi_canh")] public string BoiCanh { get; set; } = "";
    [JsonPropertyName("do_kho")] public int DoKho { get; set; } = 3;
    [JsonPropertyName("dong_co")] public string DongCo { get; set; } = "";
    [JsonPropertyName("nhan_vat")] public List<NhanVatNhapDTO> NhanVat { get; set; } = new();
    [JsonPropertyName("dia_diem")] public List<DiaDiemNhapDTO> DiaDiem { get; set; } = new();
    [JsonPropertyName("manh_moi")] public List<ManhMoiNhapDTO> ManhMoi { get; set; } = new();
    [JsonPropertyName("dong_thoi_gian")] public List<SuKienNhapDTO> DongThoiGian { get; set; } = new();
}

public class NhanVatNhapDTO
{
    [JsonPropertyName("ma_tam")] public string MaTam { get; set; } = "";
    [JsonPropertyName("ho_ten")] public string HoTen { get; set; } = "";
    /// <summary>0 = không rõ.</summary>
    [JsonPropertyName("tuoi")] public int Tuoi { get; set; }
    [JsonPropertyName("nghe_nghiep")] public string NgheNghiep { get; set; } = "";
    [JsonPropertyName("quan_he_nan_nhan")] public string QuanHeNanNhan { get; set; } = "";
    [JsonPropertyName("tinh_cach")] public string TinhCach { get; set; } = "";
    [JsonPropertyName("cach_noi_chuyen")] public string CachNoiChuyen { get; set; } = "";
    [JsonPropertyName("la_nan_nhan")] public bool LaNanNhan { get; set; }
    [JsonPropertyName("la_hung_thu")] public bool LaHungThu { get; set; }
    [JsonPropertyName("bi_mat")] public List<BiMatNhapDTO> BiMat { get; set; } = new();
    [JsonPropertyName("ky_uc")] public List<KyUcNhapDTO> KyUc { get; set; } = new();
}

public class BiMatNhapDTO
{
    [JsonPropertyName("noi_dung")] public string NoiDung { get; set; } = "";
    [JsonPropertyName("muc_do")] public int MucDo { get; set; } = 1;
    /// <summary>ma_tam của manh mối mở khóa, "" nếu không có.</summary>
    [JsonPropertyName("manh_moi_mo_khoa")] public string ManhMoiMoKhoa { get; set; } = "";
}

public class KyUcNhapDTO
{
    [JsonPropertyName("chu_de")] public string ChuDe { get; set; } = "";
    [JsonPropertyName("noi_dung")] public string NoiDung { get; set; } = "";
    [JsonPropertyName("la_su_that")] public bool LaSuThat { get; set; } = true;
    /// <summary>ma_tam của manh mối điều kiện, "" nếu luôn truy cập được.</summary>
    [JsonPropertyName("manh_moi_dieu_kien")] public string ManhMoiDieuKien { get; set; } = "";
}

public class DiaDiemNhapDTO
{
    [JsonPropertyName("ma_tam")] public string MaTam { get; set; } = "";
    [JsonPropertyName("ten_dia_diem")] public string TenDiaDiem { get; set; } = "";
    [JsonPropertyName("mo_ta")] public string MoTa { get; set; } = "";
}

public class ManhMoiNhapDTO
{
    [JsonPropertyName("ma_tam")] public string MaTam { get; set; } = "";
    [JsonPropertyName("ten_manh_moi")] public string TenManhMoi { get; set; } = "";
    [JsonPropertyName("mo_ta")] public string MoTa { get; set; } = "";
    /// <summary>VatChung | LoiKhai | TaiLieu.</summary>
    [JsonPropertyName("loai")] public string Loai { get; set; } = LoaiManhMoi.VatChung;
    /// <summary>ma_tam của địa điểm tìm thấy, "" nếu không có.</summary>
    [JsonPropertyName("dia_diem")] public string DiaDiem { get; set; } = "";
    /// <summary>ma_tam của nhân vật cung cấp (lời khai), "" nếu không có.</summary>
    [JsonPropertyName("nhan_vat_nguon")] public string NhanVatNguon { get; set; } = "";
    [JsonPropertyName("la_bat_buoc")] public bool LaBatBuoc { get; set; }
}

public class SuKienNhapDTO
{
    /// <summary>Định dạng "HH:mm", vd "21:15".</summary>
    [JsonPropertyName("thoi_diem")] public string ThoiDiem { get; set; } = "";
    [JsonPropertyName("mo_ta")] public string MoTa { get; set; } = "";
    [JsonPropertyName("nhan_vat")] public string NhanVat { get; set; } = "";
    [JsonPropertyName("dia_diem")] public string DiaDiem { get; set; } = "";
    [JsonPropertyName("la_su_that")] public bool LaSuThat { get; set; } = true;
}

/// <summary>Đọc/ghi JSON của bản nháp vụ án và kết quả kiểm tra (dùng chung cho BLL và AI).</summary>
public static class JsonVuAnNhap
{
    public static readonly JsonSerializerOptions TuyChon = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // giữ nguyên tiếng Việt cho dễ đọc
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    public static string GhiJson(VuAnNhapDTO vuAn) => JsonSerializer.Serialize(vuAn, TuyChon);

    /// <summary>Đọc JSON (chấp nhận cả khi mô hình bọc trong ```json ... ```). Ném FormatException nếu sai.</summary>
    public static VuAnNhapDTO DocJson(string json)
    {
        if (!ThuDoc(json, out var vuAn, out var loi))
            throw new FormatException(loi);
        return vuAn!;
    }

    public static bool ThuDoc(string? json, out VuAnNhapDTO? vuAn, out string? loi)
    {
        vuAn = null;
        loi = null;
        var noiDung = BoKhoiMa(json);
        if (string.IsNullOrWhiteSpace(noiDung))
        {
            loi = "Nội dung JSON trống.";
            return false;
        }
        try
        {
            vuAn = JsonSerializer.Deserialize<VuAnNhapDTO>(noiDung, TuyChon);
            if (vuAn is null)
            {
                loi = "JSON không chứa vụ án.";
                return false;
            }
            return true;
        }
        catch (JsonException ex)
        {
            loi = $"JSON không hợp lệ: {ex.Message}";
            return false;
        }
    }

    public static string GhiKetQuaKiemTra(KetQuaKiemTraDTO kq) => JsonSerializer.Serialize(kq, TuyChon);

    public static KetQuaKiemTraDTO DocKetQuaKiemTra(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new KetQuaKiemTraDTO();
        try
        {
            return JsonSerializer.Deserialize<KetQuaKiemTraDTO>(json, TuyChon) ?? new KetQuaKiemTraDTO();
        }
        catch (JsonException)
        {
            return new KetQuaKiemTraDTO { HopLe = false, Loi = { "Không đọc được kết quả kiểm tra đã lưu." } };
        }
    }

    /// <summary>Bỏ phần ```json ... ``` nếu mô hình bọc JSON trong khối mã.</summary>
    public static string BoKhoiMa(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var s = text.Trim();
        if (s.StartsWith("```"))
        {
            var dauDong = s.IndexOf('\n');
            if (dauDong >= 0) s = s[(dauDong + 1)..];
            var cuoi = s.LastIndexOf("```", StringComparison.Ordinal);
            if (cuoi >= 0) s = s[..cuoi];
        }
        var batDau = s.IndexOf('{');
        var ketThuc = s.LastIndexOf('}');
        if (batDau >= 0 && ketThuc > batDau) s = s[batDau..(ketThuc + 1)];
        return s.Trim();
    }
}
