using System.Net;
using System.Text.RegularExpressions;
using HoSoMat.DAL;
using HoSoMat.Tests.HoTroKiemThu;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace HoSoMat.Tests.TangWeb;

/// <summary>
/// Ứng dụng web chạy trong bộ nhớ (TestServer) trên CSDL SQLite có dữ liệu mẫu của riêng nó. Mỗi test tạo một ứng
/// dụng mới để không dùng chung CSDL hay bộ đếm giới hạn tần suất.
/// </summary>
public sealed class UngDungWebThu(string moiTruong = "Development", string? matKhauQuanTri = null,
    IReadOnlyDictionary<string, string?>? caiDat = null) : WebApplicationFactory<Program>
{
    public CsdlKiemThu Csdl { get; } = CsdlKiemThu.CoDuLieuMau();

    /// <summary>Trình duyệt giả: giữ cookie, không tự đi theo chuyển hướng (để kiểm tra đích chuyển hướng).</summary>
    public HttpClient TaoTrinhDuyet()
        => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(moiTruong);
        // Program.cs đọc AllowedHosts và BaoVeDuLieu:ThuMucKhoa trước builder.Build(): UseSetting đến kịp lúc đó,
        // còn ConfigureAppConfiguration bên dưới chỉ áp dụng khi Build.
        foreach (var (khoa, giaTri) in caiDat ?? new Dictionary<string, string?>())
            builder.UseSetting(khoa, giaTri);
        // Ghi đè mọi nguồn cấu hình (kể cả biến môi trường HOSOMAT_TaiKhoanMau__* của máy chạy test): rỗng = chưa
        // cấu hình, nên kết quả test không phụ thuộc máy.
        builder.ConfigureAppConfiguration((_, cauHinh) => cauHinh.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["TaiKhoanMau:QuanTri"] = matKhauQuanTri ?? "",
            ["TaiKhoanMau:BienKich"] = "",
            ["TaiKhoanMau:NguoiChoi"] = "",
        }));
        builder.ConfigureTestServices(s =>
        {
            s.RemoveAll<IDbContextFactory<HoSoMatDbContext>>();
            s.AddSingleton(Csdl.Factory);
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        Csdl.Dispose();
    }
}

internal static partial class TrinhDuyetThu
{
    public const string CookieDangNhap = "HoSoMat.DangNhap";

    /// <summary>
    /// Mở trang có biểu mẫu rồi gửi như trình duyệt: giữ các ô ẩn (mã chống giả mạo, tên biểu mẫu) và điền
    /// <paramref name="truong"/>. Biểu mẫu Blazor không có action nên gửi về đúng địa chỉ trang (kể cả query).
    /// </summary>
    public static async Task<HttpResponseMessage> GuiBieuMauAsync(this HttpClient trinhDuyet, string duongDan,
        params (string Ten, string GiaTri)[] truong)
    {
        var html = await trinhDuyet.GetStringAsync(duongDan);
        var duLieu = new Dictionary<string, string>();
        foreach (Match the in TheInputAn().Matches(html))
            duLieu[ThuocTinh(the.Value, "name")] = WebUtility.HtmlDecode(ThuocTinh(the.Value, "value"));
        foreach (var (ten, giaTri) in truong)
            duLieu[ten] = giaTri;
        return await trinhDuyet.PostAsync(duongDan, new FormUrlEncodedContent(duLieu));
    }

    public static Task<HttpResponseMessage> DangNhapAsync(this HttpClient trinhDuyet, string tenDangNhap,
        string matKhau, string duongDan = "/tai-khoan/dang-nhap")
        => trinhDuyet.GuiBieuMauAsync(duongDan, ("NhapLieu.TenDangNhap", tenDangNhap), ("NhapLieu.MatKhau", matKhau));

    /// <summary>Đích chuyển hướng (tuyệt đối); null nếu phản hồi không phải chuyển hướng.</summary>
    public static Uri? DichChuyenHuong(this HttpResponseMessage phanHoi)
        => phanHoi.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found && phanHoi.Headers.Location is { } dich
            ? new Uri(new Uri("http://localhost/"), dich)
            : null;

    public static bool DatCookie(this HttpResponseMessage phanHoi, string ten)
        => phanHoi.Headers.TryGetValues("Set-Cookie", out var cacCookie)
           && cacCookie.Any(c => c.StartsWith(ten + "=", StringComparison.Ordinal) && !c.StartsWith(ten + "=;"));

    public static bool XoaCookie(this HttpResponseMessage phanHoi, string ten)
        => phanHoi.Headers.TryGetValues("Set-Cookie", out var cacCookie)
           && cacCookie.Any(c => c.StartsWith(ten + "=;", StringComparison.Ordinal));

    private static string ThuocTinh(string the, string ten)
        => Regex.Match(the, $"\\b{ten}=\"([^\"]*)\"").Groups[1].Value;

    [GeneratedRegex("<input[^>]*type=\"hidden\"[^>]*>")]
    private static partial Regex TheInputAn();
}
