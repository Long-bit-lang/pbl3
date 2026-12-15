using HoSoMat.BLL;
using HoSoMat.BLL.Abstractions;
using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Services;
using HoSoMat.DAL.Seed;
using HoSoMat.Tests.HoTroKiemThu;
using Microsoft.Extensions.DependencyInjection;

namespace HoSoMat.Tests.TangNghiepVu;

/// <summary>
/// Nhiều người dùng trên cùng một máy chủ: DI thật của BLL (PhienLamViec scoped) trên một CSDL mẫu,
/// mỗi phạm vi DI đóng vai một mạch Blazor (một thẻ trình duyệt). Đăng nhập thật qua AuthService.
/// </summary>
public sealed class NhieuNguoiDungTests : IDisposable
{
    private readonly CsdlKiemThu _csdl = CsdlKiemThu.CoDuLieuMau();
    private readonly ServiceProvider _sp;

    public NhieuNguoiDungTests()
    {
        _sp = new ServiceCollection()
            .AddSingleton(_csdl.UowFactory)
            .AddHoSoMatBLL()
            .AddSingleton<INpcAgent, NpcAgentGia>()
            .AddSingleton<IAssistantAgent, TroLyAgentGia>()
            .AddSingleton<IJudgeAgent, ThamPhanAgentGia>()
            .AddSingleton<ICaseWriterAgent, BienKichAgentGia>()
            .AddSingleton<IKiemTraKetNoiAI, KiemTraKetNoiGia>()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    public void Dispose()
    {
        _sp.Dispose();
        _csdl.Dispose();
    }

    private async Task<IServiceScope> DangNhapAsync(string tenDangNhap, string matKhau)
    {
        var phamVi = _sp.CreateScope();
        await phamVi.ServiceProvider.GetRequiredService<AuthService>().DangNhapAsync(tenDangNhap, matKhau);
        return phamVi;
    }

    private static GameService Game(IServiceScope phamVi) => phamVi.ServiceProvider.GetRequiredService<GameService>();

    [Fact]
    public async Task HaiNguoiChoi_MoiNguoiChiThayVaSuaLuotChoiCuaMinh()
    {
        _csdl.ThemTaiKhoan("thamtu2");
        using var a = await DangNhapAsync("nguoichoi", DuLieuMau.MatKhauNguoiChoi);
        using var b = await DangNhapAsync("thamtu2", CsdlKiemThu.MatKhauThu);

        var luotA = (await Game(a).BatDauHoacTiepTucAsync(CsdlKiemThu.Ma.VuAn)).MaLuotChoi;
        var luotB = (await Game(b).BatDauHoacTiepTucAsync(CsdlKiemThu.Ma.VuAn)).MaLuotChoi;
        await Game(a).LuuGhiChuAsync(luotA, "Ghi chú của A");

        Assert.NotEqual(luotA, luotB);
        Assert.Equal(new[] { luotA }, (await Game(a).LayLichSuAsync()).Select(l => l.MaLuotChoi));
        Assert.Equal(new[] { luotB }, (await Game(b).LayLichSuAsync()).Select(l => l.MaLuotChoi));
        Assert.Equal("", (await Game(b).LaySoTayAsync(luotB)).GhiChu);
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => Game(b).LaySoTayAsync(luotA));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => Game(b).LuuGhiChuAsync(luotA, "B sửa"));
        Assert.Equal("Ghi chú của A", (await Game(a).LaySoTayAsync(luotA)).GhiChu);
    }

    [Fact]
    public async Task DangXuatOPhamViNay_KhongAnhHuongNguoiKhac()
    {
        using var a = await DangNhapAsync("nguoichoi", DuLieuMau.MatKhauNguoiChoi);
        using var b = await DangNhapAsync("bienkich", DuLieuMau.MatKhauBienKich);

        a.ServiceProvider.GetRequiredService<AuthService>().DangXuat();

        await Assert.ThrowsAsync<KhongDuQuyenException>(() => Game(a).LayLichSuAsync());
        Assert.Empty(await Game(b).LayLichSuAsync());
        Assert.Equal("bienkich", b.ServiceProvider.GetRequiredService<PhienLamViec>().NguoiDung?.TenDangNhap);
    }
}
