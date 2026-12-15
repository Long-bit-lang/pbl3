namespace HoSoMat.DTO;

/// <summary>Toàn bộ nội dung một vụ án (dùng cho Biên kịch – có cả đáp án).</summary>
public class VuAnDTO
{
    public int MaVuAn { get; set; }
    public string TenVuAn { get; set; } = "";
    public string TomTat { get; set; } = "";
    public string BoiCanh { get; set; } = "";
    public int DoKho { get; set; } = 3;
    public int? MaHungThu { get; set; }
    public string? DongCo { get; set; }
    public string TrangThai { get; set; } = TrangThaiVuAn.Nhap;
    public int MaNguoiTao { get; set; }
    public string TenNguoiTao { get; set; } = "";
    public DateTime NgayTao { get; set; }
    public List<DiaDiemDTO> DiaDiems { get; set; } = new();
    public List<NhanVatDTO> NhanVats { get; set; } = new();
    public List<ManhMoiDTO> ManhMois { get; set; } = new();
    public List<SuKienDTO> DongThoiGians { get; set; } = new();
}

public class DiaDiemDTO
{
    public int MaDiaDiem { get; set; }
    public int MaVuAn { get; set; }
    public string TenDiaDiem { get; set; } = "";
    public string? MoTa { get; set; }
    public string? HinhAnh { get; set; }
}

public class NhanVatDTO
{
    public int MaNhanVat { get; set; }
    public int MaVuAn { get; set; }
    public string HoTen { get; set; } = "";
    public int? Tuoi { get; set; }
    public string? NgheNghiep { get; set; }
    public string? QuanHeNanNhan { get; set; }
    public string TinhCach { get; set; } = "";
    public string CachNoiChuyen { get; set; } = "";
    public bool LaNanNhan { get; set; }
    public string? HinhAnh { get; set; }
    public List<BiMatDTO> BiMats { get; set; } = new();
    public List<KyUcDTO> KyUcs { get; set; } = new();
}

public class BiMatDTO
{
    public int MaBiMat { get; set; }
    public int MaNhanVat { get; set; }
    public string NoiDung { get; set; } = "";
    /// <summary>1–3; bí mật mức 3 bắt buộc có manh mối mở khóa.</summary>
    public int MucDo { get; set; } = 1;
    public int? MaManhMoiMoKhoa { get; set; }
}

public class KyUcDTO
{
    public int MaKyUc { get; set; }
    public int MaNhanVat { get; set; }
    public string ChuDe { get; set; } = "";
    public string NoiDung { get; set; } = "";
    /// <summary>false: lời khai giả.</summary>
    public bool LaSuThat { get; set; } = true;
    /// <summary>Chỉ truy cập được khi người chơi đã có manh mối này.</summary>
    public int? MaManhMoiDieuKien { get; set; }
}

public class ManhMoiDTO
{
    public int MaManhMoi { get; set; }
    public int MaVuAn { get; set; }
    public string TenManhMoi { get; set; } = "";
    public string MoTa { get; set; } = "";
    public string Loai { get; set; } = LoaiManhMoi.VatChung;
    public int? MaDiaDiem { get; set; }
    public string? TenDiaDiem { get; set; }
    public int? MaNhanVatNguon { get; set; }
    public string? TenNhanVatNguon { get; set; }
    public bool LaBatBuoc { get; set; }
}

/// <summary>Một sự kiện trong dòng thời gian (bảng DongThoiGian).</summary>
public class SuKienDTO
{
    public int MaSuKien { get; set; }
    public int MaVuAn { get; set; }
    public TimeOnly ThoiDiem { get; set; }
    public string MoTa { get; set; } = "";
    public int? MaNhanVat { get; set; }
    public string? TenNhanVat { get; set; }
    public int? MaDiaDiem { get; set; }
    public string? TenDiaDiem { get; set; }
    /// <summary>true: dòng thời gian thật; false: theo lời khai.</summary>
    public bool LaSuThat { get; set; } = true;
}
