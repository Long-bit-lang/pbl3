using HoSoMat.BLL.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace HoSoMat.Web.XacThuc;

/// <summary>
/// Kiểm tra cookie ở mỗi yêu cầu HTTP (mở trang, kết nối mạch Blazor): dựng lại phiên từ CSDL vào phạm vi DI của yêu
/// cầu. Cookie của tài khoản không còn, bị khóa, đã đổi mật khẩu hoặc vai trò thì bị từ chối và xóa.
/// </summary>
public static class XacThucCookie
{
    public static async Task KiemTraAsync(CookieValidatePrincipalContext nguCanh)
    {
        var auth = nguCanh.HttpContext.RequestServices.GetRequiredService<AuthService>();
        if (ClaimsPhien.Doc(nguCanh.Principal) is { } phien
            && await auth.KhoiPhucPhienAsync(phien.MaTaiKhoan, phien.DauPhien, nguCanh.HttpContext.RequestAborted) is not null)
            return;

        nguCanh.RejectPrincipal();
        await nguCanh.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
