using System.Text.RegularExpressions;
using HoSoMat.BLL.Exceptions;
using HoSoMat.DTO;

namespace HoSoMat.BLL.Validators;

/// <summary>
/// Luật nhập liệu tài khoản dùng chung cho AuthService (đăng ký, cập nhật hồ sơ, đổi mật khẩu)
/// và AdminService (tạo tài khoản, đặt lại mật khẩu, đổi vai trò).
/// Mỗi hàm kiểm tra một trường: hợp lệ thì trả về giá trị đã chuẩn hóa, sai thì ném <see cref="NghiepVuException"/>
/// với thông điệp tiếng Việt hiển thị ngay cho người dùng. Giới hạn độ dài khớp bảng TaiKhoan (database/schema.sql).
/// </summary>
public static class KiemTraTaiKhoan
{
    public const int TenDangNhapToiThieu = 3;
    /// <summary>Cột TenDangNhap VARCHAR(50).</summary>
    public const int TenDangNhapToiDa = 50;
    public const int MatKhauToiThieu = 6;
    /// <summary>BCrypt chỉ dùng 72 byte đầu của mật khẩu nên không nhận mật khẩu dài hơn.</summary>
    public const int MatKhauToiDa = 72;
    /// <summary>Cột HoTen NVARCHAR(100).</summary>
    public const int HoTenToiDa = 100;
    /// <summary>Cột Email VARCHAR(100).</summary>
    public const int EmailToiDa = 100;

    // Tên đăng nhập: chữ cái không dấu, chữ số, dấu gạch dưới và dấu chấm.
    private static readonly Regex MauTenDangNhap = new(@"^[a-zA-Z0-9_.]+$");

    // Email chỉ gồm ký tự ASCII (cột VARCHAR), dạng ten@mien.com (tên miền có ít nhất một dấu chấm).
    private static readonly Regex MauEmail =
        new(@"^[A-Za-z0-9._%+-]+@[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)*\.[A-Za-z]{2,}$");

    private static readonly Regex KhoangTrangLienTiep = new(@"\s+");

    /// <summary>Tên đăng nhập 3–50 ký tự [a-zA-Z0-9_.]; trả về chuỗi đã bỏ khoảng trắng hai đầu.</summary>
    public static string ChuanHoaTenDangNhap(string? tenDangNhap)
    {
        if (string.IsNullOrWhiteSpace(tenDangNhap))
            throw new NghiepVuException("Vui lòng nhập tên đăng nhập.");

        string ten = tenDangNhap.Trim();
        if (ten.Length < TenDangNhapToiThieu || ten.Length > TenDangNhapToiDa)
            throw new NghiepVuException(
                $"Tên đăng nhập phải dài từ {TenDangNhapToiThieu} đến {TenDangNhapToiDa} ký tự.");
        if (!MauTenDangNhap.IsMatch(ten))
            throw new NghiepVuException(
                "Tên đăng nhập chỉ được gồm chữ cái không dấu, chữ số, dấu gạch dưới (_) và dấu chấm (.).");
        return ten;
    }

    /// <summary>Mật khẩu không rỗng, dài 6–72 ký tự. Mật khẩu giữ nguyên, không cắt khoảng trắng.</summary>
    public static void KiemTraMatKhau(string? matKhau)
    {
        if (string.IsNullOrWhiteSpace(matKhau))
            throw new NghiepVuException("Vui lòng nhập mật khẩu.");
        if (matKhau.Length < MatKhauToiThieu || matKhau.Length > MatKhauToiDa)
            throw new NghiepVuException($"Mật khẩu phải có từ {MatKhauToiThieu} đến {MatKhauToiDa} ký tự.");
    }

    /// <summary>Mật khẩu nhập lại phải trùng khớp với mật khẩu.</summary>
    public static void KiemTraXacNhanMatKhau(string? matKhau, string? xacNhan)
    {
        if (!string.Equals(matKhau, xacNhan, StringComparison.Ordinal))
            throw new NghiepVuException("Mật khẩu xác nhận không khớp.");
    }

    /// <summary>Họ tên bắt buộc, tối đa 100 ký tự; bỏ khoảng trắng thừa (hai đầu và giữa các từ).</summary>
    public static string ChuanHoaHoTen(string? hoTen)
    {
        if (string.IsNullOrWhiteSpace(hoTen))
            throw new NghiepVuException("Vui lòng nhập họ tên.");

        string ten = KhoangTrangLienTiep.Replace(hoTen.Trim(), " ");
        if (ten.Length > HoTenToiDa)
            throw new NghiepVuException($"Họ tên tối đa {HoTenToiDa} ký tự.");
        return ten;
    }

    /// <summary>
    /// Email không bắt buộc: rỗng → null. Nếu có thì phải hợp lệ, tối đa 100 ký tự;
    /// được đưa về chữ thường để so trùng nhất quán.
    /// </summary>
    public static string? ChuanHoaEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return null;

        string e = email.Trim().ToLowerInvariant();
        if (e.Length > EmailToiDa)
            throw new NghiepVuException($"Email tối đa {EmailToiDa} ký tự.");
        if (!MauEmail.IsMatch(e))
            throw new NghiepVuException("Email không hợp lệ (ví dụ đúng: ten@mien.com).");
        return e;
    }

    /// <summary>Tên vai trò phải là NguoiChoi, BienKich hoặc QuanTri (không phân biệt hoa thường); trả về tên chuẩn.</summary>
    public static string ChuanHoaTenVaiTro(string? tenVaiTro)
    {
        if (string.IsNullOrWhiteSpace(tenVaiTro))
            throw new NghiepVuException("Vui lòng chọn vai trò.");

        string ten = tenVaiTro.Trim();
        return VaiTroTen.TatCa.FirstOrDefault(v => string.Equals(v, ten, StringComparison.OrdinalIgnoreCase))
               ?? throw new NghiepVuException($"Vai trò '{ten}' không hợp lệ.");
    }
}
