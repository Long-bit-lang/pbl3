namespace HoSoMat.DTO;

/// <summary>Thẻ vụ án ở sảnh (không chứa đáp án).</summary>
public class VuAnTomTatDTO
{
    public int MaVuAn { get; set; }
    public string TenVuAn { get; set; } = "";
    public string TomTat { get; set; } = "";
    public int DoKho { get; set; }
    public string TrangThai { get; set; } = TrangThaiVuAn.XuatBan;
    public int SoNghiPham { get; set; }
    public string TenNguoiTao { get; set; } = "";
    public DateTime NgayTao { get; set; }
    /// <summary>Giá trị của <see cref="TrangThaiCuaNguoiChoi"/>.</summary>
    public string TrangThaiCuaToi { get; set; } = TrangThaiCuaNguoiChoi.ChuaChoi;
    public int? MaLuotChoiDangChoi { get; set; }
    public int? DiemCaoNhat { get; set; }
}

public class LuotChoiDTO
{
    public int MaLuotChoi { get; set; }
    public int MaTaiKhoan { get; set; }
    public int MaVuAn { get; set; }
    public string TenVuAn { get; set; } = "";
    public DateTime BatDau { get; set; }
    public DateTime? KetThuc { get; set; }
    public string TrangThai { get; set; } = TrangThaiLuotChoi.DangChoi;
    public int SoGoiYDaDung { get; set; }
    public int? Diem { get; set; }
}

/// <summary>Thông tin công khai của nhân vật + thái độ hiện tại (không có bí mật).</summary>
public class NhanVatCongKhaiDTO
{
    public int MaNhanVat { get; set; }
    public string HoTen { get; set; } = "";
    public int? Tuoi { get; set; }
    public string? NgheNghiep { get; set; }
    public string? QuanHeNanNhan { get; set; }
    public bool LaNanNhan { get; set; }
    public string? HinhAnh { get; set; }
    public int DoTinTuong { get; set; } = 50;
    public int DoCangThang { get; set; } = 20;
    public bool DaThamVan { get; set; }
}

/// <summary>Dữ liệu màn hình hiện trường của một lượt chơi.</summary>
public class HienTruongDTO
{
    public LuotChoiDTO LuotChoi { get; set; } = new();
    public string TenVuAn { get; set; } = "";
    public string TomTat { get; set; } = "";
    public string BoiCanh { get; set; } = "";
    public List<DiaDiemDTO> DiaDiems { get; set; } = new();
    public List<NhanVatCongKhaiDTO> NhanVats { get; set; } = new();
    public int SoManhMoiDaThu { get; set; }
    public int SoGoiYConLai { get; set; }
}

/// <summary>Một vật có thể xem xét tại địa điểm (thực chất là manh mối có MaDiaDiem).</summary>
public class VatTheDTO
{
    public int MaManhMoi { get; set; }
    public string Ten { get; set; } = "";
    public string Loai { get; set; } = "";
    public bool DaThuThap { get; set; }
    /// <summary>Chỉ có giá trị khi đã thu thập.</summary>
    public string? MoTa { get; set; }
}

public class KhamPhaDiaDiemDTO
{
    public DiaDiemDTO DiaDiem { get; set; } = new();
    public List<VatTheDTO> VatThes { get; set; } = new();
}

/// <summary>Manh mối trong sổ tay (không cho biết manh mối nào là bắt buộc).</summary>
public class ManhMoiDaThuDTO
{
    public int MaManhMoi { get; set; }
    public string TenManhMoi { get; set; } = "";
    public string MoTa { get; set; } = "";
    public string Loai { get; set; } = "";
    public string NguonThu { get; set; } = "";
    public DateTime ThoiGian { get; set; }
    /// <summary>Tên địa điểm hoặc nhân vật cung cấp manh mối.</summary>
    public string TenNguon { get; set; } = "";
}

public class TinNhanDTO
{
    public long MaTinNhan { get; set; }
    public int MaPhien { get; set; }
    public string NguoiGui { get; set; } = NguoiGuiTinNhan.NguoiChoi;
    public string NoiDung { get; set; } = "";
    public int? MaManhMoiDinhKem { get; set; }
    public string? TenManhMoiDinhKem { get; set; }
    public DateTime ThoiGian { get; set; }
}

