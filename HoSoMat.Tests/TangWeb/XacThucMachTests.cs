using System.Data.Common;
using System.Reflection;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;
using HoSoMat.Web.XacThuc;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

namespace HoSoMat.Tests.TangWeb;

/// <summary>Kiểm tra lại phiên của mạch mỗi phút (XacThucMach).</summary>
public sealed class XacThucMachTests : IDisposable
{
    private readonly MoiTruongKiemThu _mt = new();

    public void Dispose() => _mt.Dispose();

    // Lớp cơ sở (RevalidatingServerAuthenticationStateProvider) chỉ coi TaskCanceledException mang đúng token của nó là
    // mạch đóng êm; ngoại lệ khác (SqlException "Operation cancelled by user" khi hủy giữa truy vấn) bị ghi thành lỗi.
    [Fact]
    public async Task KiemTraLai_MachDongGiuaTruyVan_NemTaskCanceledMangTokenCuaMach()
    {
        using var dongMach = new CancellationTokenSource();
        var mach = TaoMach(new LoiKhiDoc(() =>
        {
            dongMach.Cancel();
            throw new InvalidOperationException("Operation cancelled by user.");
        }));

        var ex = await Assert.ThrowsAsync<TaskCanceledException>(() => KiemTraLaiAsync(mach, dongMach.Token));

        Assert.Equal(dongMach.Token, ex.CancellationToken);
    }

    [Fact]
    public async Task KiemTraLai_CsdlTrucTracThoangQua_GiuPhien()
    {
        var mach = TaoMach(new LoiKhiDoc(() => throw new InvalidOperationException("Mất kết nối CSDL.")));

        Assert.True(await KiemTraLaiAsync(mach, CancellationToken.None));
    }

    private XacThucMach TaoMach(LoiKhiDoc loi)
        => new(NullLoggerFactory.Instance,
            new AuthService(_mt.Csdl.TaoUowFactory(loi), _mt.Phien, _mt.GioiHanDangNhap, _mt.GioiHanDoiEmail));

    private static Task<bool> KiemTraLaiAsync(XacThucMach mach, CancellationToken ct)
    {
        var trangThai = new AuthenticationState(ClaimsPhien.Tao(new TaiKhoanDTO
        {
            MaTaiKhoan = 1, TenVaiTro = VaiTroTen.NguoiChoi, DauPhien = "dau-phien",
        }));
        var ham = typeof(XacThucMach).GetMethod("ValidateAuthenticationStateAsync",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (Task<bool>)ham.Invoke(mach, [trangThai, ct])!;
    }

    private sealed class LoiKhiDoc(Action nem) : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            nem();
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
