namespace HoSoMat.DTO;

public class TaiKhoanDTO
{
    public int MaTaiKhoan { get; set; }
    public string TenDangNhap { get; set; } = "";
    public string HoTen { get; set; } = "";
    public string? Email { get; set; }
    public int MaVaiTro { get; set; }
    public string TenVaiTro { get; set; } = "";
    /// <summary>true: hoạt động, false: bị quản trị viên khóa.</summary>
    public bool TrangThai { get; set; } = true;
    public int SoLanSaiMatKhau { get; set; }
    /// <summary>Khóa tạm thời tới thời điểm này (sau 5 lần đăng nhập sai).</summary>
    public DateTime? KhoaDen { get; set; }
    public DateTime NgayTao { get; set; }
    public DateTime? LanDangNhapCuoi { get; set; }
    /// <summary>
    /// Dấu phiên do AuthService điền: đổi khi mật khẩu hoặc vai trò đổi. Web lưu nó trong cookie đăng nhập và so lại
    /// với CSDL, nên đặt lại mật khẩu hay đổi vai trò làm các phiên cũ hết hiệu lực.
    /// </summary>
    public string DauPhien { get; set; } = "";

    public bool LaNguoiChoi => TenVaiTro == VaiTroTen.NguoiChoi;
    public bool LaBienKich => TenVaiTro == VaiTroTen.BienKich;
    public bool LaQuanTri => TenVaiTro == VaiTroTen.QuanTri;
}

public class DangKyDTO
{
    public string TenDangNhap { get; set; } = "";
    public string MatKhau { get; set; } = "";
    public string XacNhanMatKhau { get; set; } = "";
    public string HoTen { get; set; } = "";
    public string? Email { get; set; }
}

public class TaoTaiKhoanDTO
{
    public string TenDangNhap { get; set; } = "";
    public string MatKhau { get; set; } = "";
    public string HoTen { get; set; } = "";
    public string? Email { get; set; }
    public string TenVaiTro { get; set; } = VaiTroTen.NguoiChoi;
}

public class VaiTroDTO
{
    public int MaVaiTro { get; set; }
    public string TenVaiTro { get; set; } = "";
    public string? MoTa { get; set; }
}
