using System.Globalization;
using System.Threading.RateLimiting;
using HoSoMat.AI;
using HoSoMat.AI.Llm;
using HoSoMat.BLL;
using HoSoMat.BLL.Services;
using HoSoMat.DAL;
using HoSoMat.DAL.Repositories;
using HoSoMat.DAL.Seed;
using HoSoMat.DTO;
using HoSoMat.Web;
using HoSoMat.Web.Components;
using HoSoMat.Web.Components.Chung;
using HoSoMat.Web.TroChoi;
using HoSoMat.Web.XacThuc;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

// Ngày giờ và số hiển thị theo kiểu Việt Nam ở mọi luồng (mạch Blazor chạy trên thread pool).
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("vi-VN");

var builder = WebApplication.CreateBuilder(args);
// Như bản desktop: ghi đè cấu hình bằng biến môi trường tiền tố HOSOMAT_, vd HOSOMAT_ConnectionStrings__HoSoMatDB.
builder.Configuration.AddEnvironmentVariables(prefix: "HOSOMAT_");
// Chỉ nhận yêu cầu gửi tới tên miền khai báo trong AllowedHosts (chặn Host giả mạo); chưa khai báo thì chỉ nhận chính
// máy này. Chạy công khai qua Cloudflare Tunnel: AllowedHosts = tên miền công khai (README mục 8).
if (string.IsNullOrWhiteSpace(builder.Configuration["AllowedHosts"]))
    builder.Configuration.AddInMemoryCollection([new("AllowedHosts", "localhost;127.0.0.1;[::1]")]);
// Chạy được như dịch vụ Windows (README mục 8); chạy thường (dotnet run, chạy tay) thì không có tác dụng.
builder.Services.AddWindowsService(o => o.ServiceName = "HoSoMat");

var chuoiKetNoi = builder.Configuration.GetConnectionString("HoSoMatDB");
if (string.IsNullOrWhiteSpace(chuoiKetNoi))
    chuoiKetNoi = "Server=localhost;Database=HoSoMatDB;Trusted_Connection=True;TrustServerCertificate=True";

var ketNoiAI = builder.Configuration.GetSection("AI").Get<CauHinhKetNoiAI>() ?? new CauHinhKetNoiAI();
ketNoiAI.AnthropicApiKey = null; // khóa Claude chỉ đọc từ biến môi trường ANTHROPIC_API_KEY
ketNoiAI.OllamaUrl = string.IsNullOrWhiteSpace(ketNoiAI.OllamaUrl) ? MacDinhAI.OllamaUrl : ketNoiAI.OllamaUrl.Trim();
if (ketNoiAI.OllamaKeepAlivePhut < 0) ketNoiAI.OllamaKeepAlivePhut = new CauHinhKetNoiAI().OllamaKeepAlivePhut;

// Mặc định ASP.NET Core ghi mọi câu SQL và mọi yêu cầu ở mức Information: chỉ giữ cảnh báo trở lên của hai khung này.
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning)
    .AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
// Dòng nhật ký console kèm ngày giờ; Logging:Console:FormatterOptions:TimestampFormat (nếu đặt) được ưu tiên.
builder.Logging.AddSimpleConsole(o => o.TimestampFormat ??= "yyyy-MM-dd HH:mm:ss ");

builder.Services.AddHoSoMatDAL(chuoiKetNoi)
    .AddHoSoMatBLL()
    .AddHoSoMatAI(ketNoiAI);

// Mỗi ô nhập gửi cả giá trị trong một tin SignalR (mặc định tối đa 32 KB): JSON bản nháp, bối cảnh vụ án hay ký ức
// dài của biên kịch vượt mức đó thì mạch bị ngắt.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(o => o.DetailedErrors = builder.Environment.IsDevelopment())
    .AddHubOptions(o => o.MaximumReceiveMessageSize = 512 * 1024);

// Khóa bảo vệ cookie đăng nhập và mã chống giả mạo. Tên ứng dụng cố định: chuyển thư mục cài đặt không làm mất phiên.
// BaoVeDuLieu:ThuMucKhoa: lưu khóa ở thư mục đó, mã hóa bằng DPAPI cấp máy nên đổi tài khoản chạy dịch vụ vẫn đọc được
// (thư mục chỉ cấp quyền cho tài khoản dịch vụ, README mục 8). Bỏ trống: ASP.NET lưu trong hồ sơ tài khoản đang chạy.
var baoVeDuLieu = builder.Services.AddDataProtection().SetApplicationName("HoSoMat");
var thuMucKhoa = builder.Configuration["BaoVeDuLieu:ThuMucKhoa"];
if (!string.IsNullOrWhiteSpace(thuMucKhoa))
{
    baoVeDuLieu.PersistKeysToFileSystem(new DirectoryInfo(thuMucKhoa));
    if (OperatingSystem.IsWindows())
        baoVeDuLieu.ProtectKeysWithDpapi(protectToLocalMachine: true);
}

