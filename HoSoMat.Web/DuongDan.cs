namespace HoSoMat.Web;

/// <summary>Đường dẫn dùng ở nhiều nơi. Trang dưới <see cref="TaiKhoan"/> và trang <see cref="Loi"/> render tĩnh.</summary>
public static class DuongDan
{
    public const string TaiKhoan = "/tai-khoan";
    public const string DangNhap = TaiKhoan + "/dang-nhap";
    public const string DangKy = TaiKhoan + "/dang-ky";
    public const string DangXuat = TaiKhoan + "/dang-xuat";
    public const string Loi = "/loi";

    /// <summary>
    /// Địa chỉ quay lại sau khi đăng nhập: chỉ nhận đường dẫn nội bộ ("/..."), chặn chuyển hướng mở sang trang khác
    /// ("//ten-mien", "/\ten-mien", "https://...", hay "/&lt;tab&gt;/ten-mien" mà trình duyệt bỏ ký tự điều khiển
    /// thành "//ten-mien") – cùng quy tắc với Url.IsLocalUrl của ASP.NET Core.
    /// </summary>
    public static string NoiBo(string? diaChi)
        => diaChi is ['/'] or ['/', not ('/' or '\\'), ..] && !diaChi.Any(char.IsControl) ? diaChi : "/";

    /// <summary>Trang render tĩnh trên máy chủ: trang tài khoản (phải ghi cookie) và trang lỗi.</summary>
    public static bool LaTrangTinh(PathString duongDan)
        => duongDan.StartsWithSegments(TaiKhoan) || duongDan.StartsWithSegments(Loi);
}
