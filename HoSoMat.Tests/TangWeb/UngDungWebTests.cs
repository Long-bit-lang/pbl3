using System.Net;
using System.Xml.Linq;
using HoSoMat.DAL.Seed;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;
using HoSoMat.Web;
using HoSoMat.Web.XacThuc;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace HoSoMat.Tests.TangWeb;

/// <summary>Đăng nhập, cookie và các lớp bảo vệ của ứng dụng web, kiểm tra qua HTTP như trình duyệt.</summary>
public class UngDungWebTests
{
    private const string TrangDangNhap = "/tai-khoan/dang-nhap";

    [Fact]
    public async Task ChuaDangNhap_MoSanh_ChuyenDenDangNhapKemDiaChiQuayLai()
    {
        await using var app = new UngDungWebThu();

        var dich = (await app.TaoTrinhDuyet().GetAsync("/")).DichChuyenHuong();

        Assert.Equal(TrangDangNhap, dich?.AbsolutePath);
        Assert.Equal("?ReturnUrl=%2F", dich?.Query);
    }

    [Fact]
    public async Task DangNhapDung_NhanCookie_VeDiaChiQuayLai_VaoDuocSanh()
    {
        await using var app = new UngDungWebThu();
        var trinhDuyet = app.TaoTrinhDuyet();

        var phanHoi = await trinhDuyet.DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi,
            TrangDangNhap + "?ReturnUrl=%2Fvu-an%2F1%3Fx%3D2");

