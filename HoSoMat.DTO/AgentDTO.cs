namespace HoSoMat.DTO;

// Các DTO trao đổi giữa tầng AI (tool của agent) và tầng nghiệp vụ.
// BLL chỉ trả về những gì người chơi được phép biết ở thời điểm đó.

/// <summary>Một ký ức mà nhân vật được phép nói ra lúc này.</summary>
public class KyUcTruyCapDTO
{
    public string ChuDe { get; set; } = "";
    public string NoiDung { get; set; } = "";
    /// <summary>false: lời khai (có thể là giả); true: sự thật.</summary>
    public bool LaSuThat { get; set; }
    /// <summary>true nếu ký ức này vừa được mở khóa nhờ bằng chứng người chơi đã có.</summary>
    public bool LaKyUcMoKhoa { get; set; }
}

/// <summary>Manh mối lời khai mà nhân vật hiện được phép khai (đã đủ điều kiện, chưa thu).</summary>
public class ManhMoiCoTheKhaiDTO
{
    public int MaManhMoi { get; set; }
    public string TenManhMoi { get; set; } = "";
    public string MoTa { get; set; } = "";
}

/// <summary>Kết quả công cụ xem_bang_chung.</summary>
public class BangChungDTO
{
    public int MaManhMoi { get; set; }
    public string TenManhMoi { get; set; } = "";
    public string MoTa { get; set; } = "";
    public string Loai { get; set; } = "";
    /// <summary>true nếu bằng chứng là manh mối mở khóa bí mật/ký ức của nhân vật này.</summary>
    public bool LienQuanDenNhanVat { get; set; }
    /// <summary>Nội dung bí mật bị bằng chứng này làm lộ (chỉ khi liên quan).</summary>
    public List<string> BiMatBiLo { get; set; } = new();
    public List<KyUcTruyCapDTO> KyUcMoKhoa { get; set; } = new();
    public List<ManhMoiCoTheKhaiDTO> ManhMoiCoTheKhai { get; set; } = new();
}

public class KetQuaTietLoDTO
{
    public bool ThanhCong { get; set; }
    public string ThongDiep { get; set; } = "";
    public ManhMoiDaThuDTO? ManhMoi { get; set; }
}

public class ThaiDoDTO
{
    public int DoTinTuong { get; set; }
    public int DoCangThang { get; set; }
}

/// <summary>Chỉ số lượng và loại manh mối bắt buộc còn thiếu – không có nội dung.</summary>
public class ManhMoiConThieuDTO
{
    public int SoLuongConThieu { get; set; }
    /// <summary>Khóa: loại manh mối (VatChung/LoiKhai/TaiLieu); giá trị: số lượng còn thiếu.</summary>
    public Dictionary<string, int> TheoLoai { get; set; } = new();
}

/// <summary>Hồ sơ cho agent thẩm phán (chỉ đọc sau khi người chơi đã kết luận).</summary>
public class HoSoKetLuanDTO
{
    public string TenVuAn { get; set; } = "";
    public string TenNghiPhamBiBuocToi { get; set; } = "";
    public string LapLuan { get; set; } = "";
    public bool DungHungThu { get; set; }
    public string TenHungThu { get; set; } = "";
    public string? DongCo { get; set; }
    public List<SuKienDTO> DongThoiGianThat { get; set; } = new();
    public List<ManhMoiDaThuDTO> ManhMoiDaThu { get; set; } = new();
    public List<string> ManhMoiBatBuoc { get; set; } = new();
}

/// <summary>Dữ liệu để ghép system prompt của agent nghi phạm (chỉ thông tin công khai).</summary>
public class HoSoNpcDTO
{
    public int MaNhanVat { get; set; }
    public string HoTen { get; set; } = "";
    public int? Tuoi { get; set; }
    public string? NgheNghiep { get; set; }
    public string? QuanHeNanNhan { get; set; }
    public string TinhCach { get; set; } = "";
    public string CachNoiChuyen { get; set; } = "";
    public string TenVuAn { get; set; } = "";
    public string BoiCanh { get; set; } = "";
    public int DoTinTuong { get; set; }
    public int DoCangThang { get; set; }
    /// <summary>Các chủ đề nhân vật muốn lảng tránh (chủ đề có lời khai giả).</summary>
    public List<string> ChuDeNhayCam { get; set; } = new();
    /// <summary>Tối đa 20 tin nhắn gần nhất với nhân vật này, theo thứ tự thời gian.</summary>
    public List<TinNhanDTO> LichSu { get; set; } = new();
}

public class HoSoTroLyDTO
{
    public string TenVuAn { get; set; } = "";
    public string TomTat { get; set; } = "";
    public string BoiCanh { get; set; } = "";
    public int SoGoiYDaDung { get; set; }
}

/// <summary>Một dòng nhật ký agent cần ghi (lượt gọi mô hình khi TenTool = null).</summary>
public class GhiNhatKyDTO
{
    public string LoaiAgent { get; set; } = "";
    public int MaTaiKhoan { get; set; }
    public int? MaLuotChoi { get; set; }
    public string Model { get; set; } = "";
    public string? TenTool { get; set; }
    public string? DauVao { get; set; }
    public string? KetQua { get; set; }
    public int? TokenVao { get; set; }
    public int? TokenRa { get; set; }
    public int? ThoiGianMs { get; set; }
    public bool CoLoi { get; set; }
}
