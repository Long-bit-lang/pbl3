using System.Runtime.ExceptionServices;
using System.Security.Claims;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;
using HoSoMat.Web.Components;
using HoSoMat.Web.XacThuc;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace HoSoMat.Tests.TangWeb;

/// <summary>
/// KhoiPhucPhien dựng phiên của mạch từ cookie lúc mở mạch và mỗi lần mạch nối lại: khi nối lại,
/// CircuitHost.SetCircuitUser đặt claims theo cookie hiện tại của trình duyệt từ luồng của hub (không qua bộ điều phối
/// của mạch).
/// </summary>
public sealed class KhoiPhucPhienTests : IDisposable
{
    private readonly MoiTruongKiemThu _mt = new();
    private readonly List<IDisposable> _donDep = [];

    public void Dispose()
    {
        foreach (var d in _donDep)
            d.Dispose();
        _mt.Dispose();
    }

    [Fact]
    public async Task MoMach_CookieKhongConHopLe_DangXuatMach()
    {
        var mach = await MoMachAsync(Cookie(_mt.Ma.QuanTri, "khong-hop-le"));

        Assert.False(_mt.Phien.DaDangNhap);
        Assert.False(mach.DaXacThuc);
    }

    [Fact]
    public async Task NoiLai_CungTaiKhoanDauPhienMoi_DungLaiPhienNgay()
    {
        var mach = await MoMachAsync(CookieHienTai(_mt.Ma.QuanTri));
        _mt.Csdl.Sua(db => db.TaiKhoans.Single(t => t.MaTaiKhoan == _mt.Ma.QuanTri).MatKhauHash = "doi-o-the-khac");
        var cookieMoi = CookieHienTai(_mt.Ma.QuanTri);

        await NoiLaiAsync(mach, cookieMoi);
        await ChoAsync(() => _mt.Phien.NguoiDung?.DauPhien == ClaimsPhien.Doc(cookieMoi)!.Value.DauPhien);

        await _mt.Admin.MoKhoaTaiKhoanAsync(_mt.Ma.NguoiChoi);   // ghi quản trị không bị từ chối nhầm
        Assert.Empty(mach.Nav.CacLan);
    }

    [Fact]
    public async Task NoiLai_DauPhienKhongConHopLe_DangXuatMach()
    {
        var mach = await MoMachAsync(CookieHienTai(_mt.Ma.QuanTri));

        await NoiLaiAsync(mach, Cookie(_mt.Ma.QuanTri, "khong-hop-le"));
        await ChoAsync(() => !mach.DaXacThuc);

        Assert.False(_mt.Phien.DaDangNhap);
    }

    [Fact]
    public async Task NoiLai_TaiKhoanKhac_TaiLaiTrang()
    {
        var mach = await MoMachAsync(CookieHienTai(_mt.Ma.QuanTri));

        await NoiLaiAsync(mach, CookieHienTai(_mt.Ma.NguoiChoi));
        await ChoAsync(() => mach.Nav.CacLan.Count > 0);

        Assert.True(mach.Nav.CacLan.Single());
        Assert.Equal(_mt.Ma.QuanTri, _mt.Phien.NguoiDung?.MaTaiKhoan);
    }

    [Fact]
    public async Task NoiLai_KhongConCookie_BoPhien()
    {
        var mach = await MoMachAsync(CookieHienTai(_mt.Ma.QuanTri));

        await NoiLaiAsync(mach, new ClaimsPrincipal(new ClaimsIdentity()));
        await ChoAsync(() => !_mt.Phien.DaDangNhap);

        Assert.Empty(mach.Nav.CacLan);
    }

    [Fact]
    public async Task NoiLai_CsdlTrucTrac_GiuPhienVaGhiNhatKy()
    {
        bool matKetNoi = false;
        var mach = await MoMachAsync(CookieHienTai(_mt.Ma.QuanTri), new LoiKhiDocCsdl(() => matKetNoi));
        string dauPhienCu = _mt.Phien.NguoiDung!.DauPhien;
        _mt.Csdl.Sua(db => db.TaiKhoans.Single(t => t.MaTaiKhoan == _mt.Ma.QuanTri).MatKhauHash = "doi-o-the-khac");
        var cookieMoi = CookieHienTai(_mt.Ma.QuanTri);

        matKetNoi = true;
        await NoiLaiAsync(mach, cookieMoi);
        await ChoAsync(() => mach.NhatKy.CacMuc.Count > 0);

        Assert.Equal(LogLevel.Warning, Assert.Single(mach.NhatKy.CacMuc));
        Assert.Equal(dauPhienCu, _mt.Phien.NguoiDung?.DauPhien);   // lần kiểm tra định kỳ dựng lại sau
        Assert.Empty(mach.Nav.CacLan);
    }

