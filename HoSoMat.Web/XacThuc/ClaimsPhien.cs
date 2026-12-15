using System.Globalization;
using System.Security.Claims;
using HoSoMat.DTO;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace HoSoMat.Web.XacThuc;

/// <summary>
/// Người dùng ↔ claims trong cookie đăng nhập: mã tài khoản, vai trò và dấu phiên. Cookie chỉ dùng để biết "ai";
/// quyền và trạng thái luôn lấy lại từ CSDL qua AuthService.KhoiPhucPhienAsync. Vai trò chỉ để ẩn/hiện menu
/// (AuthorizeView Roles); nó không cũ được vì đổi vai trò làm đổi dấu phiên. Họ tên hiển thị lấy từ PhienLamViec.
/// </summary>
public static class ClaimsPhien
{
    private const string LoaiDauPhien = "hosomat:dau_phien";

    public static ClaimsPrincipal Tao(TaiKhoanDTO taiKhoan) => new(new ClaimsIdentity(
    [
        new Claim(ClaimTypes.NameIdentifier, taiKhoan.MaTaiKhoan.ToString(CultureInfo.InvariantCulture)),
        new Claim(ClaimTypes.Role, taiKhoan.TenVaiTro),
        new Claim(LoaiDauPhien, taiKhoan.DauPhien),
    ], CookieAuthenticationDefaults.AuthenticationScheme));

    /// <summary>Mã tài khoản và dấu phiên; null nếu chưa đăng nhập hoặc cookie thiếu thông tin.</summary>
    public static (int MaTaiKhoan, string DauPhien)? Doc(ClaimsPrincipal? nguoiDung)
        => int.TryParse(nguoiDung?.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None,
               CultureInfo.InvariantCulture, out var ma)
           && nguoiDung.FindFirstValue(LoaiDauPhien) is { Length: > 0 } dauPhien
            ? (ma, dauPhien)
            : null;
}
