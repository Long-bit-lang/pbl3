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
    private readonly ILogger _nhatKy = loggerFactory.CreateLogger<XacThucMach>();

    protected override TimeSpan RevalidationInterval => TimeSpan.FromMinutes(1);

    protected override async Task<bool> ValidateAuthenticationStateAsync(AuthenticationState trangThai,
        CancellationToken ct)
    {
        if (ClaimsPhien.Doc(trangThai.User) is not { } phien)
            return false;
        try
        {
            return await auth.KhoiPhucPhienAsync(phien.MaTaiKhoan, phien.DauPhien, ct) is not null;
        }
        catch (Exception ex) when (ct.IsCancellationRequested)
        {
            // Mạch đóng giữa lúc truy vấn: SqlClient ném SqlException ("Operation cancelled by user"), EF ném
            // OperationCanceledException. Lớp cơ sở chỉ coi TaskCanceledException mang đúng token của nó là kết thúc êm;
            // ngoại lệ khác bị ghi thành lỗi thật trong nhật ký.
            throw new TaskCanceledException(null, ex, ct);
        }
        catch (Exception ex)
        {
            // CSDL trục trặc thoáng qua: giữ phiên, một phút sau kiểm tra lại. Lớp cơ sở coi ngoại lệ là phiên hỏng và
            // đăng xuất người dùng vì sự cố của máy chủ.
            _nhatKy.LogWarning(ex, "Không kiểm tra lại được phiên của tài khoản {MaTaiKhoan}", phien.MaTaiKhoan);
            return true;
        }
    }

    /// <summary>Đăng xuất mạch này ngay (phiên trong cookie không còn hợp lệ).</summary>
    public void DangXuat()
        => SetAuthenticationState(Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()))));
}
