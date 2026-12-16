namespace HoSoMat.Web;

/// <summary>Đường dẫn dùng ở nhiều nơi. Trang dưới <see cref="TaiKhoan"/>, trang <see cref="Loi"/> và trang
/// <see cref="KhongTimThay"/> render tĩnh.</summary>
public static class DuongDan
{
    public const string TaiKhoan = "/tai-khoan";
    public const string DangNhap = TaiKhoan + "/dang-nhap";
    public const string DangKy = TaiKhoan + "/dang-ky";
    public const string DangXuat = TaiKhoan + "/dang-xuat";
    public const string DoiMatKhau = TaiKhoan + "/doi-mat-khau";
    public const string Loi = "/loi";
    public const string KhongTimThay = "/khong-tim-thay";

    public const string SanhVuAn = "/";
    public const string LichSu = "/lich-su";
    public const string HoSo = "/ho-so";

    public static string LuotChoi(int maLuotChoi) => $"/luot-choi/{maLuotChoi}";
    public static string SoTay(int maLuotChoi) => $"/luot-choi/{maLuotChoi}/so-tay";
    public static string KetLuan(int maLuotChoi) => $"/luot-choi/{maLuotChoi}/ket-luan";
    public static string KetQua(int maLuotChoi) => $"/luot-choi/{maLuotChoi}/ket-qua";
    public static string ThamVan(int maLuotChoi, int maNhanVat) => $"/luot-choi/{maLuotChoi}/tham-van/{maNhanVat}";

    // Trang của biên kịch: mã trên địa chỉ là vụ án / bản nháp đang mở (không có = chỉ danh sách).
    public const string QuanLyVuAn = "/quan-ly-vu-an";
    public const string XuongBienKich = "/xuong-bien-kich";

    public static string MoVuAn(int maVuAn) => $"{QuanLyVuAn}/{maVuAn}";
    public static string MoBanNhap(int maBanNhap) => $"{XuongBienKich}/{maBanNhap}";

    // Trang quản trị: nằm ngoài /tai-khoan vì trang dưới đó render tĩnh, không tương tác được.
    public const string QuanTri = "/quan-tri";
    public const string QuanLyTaiKhoan = QuanTri + "/tai-khoan";
    public const string CauHinhAI = QuanTri + "/cau-hinh-ai";
    public const string NhatKyAgent = QuanTri + "/nhat-ky-agent";

    /// <summary>
    /// Địa chỉ quay lại sau khi đăng nhập: chỉ nhận đường dẫn nội bộ ("/..."), chặn chuyển hướng mở sang trang khác
    /// ("//ten-mien", "/\ten-mien", "https://...", hay "/&lt;tab&gt;/ten-mien" mà trình duyệt bỏ ký tự điều khiển
    /// thành "//ten-mien") – cùng quy tắc với Url.IsLocalUrl của ASP.NET Core.
    /// </summary>
    public static string NoiBo(string? diaChi)
        => diaChi is ['/'] or ['/', not ('/' or '\\'), ..] && !diaChi.Any(char.IsControl) ? diaChi : "/";

    /// <summary>Trang render tĩnh trên máy chủ: trang tài khoản (phải ghi cookie), trang lỗi và trang không tìm thấy
    /// (yêu cầu 404 dựng lại pipeline vào đây nên phải render ngay trên máy chủ, không cần mạch).</summary>
    public static bool LaTrangTinh(PathString duongDan)
        => duongDan.StartsWithSegments(TaiKhoan) || duongDan.StartsWithSegments(Loi)
           || duongDan.StartsWithSegments(KhongTimThay);
}