        Assert.True(phanHoi.DatCookie(TrinhDuyetThu.CookieDangNhap));
        Assert.Equal(new Uri("http://localhost/vu-an/1?x=2"), phanHoi.DichChuyenHuong());
        var sanh = await trinhDuyet.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, sanh.StatusCode);
        Assert.Contains("<!--Blazor:", await sanh.Content.ReadAsStringAsync()); // trang chạy tương tác trong mạch Blazor
    }

    [Fact]
    public async Task DangNhapSai_HienLoi_KhongCapCookie()
    {
        await using var app = new UngDungWebThu();

        var phanHoi = await app.TaoTrinhDuyet().DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, "SaiMatKhau@1");

        Assert.Equal(HttpStatusCode.OK, phanHoi.StatusCode);
        Assert.Contains("Tên đăng nhập hoặc mật khẩu không đúng.",
            WebUtility.HtmlDecode(await phanHoi.Content.ReadAsStringAsync()));
        Assert.False(phanHoi.DatCookie(TrinhDuyetThu.CookieDangNhap));
    }

    [Fact]
    public async Task DangNhap_DiaChiQuayLaiSangTrangKhac_VeTrangChu()
    {
        await using var app = new UngDungWebThu();

        var phanHoi = await app.TaoTrinhDuyet().DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi,
            DuLieuMau.MatKhauNguoiChoi, TrangDangNhap + "?ReturnUrl=" + Uri.EscapeDataString("//evil.example/"));

        Assert.Equal(new Uri("http://localhost/"), phanHoi.DichChuyenHuong());
    }

    [Theory]
    [InlineData("/", "/")]
    [InlineData("/vu-an/1?tab=2#a", "/vu-an/1?tab=2#a")]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("vu-an/1", "/")]
    [InlineData("//evil.example", "/")]
    [InlineData("/\\evil.example", "/")]
    [InlineData("https://evil.example/", "/")]
    [InlineData("/\t/evil.example", "/")]
    [InlineData("/\r\n/evil.example", "/")]
    public void NoiBo_ChiNhanDuongDanTrongTrang(string? diaChi, string ketQua)
        => Assert.Equal(ketQua, DuongDan.NoiBo(diaChi));

    [Theory]
    [InlineData("khoa")]
    [InlineData("doi-mat-khau")]
    [InlineData("doi-vai-tro")]
    public async Task ThuHoiPhienSauKhiDangNhap_CookieBiTuChoiVaXoa(string cach)
    {
        await using var app = new UngDungWebThu();
        var trinhDuyet = app.TaoTrinhDuyet();
        await trinhDuyet.DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi);
        Assert.Equal(HttpStatusCode.OK, (await trinhDuyet.GetAsync("/")).StatusCode);

        app.Csdl.Sua(db =>
        {
            var taiKhoan = db.TaiKhoans.Single(t => t.TenDangNhap == DuLieuMau.TenDangNhapNguoiChoi);
            switch (cach)
            {
                case "khoa": taiKhoan.TrangThai = false; break;
                case "doi-mat-khau": taiKhoan.MatKhauHash = CsdlKiemThu.MatKhauBam; break;
                default: taiKhoan.MaVaiTro = db.VaiTros.Single(v => v.TenVaiTro == VaiTroTen.BienKich).MaVaiTro; break;
            }
        });
        var phanHoi = await trinhDuyet.GetAsync("/");

        Assert.Equal(TrangDangNhap, phanHoi.DichChuyenHuong()?.AbsolutePath);
        Assert.True(phanHoi.XoaCookie(TrinhDuyetThu.CookieDangNhap));
    }

    [Fact]
    public async Task DangXuat_XoaCookie_SanhLaiYeuCauDangNhap()
    {
        await using var app = new UngDungWebThu();
        var trinhDuyet = app.TaoTrinhDuyet();
        Assert.True((await trinhDuyet.DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi))
            .DatCookie(TrinhDuyetThu.CookieDangNhap));
        Assert.Equal(HttpStatusCode.OK, (await trinhDuyet.GetAsync("/")).StatusCode);

        var phanHoi = await trinhDuyet.GuiBieuMauAsync("/tai-khoan/dang-xuat");

        Assert.True(phanHoi.XoaCookie(TrinhDuyetThu.CookieDangNhap));
        Assert.Equal(TrangDangNhap, (await trinhDuyet.GetAsync("/")).DichChuyenHuong()?.AbsolutePath);
    }

    [Fact]
    public async Task DangKy_ChuyenVeDangNhapKemThongBao_RoiDangNhapDuoc()
    {
        await using var app = new UngDungWebThu();
        var trinhDuyet = app.TaoTrinhDuyet();

        var phanHoi = await trinhDuyet.GuiBieuMauAsync("/tai-khoan/dang-ky",
            ("NhapLieu.TenDangNhap", "thamtu_moi"), ("NhapLieu.HoTen", "Thám Tử Mới"),
            ("NhapLieu.MatKhau", "MatKhau@123"), ("NhapLieu.XacNhanMatKhau", "MatKhau@123"));

        const string trangSauDangKy = TrangDangNhap + "?da-dang-ky=true&ten=thamtu_moi";
        Assert.Equal(trangSauDangKy, phanHoi.DichChuyenHuong()?.PathAndQuery);
        var html = WebUtility.HtmlDecode(await trinhDuyet.GetStringAsync(trangSauDangKy));
        Assert.Contains("Đăng ký thành công", html);
        Assert.Contains("value=\"thamtu_moi\"", html); // điền sẵn tên đăng nhập
        Assert.True((await trinhDuyet.DangNhapAsync("thamtu_moi", "MatKhau@123"))
            .DatCookie(TrinhDuyetThu.CookieDangNhap));
    }

    [Fact]
    public async Task GuiBieuMauKhongCoMaChongGiaMao_BiTuChoi()
    {
        await using var app = new UngDungWebThu();

        var phanHoi = await app.TaoTrinhDuyet().PostAsync(TrangDangNhap, new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["_handler"] = "dang-nhap",
                ["NhapLieu.TenDangNhap"] = DuLieuMau.TenDangNhapNguoiChoi,
                ["NhapLieu.MatKhau"] = DuLieuMau.MatKhauNguoiChoi,
            }));

        Assert.Equal(HttpStatusCode.BadRequest, phanHoi.StatusCode);
        Assert.False(phanHoi.DatCookie(TrinhDuyetThu.CookieDangNhap));
    }

    [Fact]
    public async Task GuiBieuMauTaiKhoanQuaNhieu_BiChanTamThoi_XemTrangVanDuoc()
    {
        await using var app = new UngDungWebThu();
        var trinhDuyet = app.TaoTrinhDuyet();
        var bieuMauRong = new Dictionary<string, string>();

        for (var i = 0; i < 10; i++)
            Assert.NotEqual(HttpStatusCode.TooManyRequests,
                (await trinhDuyet.PostAsync(TrangDangNhap, new FormUrlEncodedContent(bieuMauRong))).StatusCode);
        var phanHoi = await trinhDuyet.PostAsync(TrangDangNhap, new FormUrlEncodedContent(bieuMauRong));

        Assert.Equal(HttpStatusCode.TooManyRequests, phanHoi.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await trinhDuyet.GetAsync(TrangDangNhap)).StatusCode);
    }

    [Fact]
    public async Task GioiHanGuiBieuMau_TheoTungNguon_IPv6TinhCaKhoi64()
    {
        // Production: bản Development chặn mọi yêu cầu không đến từ chính máy chủ.
        await using var app = new UngDungWebThu(Environments.Production, "QuanTriMoi@2026");
        var trinhDuyet = app.TaoTrinhDuyet();

        for (var i = 1; i <= 10; i++)
            Assert.NotEqual(HttpStatusCode.TooManyRequests, await GuiBieuMauRongAsync(trinhDuyet, $"2001:db8:0:1::{i}"));

        Assert.Equal(HttpStatusCode.TooManyRequests, await GuiBieuMauRongAsync(trinhDuyet, "2001:db8:0:1:ffff::9"));
        Assert.NotEqual(HttpStatusCode.TooManyRequests, await GuiBieuMauRongAsync(trinhDuyet, "203.0.113.7"));
    }

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("2001:db8:0:1::5", "20010DB800000001/64")]
    [InlineData("2001:db8:0:1:ffff::9", "20010DB800000001/64")]
    public void NguonYeuCau_IPv4TheoDiaChi_IPv6TheoKhoi64(string diaChi, string khoa)
        => Assert.Equal(khoa, NguonYeuCau.Khoa(IPAddress.Parse(diaChi)));

    [Fact]
    public async Task Development_ChiPhucVuChinhMayNay()
    {
        await using var app = new UngDungWebThu();
        var trinhDuyet = app.TaoTrinhDuyet();

        Assert.Equal(HttpStatusCode.Forbidden, (await GetTuAsync(trinhDuyet, "203.0.113.9")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await GetTuAsync(trinhDuyet, "127.0.0.1")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await GetTuAsync(trinhDuyet, "::1")).StatusCode);
    }

    [Fact]
    public async Task DangNhapSai5Lan_ChiKhoaNguonDoChuKhongKhoaChuTaiKhoan()
    {
        await using var app = new UngDungWebThu();
        var keLa = app.TaoTrinhDuyet();
        keLa.DefaultRequestHeaders.Add("X-Forwarded-For", "127.0.0.1");
        var chuTaiKhoan = app.TaoTrinhDuyet();
        chuTaiKhoan.DefaultRequestHeaders.Add("X-Forwarded-For", "::1");

        for (var i = 0; i < 4; i++)
            await keLa.DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, "SaiMatKhau@1");
        var lan5 = await keLa.DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, "SaiMatKhau@1");

        Assert.Contains("tạm khóa", WebUtility.HtmlDecode(await lan5.Content.ReadAsStringAsync()));
        Assert.False((await keLa.DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi))
            .DatCookie(TrinhDuyetThu.CookieDangNhap));
        Assert.True((await chuTaiKhoan.DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi))
            .DatCookie(TrinhDuyetThu.CookieDangNhap));
    }

    [Fact]
    public async Task DangNhapSai_KhongTraLaiMatKhauTrongTrang()
    {
        await using var app = new UngDungWebThu();

        var phanHoi = await app.TaoTrinhDuyet().DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, "MatKhauBiMat@9");

        Assert.DoesNotContain("MatKhauBiMat@9", await phanHoi.Content.ReadAsStringAsync());
    }

    private static async Task<HttpStatusCode> GuiBieuMauRongAsync(HttpClient trinhDuyet, string ip)
    {
        using var yeuCau = new HttpRequestMessage(HttpMethod.Post, TrangDangNhap)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>()),
        };
        yeuCau.Headers.Add("X-Forwarded-For", ip);
        return (await trinhDuyet.SendAsync(yeuCau)).StatusCode;
    }

    private static Task<HttpResponseMessage> GetTuAsync(HttpClient trinhDuyet, string ip)
    {
        var yeuCau = new HttpRequestMessage(HttpMethod.Get, TrangDangNhap);
        yeuCau.Headers.Add("X-Forwarded-For", ip);
        return trinhDuyet.SendAsync(yeuCau);
    }

    [Fact]
    public async Task ChayCongKhai_ChuaCauHinhMatKhauQuanTri_KhongKhoiDong()
    {
        await using var app = new UngDungWebThu(Environments.Production);

        var loi = Assert.ThrowsAny<Exception>(() => app.TaoTrinhDuyet());

        Assert.Contains("TaiKhoanMau:QuanTri", loi.ToString());
    }

    [Fact]
    public async Task ChayCongKhai_TaiKhoanMauKhongConDungMatKhauCongKhai()
    {
        const string matKhauMoi = "QuanTriMoi@2026";
        await using var app = new UngDungWebThu(Environments.Production, matKhauMoi);
        var trinhDuyet = app.TaoTrinhDuyet();

        Assert.False((await trinhDuyet.DangNhapAsync(DuLieuMau.TenDangNhapQuanTri, DuLieuMau.MatKhauQuanTri))
            .DatCookie(TrinhDuyetThu.CookieDangNhap));
        Assert.False((await trinhDuyet.DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi))
            .DatCookie(TrinhDuyetThu.CookieDangNhap));
        Assert.True((await trinhDuyet.DangNhapAsync(DuLieuMau.TenDangNhapQuanTri, matKhauMoi))
            .DatCookie(TrinhDuyetThu.CookieDangNhap));
    }

    // ---------- Tên miền được phép, khóa bảo vệ cookie ----------

    [Fact]
    public async Task ChuaKhaiBaoTenMien_ChiNhanTenCuaChinhMayNay()
    {
        await using var app = new UngDungWebThu();
        var trinhDuyet = app.TaoTrinhDuyet();

        Assert.Equal(HttpStatusCode.BadRequest, await MoVoiTenMienAsync(trinhDuyet, "hosomat.example"));
        foreach (var ten in new[] { "localhost:5000", "127.0.0.1", "[::1]:5080" })
            Assert.Equal(HttpStatusCode.OK, await MoVoiTenMienAsync(trinhDuyet, ten));
    }

    [Fact]
    public async Task DaKhaiBaoTenMien_ChiNhanTenMienDo()
    {
        await using var app = new UngDungWebThu(Environments.Production, "QuanTriMoi@2026",
            new Dictionary<string, string?> { ["AllowedHosts"] = "hosomat.example" });
        var trinhDuyet = app.TaoTrinhDuyet();

        Assert.Equal(HttpStatusCode.OK, await MoVoiTenMienAsync(trinhDuyet, "hosomat.example"));
        Assert.Equal(HttpStatusCode.BadRequest, await MoVoiTenMienAsync(trinhDuyet, "localhost"));
    }

    [Fact]
    public async Task KhoaBaoVe_LuuOThuMucCauHinh_MaHoaTrenDia_DungLaiSauKhoiDongLai()
    {
        var thuMuc = Directory.CreateTempSubdirectory("hosomat-khoa-");
        try
        {
            var caiDat = new Dictionary<string, string?> { ["BaoVeDuLieu:ThuMucKhoa"] = thuMuc.FullName };
            string banMa;
            await using (var app = new UngDungWebThu(caiDat: caiDat))
            {
                Assert.Equal("HoSoMat",
                    app.Services.GetRequiredService<IOptions<DataProtectionOptions>>().Value.ApplicationDiscriminator);
                banMa = BoBaoVe(app).Protect("phiên đăng nhập");
            }

            var khoa = File.ReadAllText(Assert.Single(thuMuc.GetFiles("key-*.xml")).FullName);
            if (OperatingSystem.IsWindows())
            {
                Assert.Contains("DpapiXmlDecryptor", khoa);
                // DPAPI cấp máy, không theo người dùng: dịch vụ mới đọc được khóa mà quản trị viên tạo lúc chạy tay
                // (README mục 8). Khối DPAPI ghi cờ ở byte 40 (dwFlags); CRYPTPROTECT_LOCAL_MACHINE = 4.
                var khoiDpapi = Convert.FromBase64String(XElement.Parse(khoa).Descendants("value").Single().Value);
                Assert.Equal(4u, BitConverter.ToUInt32(khoiDpapi, 40) & 4u);
            }
            await using var khoiDongLai = new UngDungWebThu(caiDat: caiDat);
            Assert.Equal("phiên đăng nhập", BoBaoVe(khoiDongLai).Unprotect(banMa));
        }
        finally
        {
            thuMuc.Delete(recursive: true);
        }

        static IDataProtector BoBaoVe(UngDungWebThu app)
            => app.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("kiem-thu");
    }

    private static async Task<HttpStatusCode> MoVoiTenMienAsync(HttpClient trinhDuyet, string tenMien)
    {
        using var yeuCau = new HttpRequestMessage(HttpMethod.Get, TrangDangNhap);
        yeuCau.Headers.Host = tenMien;
        return (await trinhDuyet.SendAsync(yeuCau)).StatusCode;
    }

    // ---------- Hồ sơ, đổi mật khẩu ----------

    [Theory]
    [InlineData("/ho-so")]
    [InlineData("/tai-khoan/doi-mat-khau")]
    public async Task ChuaDangNhap_MoHoSoHayDoiMatKhau_ChuyenDenDangNhap(string duongDan)
    {
        await using var app = new UngDungWebThu();

        var dich = (await app.TaoTrinhDuyet().GetAsync(duongDan)).DichChuyenHuong();

        Assert.Equal(TrangDangNhap, dich?.AbsolutePath);
        Assert.Equal("?ReturnUrl=" + Uri.EscapeDataString(duongDan), dich?.Query);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DoiMatKhau_CapLaiCookieGiuGhiNho_CookieCuHetHieuLuc(bool ghiNho)
    {
        await using var app = new UngDungWebThu();
        var trinhDuyet = app.TaoTrinhDuyet();
        var cookieCu = CookieDangNhap(await trinhDuyet.GuiBieuMauAsync(TrangDangNhap,
            ("NhapLieu.TenDangNhap", DuLieuMau.TenDangNhapNguoiChoi), ("NhapLieu.MatKhau", DuLieuMau.MatKhauNguoiChoi),
            ("NhapLieu.GhiNho", ghiNho ? "true" : "false")));

        var phanHoi = await trinhDuyet.GuiBieuMauAsync(DuongDan.DoiMatKhau, ("NhapLieu.MatKhauCu", DuLieuMau.MatKhauNguoiChoi),
            ("NhapLieu.MatKhauMoi", "MatKhauMoi@1"), ("NhapLieu.XacNhan", "MatKhauMoi@1"));

        Assert.Equal("/ho-so?da-doi-mat-khau=true", phanHoi.DichChuyenHuong()?.PathAndQuery);
        Assert.Equal(ghiNho, CookieDangNhap(phanHoi, giuThuocTinh: true).Contains("expires=", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(HttpStatusCode.OK, (await trinhDuyet.GetAsync("/")).StatusCode); // trình duyệt này vẫn đăng nhập

        var noiKhac = app.CreateClient(new() { AllowAutoRedirect = false, HandleCookies = false });
        noiKhac.DefaultRequestHeaders.Add("Cookie", cookieCu);
        Assert.Equal(TrangDangNhap, (await noiKhac.GetAsync("/")).DichChuyenHuong()?.AbsolutePath);
        Assert.True((await app.TaoTrinhDuyet().DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, "MatKhauMoi@1"))
            .DatCookie(TrinhDuyetThu.CookieDangNhap));
    }

    [Fact]
    public async Task DoiMatKhau_SaiMatKhauHienTai_BaoLoiKhongDoiCookieKhongTraLaiMatKhau()
    {
        await using var app = new UngDungWebThu();
        var trinhDuyet = app.TaoTrinhDuyet();
        await trinhDuyet.DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi);

        var phanHoi = await trinhDuyet.GuiBieuMauAsync(DuongDan.DoiMatKhau, ("NhapLieu.MatKhauCu", "SaiMatKhau@9"),
            ("NhapLieu.MatKhauMoi", "MatKhauMoi@1"), ("NhapLieu.XacNhan", "MatKhauMoi@1"));

        var html = WebUtility.HtmlDecode(await phanHoi.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, phanHoi.StatusCode);
        Assert.Contains("Mật khẩu hiện tại không đúng.", html);
        Assert.DoesNotContain("SaiMatKhau@9", html);
        Assert.DoesNotContain("MatKhauMoi@1", html);
        Assert.False(phanHoi.DatCookie(TrinhDuyetThu.CookieDangNhap));
        Assert.Equal(HttpStatusCode.OK, (await trinhDuyet.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task DoiMatKhau_SaiMatKhauHienTai5Lan_KhoaNguonDo()
    {
        await using var app = new UngDungWebThu();
        var trinhDuyet = app.TaoTrinhDuyet();
        await trinhDuyet.DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi);
        Task<HttpResponseMessage> DoiAsync(string matKhauCu) => trinhDuyet.GuiBieuMauAsync(DuongDan.DoiMatKhau,
            ("NhapLieu.MatKhauCu", matKhauCu), ("NhapLieu.MatKhauMoi", "MatKhauMoi@1"), ("NhapLieu.XacNhan", "MatKhauMoi@1"));

        for (var i = 0; i < 4; i++)
            await DoiAsync("SaiMatKhau@9");
        var lan5 = await DoiAsync("SaiMatKhau@9");
        var lan6 = await DoiAsync(DuLieuMau.MatKhauNguoiChoi);

        Assert.Contains("tạm khóa 15 phút", WebUtility.HtmlDecode(await lan5.Content.ReadAsStringAsync()));
        Assert.Contains("Thử lại sau", WebUtility.HtmlDecode(await lan6.Content.ReadAsStringAsync()));
        Assert.False(lan6.DatCookie(TrinhDuyetThu.CookieDangNhap)); // mật khẩu không đổi
    }

    [Fact]
    public async Task DaDangNhap_VuaDangKyTaiKhoanKhac_HienThongBaoRoiDangNhapSangTaiKhoanMoi()
    {
        await using var app = new UngDungWebThu();
        var trinhDuyet = app.TaoTrinhDuyet();
        await trinhDuyet.DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi);

        var trangSauDangKy = (await trinhDuyet.GuiBieuMauAsync("/tai-khoan/dang-ky",
            ("NhapLieu.TenDangNhap", "thamtu_hai"), ("NhapLieu.HoTen", "Thám Tử Hai"),
            ("NhapLieu.MatKhau", "MatKhau@123"), ("NhapLieu.XacNhanMatKhau", "MatKhau@123"))).DichChuyenHuong()!.PathAndQuery;

        Assert.Contains("Đăng ký thành công", WebUtility.HtmlDecode(await trinhDuyet.GetStringAsync(trangSauDangKy)));
        var dangNhap = await trinhDuyet.DangNhapAsync("thamtu_hai", "MatKhau@123", trangSauDangKy);
        Assert.Equal("/", dangNhap.DichChuyenHuong()?.PathAndQuery);
        Assert.True(dangNhap.DatCookie(TrinhDuyetThu.CookieDangNhap));
    }

    [Fact]
    public async Task DaDangNhap_MoTrangDangNhap_VaoThangDiaChiQuayLai()
    {
        await using var app = new UngDungWebThu();
        var trinhDuyet = app.TaoTrinhDuyet();
        await trinhDuyet.DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi);

        Assert.Equal("/lich-su", (await trinhDuyet.GetAsync(TrangDangNhap + "?ReturnUrl=%2Flich-su")).DichChuyenHuong()?.PathAndQuery);
        Assert.Equal("/", (await trinhDuyet.GetAsync(TrangDangNhap + "?ReturnUrl=%2F%2Fevil.example")).DichChuyenHuong()?.PathAndQuery);
    }

    /// <summary>Cookie đăng nhập mà phản hồi đặt: "tên=giá trị" (gửi lại được), hoặc cả dòng Set-Cookie.</summary>
    private static string CookieDangNhap(HttpResponseMessage phanHoi, bool giuThuocTinh = false)
    {
        var dong = Assert.Single(phanHoi.Headers.GetValues("Set-Cookie"),
            c => c.StartsWith(TrinhDuyetThu.CookieDangNhap + "=", StringComparison.Ordinal));
        return giuThuocTinh ? dong : dong.Split(';')[0];
    }
}
