namespace HoSoMat.DAL.Entities;

public class TaiKhoan
{
    public int MaTaiKhoan { get; set; }
    public string TenDangNhap { get; set; } = "";
    public string MatKhauHash { get; set; } = "";
    public string HoTen { get; set; } = "";
    public string? Email { get; set; }
    public int MaVaiTro { get; set; }
    /// <summary>true: hoạt động, false: bị khóa bởi quản trị viên.</summary>
    public bool TrangThai { get; set; } = true;
    public byte SoLanSaiMatKhau { get; set; }
    /// <summary>Khóa tạm thời tới thời điểm này (sau 5 lần đăng nhập sai).</summary>
    public DateTime? KhoaDen { get; set; }
    public DateTime NgayTao { get; set; } = DateTime.Now;
    public DateTime? LanDangNhapCuoi { get; set; }

    public VaiTro VaiTro { get; set; } = null!;
    public ICollection<LuotChoi> LuotChois { get; set; } = new List<LuotChoi>();
}