    // ---------- Hỗ trợ ----------

    private sealed record Mach(XacThucMach XacThuc, NavThu Nav, NhatKyThu NhatKy)
    {
        public bool DaXacThuc => XacThuc.GetAuthenticationStateAsync().Result.User.Identity?.IsAuthenticated == true;
    }

    /// <summary>Mở mạch bằng <paramref name="cookie"/> và vẽ KhoiPhucPhien (chờ xong OnInitializedAsync).</summary>
    private async Task<Mach> MoMachAsync(ClaimsPrincipal cookie, IInterceptor? boChan = null)
    {
        var auth = boChan is null
            ? _mt.Auth
            : new AuthService(_mt.Csdl.TaoUowFactory(boChan), _mt.Phien, _mt.GioiHanDangNhap, _mt.GioiHanDoiEmail);
        var xacThuc = new XacThucMach(NullLoggerFactory.Instance, auth);
        var mach = new Mach(xacThuc, new NavThu(), new NhatKyThu());
        var renderer = new RendererThu(new ServiceCollection()
            .AddSingleton(_mt.Phien).AddSingleton(auth).AddSingleton<AuthenticationStateProvider>(xacThuc)
            .AddSingleton<NavigationManager>(mach.Nav).AddSingleton<ILogger<KhoiPhucPhien>>(mach.NhatKy)
            .BuildServiceProvider());
        _donDep.Add(xacThuc);
        _donDep.Add(renderer);
        xacThuc.SetAuthenticationState(Task.FromResult(new AuthenticationState(cookie)));
        await renderer.VeAsync<KhoiPhucPhien>();
        return mach;
    }

    // Như CircuitHost.SetCircuitUser khi nối lại: gọi từ luồng khác, không qua bộ điều phối của mạch.
    private static Task NoiLaiAsync(Mach mach, ClaimsPrincipal cookie)
        => Task.Run(() => mach.XacThuc.SetAuthenticationState(Task.FromResult(new AuthenticationState(cookie))));

    private static async Task ChoAsync(Func<bool> dieuKien)
    {
        for (var hetGio = DateTime.UtcNow.AddSeconds(10); !dieuKien(); await Task.Delay(20))
            if (DateTime.UtcNow > hetGio)
                throw new TimeoutException("Hết giờ chờ trình xử lý nối lại của KhoiPhucPhien.");
    }

    /// <summary>Cookie đăng nhập đúng với dòng tài khoản hiện tại trong CSDL.</summary>
    private ClaimsPrincipal CookieHienTai(int maTaiKhoan)
        => Cookie(maTaiKhoan,
            _mt.Csdl.Doc(db => AuthService.TinhDauPhien(db.TaiKhoans.Single(t => t.MaTaiKhoan == maTaiKhoan))));

    private static ClaimsPrincipal Cookie(int maTaiKhoan, string dauPhien)
        => ClaimsPhien.Tao(new TaiKhoanDTO { MaTaiKhoan = maTaiKhoan, DauPhien = dauPhien });

    /// <summary>Chỉ ghi lại các lần điều hướng; giá trị là forceLoad.</summary>
    private sealed class NavThu : NavigationManager
    {
        public List<bool> CacLan { get; } = [];

        public NavThu() => Initialize("http://localhost/", "http://localhost/quan-tri/tai-khoan");

        protected override void NavigateToCore(string uri, NavigationOptions options) => CacLan.Add(options.ForceLoad);
    }

    private sealed class NhatKyThu : ILogger<KhoiPhucPhien>
    {
        public List<LogLevel> CacMuc { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            lock (CacMuc)
                CacMuc.Add(logLevel);
        }
    }

    // BL0006: Renderer và RenderBatch là API dành cho chính Blazor; ở đây chỉ dùng để chạy vòng đời một component không
    // có giao diện mà không cần thư viện ngoài. Nâng Blazor mà lớp này vỡ thì sửa theo API mới.
#pragma warning disable BL0006
    /// <summary>Renderer tối thiểu: không vẽ gì, chỉ chạy vòng đời component trên bộ điều phối riêng.</summary>
    private sealed class RendererThu(IServiceProvider dichVu) : Renderer(dichVu, NullLoggerFactory.Instance)
    {
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        public Task VeAsync<T>() where T : IComponent
            => Dispatcher.InvokeAsync(()
                => RenderRootComponentAsync(AssignRootComponentId(InstantiateComponent(typeof(T)))));

        protected override void HandleException(Exception exception) => ExceptionDispatchInfo.Throw(exception);

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;
    }
#pragma warning restore BL0006
}