// Đăng nhập bằng cookie. Mỗi yêu cầu HTTP dựng lại phiên từ CSDL (XacThucCookie), mỗi mạch Blazor dựng lại phiên
// khi mở (Components/KhoiPhucPhien) và kiểm tra lại mỗi phút (XacThucMach).
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "HoSoMat.DangNhap";
        o.LoginPath = DuongDan.DangNhap;
        o.LogoutPath = DuongDan.DangXuat;
        o.AccessDeniedPath = "/";
        o.ExpireTimeSpan = TimeSpan.FromDays(7);
        o.SlidingExpiration = true;
        o.Events.OnValidatePrincipal = XacThucCookie.KiemTraAsync;
    });
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<AuthenticationStateProvider, XacThucMach>();
builder.Services.AddScoped<HopThoai>();
builder.Services.AddScoped<GoiYDangCho>();

// Chặn dò mật khẩu và tạo tài khoản hàng loạt: mỗi nguồn (IPv4, khối IPv6 /64) tối đa 10 lần gửi biểu mẫu tài khoản
// mỗi phút; đăng xuất không tính.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Bộ giới hạn được nhớ theo khóa phân vùng: khóa của hai nhánh phải khác nhau, nếu không yêu cầu không bị giới
    // hạn sẽ dùng lại bộ đếm của nhánh kia.
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        HttpMethods.IsPost(ctx.Request.Method) && ctx.Request.Path.StartsWithSegments(DuongDan.TaiKhoan)
                                               && !ctx.Request.Path.StartsWithSegments(DuongDan.DangXuat)
            ? RateLimitPartition.GetFixedWindowLimiter("ip:" + NguonYeuCau.Khoa(ctx.Connection.RemoteIpAddress),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) })
            : RateLimitPartition.GetNoLimiter("khong-gioi-han"));
    o.OnRejected = (ctx, ct) =>
    {
        ctx.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        return new ValueTask(ctx.HttpContext.Response.WriteAsync(
            "Bạn gửi quá nhiều yêu cầu. Hãy thử lại sau một phút.", ct));
    };
});

// Chạy sau proxy trên cùng máy (Cloudflare Tunnel): lấy IP thật của người dùng và biết yêu cầu gốc là HTTPS.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);

var app = builder.Build();

await KhoiTaoCsdlAsync(app);

app.UseForwardedHeaders();
if (app.Environment.IsDevelopment())
{
    // Development (dotnet run) chỉ phục vụ chính máy này: tài khoản mẫu còn mật khẩu công khai và lỗi hiện chi tiết.
    // Lỡ trỏ đường hầm Cloudflare vào bản Development thì người ngoài (IP thật nhờ forwarded headers) vẫn bị chặn.
    app.Use(async (ctx, tiepTheo) =>
    {
        if (NguonYeuCau.LaMayNay(ctx.Connection.RemoteIpAddress))
            await tiepTheo(ctx);
        else
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
    });
}
else
{
    app.UseExceptionHandler(DuongDan.Loi, createScopeForErrors: true);
}
// URL không khớp endpoint nào trả 404 rỗng (yêu cầu trực tiếp không vào được Router component), nên dựng lại pipeline
// vào trang /khong-tim-thay để hiện thông báo mà vẫn giữ mã 404. Đặt sau cổng Development ở trên nên 403 của cổng đó
// không bị biến thành trang này. Scope mới cho lần render lại, như createScopeForErrors của trình xử lý ngoại lệ.
app.UseStatusCodePagesWithReExecute(DuongDan.KhongTimThay, createScopeForStatusCodePages: true);
app.UseStaticFiles();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

/// <summary>
/// Tạo/cập nhật lược đồ và nạp dữ liệu mẫu trước khi nhận yêu cầu. Ngoài môi trường Development (chạy công khai), tài
/// khoản mặc định còn mật khẩu công khai được đổi mật khẩu: quản trị lấy từ cấu hình TaiKhoanMau:QuanTri (bắt buộc),
/// hai tài khoản kia lấy từ TaiKhoanMau:BienKich / TaiKhoanMau:NguoiChoi hoặc nhận mật khẩu ngẫu nhiên.
/// </summary>
static async Task KhoiTaoCsdlAsync(WebApplication app)
{
    await HoSoMatDbInitializer.KhoiTaoAsync(app.Services.GetRequiredService<IDbContextFactory<HoSoMatDbContext>>());
    if (app.Environment.IsDevelopment())
        return;

    var cauHinh = app.Configuration.GetSection("TaiKhoanMau");
    var matKhau = new Dictionary<string, string?>
    {
        [DuLieuMau.TenDangNhapQuanTri] = cauHinh["QuanTri"],
        [DuLieuMau.TenDangNhapBienKich] = cauHinh["BienKich"],
        [DuLieuMau.TenDangNhapNguoiChoi] = cauHinh["NguoiChoi"],
    };
    try
    {
        var daDoi = await BaoVeTaiKhoanMau.DoiMatKhauCongKhaiAsync(
            app.Services.GetRequiredService<IUnitOfWorkFactory>(), matKhau);
        foreach (var moTa in daDoi)
            app.Logger.LogWarning("Tài khoản mẫu {MoTa}", moTa);
    }
    catch (InvalidOperationException ex)
    {
        app.Logger.LogCritical("{Loi} Đặt mật khẩu bằng biến môi trường HOSOMAT_TaiKhoanMau__QuanTri (hoặc __BienKich, __NguoiChoi).", ex.Message);
        throw;
    }
}

/// <summary>Để dự án kiểm thử dựng ứng dụng bằng WebApplicationFactory&lt;Program&gt;.</summary>
public partial class Program;
