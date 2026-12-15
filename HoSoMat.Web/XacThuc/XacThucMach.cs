using System.Security.Claims;
using HoSoMat.BLL.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;

namespace HoSoMat.Web.XacThuc;

/// <summary>
/// Trạng thái đăng nhập của một mạch Blazor (scoped theo mạch). Mỗi phút dựng lại phiên từ CSDL: tài khoản bị khóa,
/// đổi mật khẩu hay đổi vai trò thì mạch chuyển về chưa đăng nhập và giao diện quay về trang đăng nhập.
/// </summary>
public sealed class XacThucMach(ILoggerFactory loggerFactory, AuthService auth)
    : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    protected override TimeSpan RevalidationInterval => TimeSpan.FromMinutes(1);

    protected override async Task<bool> ValidateAuthenticationStateAsync(AuthenticationState trangThai,
        CancellationToken ct)
        => ClaimsPhien.Doc(trangThai.User) is { } phien
           && await auth.KhoiPhucPhienAsync(phien.MaTaiKhoan, phien.DauPhien, ct) is not null;

    /// <summary>Đăng xuất mạch này ngay (phiên trong cookie không còn hợp lệ).</summary>
    public void DangXuat()
        => SetAuthenticationState(Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()))));
}