public class PhienThamVanDTO
{
    public int MaPhien { get; set; }
    public int MaLuotChoi { get; set; }
    public NhanVatCongKhaiDTO NhanVat { get; set; } = new();
    public List<TinNhanDTO> TinNhans { get; set; } = new();
}

/// <summary>Kết quả một lượt hỏi nhân vật.</summary>
public class PhanHoiNpcDTO
{
    public string NoiDung { get; set; } = "";
    public int DoTinTuong { get; set; }
    public int DoCangThang { get; set; }
    public List<ManhMoiDaThuDTO> ManhMoiMoi { get; set; } = new();
    /// <summary>true nếu là câu trả lời dự phòng (AI tắt, hết hạn mức, lỗi kết nối...).</summary>
    public bool LaDuPhong { get; set; }
    /// <summary>Thông báo cho người chơi, ví dụ "Bạn đã dùng hết lượt hỏi AI hôm nay".</summary>
    public string? ThongBao { get; set; }
    public long? MaTinNhan { get; set; }
}

public class SoTayDTO
{
    public List<ManhMoiDaThuDTO> ManhMois { get; set; } = new();
    public List<NhanVatCongKhaiDTO> NhanVats { get; set; } = new();
    public int SoCauHoiDaHoi { get; set; }
    public int SoGoiYDaDung { get; set; }
    public int SoGoiYConLai { get; set; }

    // Hai mục dưới chỉ để hiển thị cho người chơi: công cụ xem_so_tay không gửi chúng cho mô hình.
    /// <summary>Ghi chú riêng của người chơi ("" nếu chưa ghi).</summary>
    public string GhiChu { get; set; } = "";
    /// <summary>
    /// Gợi ý đã nhận, theo cấp độ. Có thể ít hơn <see cref="SoGoiYDaDung"/>: gợi ý đã trừ lượt nhưng trợ lý
    /// còn đang soạn, hoặc lượt chơi từ trước khi gợi ý được lưu vào CSDL.
    /// </summary>
    public List<GoiYDaNhanDTO> GoiYs { get; set; } = new();
}

public class GoiYDaNhanDTO
{
    public int CapDo { get; set; }
    public string NoiDung { get; set; } = "";
    public bool LaDuPhong { get; set; }
    public DateTime ThoiGian { get; set; }
}

public class GoiYDTO
{
    public string NoiDung { get; set; } = "";
    public int SoGoiYConLai { get; set; }
    /// <summary>Ở gợi ý cuối cùng, hệ thống có thể trao thêm một manh mối còn thiếu.</summary>
    public ManhMoiDaThuDTO? ManhMoiMoi { get; set; }
    public bool LaDuPhong { get; set; }
}

/// <summary>Kết quả chấm lập luận của agent thẩm phán.</summary>
public class DanhGiaDTO
{
    public int DiemLapLuan { get; set; }
    public string NhanXet { get; set; } = "";
    public bool LaDuPhong { get; set; }
}

public class KetQuaVuAnDTO
{
    public int MaLuotChoi { get; set; }
    public string TenVuAn { get; set; } = "";
    public string TrangThai { get; set; } = "";
    public bool DungHungThu { get; set; }
    public bool DuManhMoi { get; set; }
    public int Diem { get; set; }
    public int DiemLapLuan { get; set; }
    public string? NhanXetAI { get; set; }
    public string TenNghiPhamBiBuocToi { get; set; } = "";
    public string TenHungThu { get; set; } = "";
    public string LoiThuToi { get; set; } = "";
    public string? DongCo { get; set; }
    public List<SuKienDTO> DongThoiGianThat { get; set; } = new();
    public int SoGoiYDaDung { get; set; }
    public double SoPhutChoi { get; set; }
}

public class BangXepHangDTO
{
    public int Hang { get; set; }
    public int MaTaiKhoan { get; set; }
    public string HoTen { get; set; } = "";
    public int SoVuDaPha { get; set; }
    public int SoLuotChoi { get; set; }
    public int TongDiem { get; set; }
}
