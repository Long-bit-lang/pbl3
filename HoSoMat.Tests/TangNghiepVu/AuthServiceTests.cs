using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.Tests.TangNghiepVu;

public sealed class AuthServiceTests : IDisposable
{
    private const string SaiThongTin = "Tên đăng nhập hoặc mật khẩu không đúng.";
    private const string Ten = "tham_tu";
    private readonly MoiTruongKiemThu _mt = new();

    public void Dispose() => _mt.Dispose();

    private DAL.Entities.TaiKhoan DocTaiKhoan(string ten = Ten)
        => _mt.Csdl.Doc(db => db.TaiKhoans.Single(t => t.TenDangNhap == ten));

    private Task<NghiepVuException> DangNhapLoi(string matKhau, string ten = Ten, string? nguon = null)
        => Assert.ThrowsAsync<NghiepVuException>(() => _mt.Auth.DangNhapAsync(ten, matKhau, nguon));

    private void SuaTaiKhoan(Action<DAL.Entities.TaiKhoan> sua)
        => _mt.Csdl.Sua(db => sua(db.TaiKhoans.Single(t => t.TenDangNhap == Ten)));

    private static DangKyDTO DangKy(string ten = "nguoi_moi", string? email = "moi@hosomat.vn") => new()
    {
        TenDangNhap = ten,
        MatKhau = "MatKhau@123",
        XacNhanMatKhau = "MatKhau@123",
        HoTen = "  Người   Mới ",
        Email = email
    };

    // ---------- Đăng nhập ----------

    [Fact]
    public async Task TC01_DangNhapDung_DatPhienVaDatLaiBoDem()
    {
        _mt.Csdl.ThemTaiKhoan(Ten);
        SuaTaiKhoan(t => t.SoLanSaiMatKhau = 3);

        var tk = await _mt.Auth.DangNhapAsync("  THAM_TU ", CsdlKiemThu.MatKhauThu);

        Assert.Equal(VaiTroTen.NguoiChoi, tk.TenVaiTro);
        Assert.Equal(tk.MaTaiKhoan, _mt.Phien.NguoiDung!.MaTaiKhoan);
        var trongCsdl = DocTaiKhoan();
        Assert.Equal(0, trongCsdl.SoLanSaiMatKhau);
        Assert.NotNull(trongCsdl.LanDangNhapCuoi);

        _mt.Auth.DangXuat();
        Assert.False(_mt.Phien.DaDangNhap);
    }

    [Fact]
    public async Task TC02_DangNhapSaiMatKhau_TangBoDemVaBaoLoiChung()
    {
        _mt.Csdl.ThemTaiKhoan(Ten);

        var loi = await DangNhapLoi("sai-mat-khau");

        Assert.Equal(SaiThongTin, loi.Message);
        Assert.Equal(1, DocTaiKhoan().SoLanSaiMatKhau);
        Assert.False(_mt.Phien.DaDangNhap);
    }

    [Fact]
    public async Task TC03_DangNhapSai5Lan_KhoaTaiKhoan15Phut()
    {
        _mt.Csdl.ThemTaiKhoan(Ten);

        for (var i = 0; i < 4; i++)
            Assert.Equal(SaiThongTin, (await DangNhapLoi("sai-mat-khau")).Message);
        var lan5 = await DangNhapLoi("sai-mat-khau");

        Assert.Contains("tạm khóa 15 phút", lan5.Message);
        var khoa = DocTaiKhoan().KhoaDen!.Value;
        Assert.InRange(khoa, DateTime.Now.AddMinutes(14), DateTime.Now.AddMinutes(15));

        // Lần 6 dù đúng mật khẩu vẫn bị từ chối, không đổi thời hạn khóa.
        var lan6 = await DangNhapLoi(CsdlKiemThu.MatKhauThu);
        Assert.Contains("Thử lại sau 15 phút", lan6.Message);
        Assert.Equal(khoa, DocTaiKhoan().KhoaDen);
    }

    [Fact]
    public async Task DangNhapTheoNguon_Sai5Lan_ChiKhoaNguonDo_KhongKhoaTaiKhoanTrongCsdl()
    {
        _mt.Csdl.ThemTaiKhoan(Ten);

        for (var i = 0; i < 4; i++)
            Assert.Equal(SaiThongTin, (await DangNhapLoi("sai-mat-khau", nguon: "198.51.100.1")).Message);
        Assert.Contains("tạm khóa 15 phút", (await DangNhapLoi("sai-mat-khau", nguon: "198.51.100.1")).Message);
        // Nguồn đã bị khóa: mật khẩu đúng cũng bị từ chối, không so mật khẩu.
        Assert.Contains("Thử lại sau 15 phút",
            (await DangNhapLoi(CsdlKiemThu.MatKhauThu, nguon: "198.51.100.1")).Message);

        // Chủ tài khoản ở nơi khác vẫn đăng nhập được; tài khoản trong CSDL không bị khóa.
        await _mt.Auth.DangNhapAsync(Ten, CsdlKiemThu.MatKhauThu, "203.0.113.5");
        Assert.Null(DocTaiKhoan().KhoaDen);
    }

    [Fact]
    public async Task DangNhapTheoNguon_DungMatKhau_DatLaiBoDemCuaNguon()
    {
        _mt.Csdl.ThemTaiKhoan(Ten);
        for (var i = 0; i < 4; i++)
            await DangNhapLoi("sai-mat-khau", nguon: "198.51.100.1");

        await _mt.Auth.DangNhapAsync(Ten, CsdlKiemThu.MatKhauThu, "198.51.100.1");

        for (var i = 0; i < 4; i++)
            Assert.Equal(SaiThongTin, (await DangNhapLoi("sai-mat-khau", nguon: "198.51.100.1")).Message);
    }

    [Fact]
    public void GioiHanDangNhap_KhoaTheoTaiKhoanVaNguon_HetKhoaThiDemLai()
    {
        var gioiHan = new GioiHanDangNhap();
        var bayGio = DateTime.Now;
        var hetKhoa = bayGio.AddMinutes(LuatChoi.SoPhutKhoaTaiKhoan);

        for (var i = 0; i < LuatChoi.SoLanSaiMatKhauToiDa; i++)
            Assert.True(gioiHan.GhiNhanLanThu(1, "a", bayGio, out _));

        Assert.True(gioiHan.DangKhoa(1, "a", bayGio));
        Assert.False(gioiHan.DangKhoa(1, "b", bayGio));
        Assert.False(gioiHan.DangKhoa(2, "a", bayGio));
        Assert.False(gioiHan.GhiNhanLanThu(1, "a", bayGio.AddMinutes(1), out var khoaDen));
        Assert.Equal(hetKhoa, khoaDen);
        Assert.True(gioiHan.GhiNhanLanThu(1, "a", hetKhoa, out _));
        Assert.False(gioiHan.DangKhoa(1, "a", hetKhoa));
    }

    [Fact]
    public async Task DangNhapDung_OLanThuThu5_VaoDuocVaGoKhoa()
    {
        _mt.Csdl.ThemTaiKhoan(Ten);
        SuaTaiKhoan(t => t.SoLanSaiMatKhau = 4);

        await _mt.Auth.DangNhapAsync(Ten, CsdlKiemThu.MatKhauThu);

        var tk = DocTaiKhoan();
        Assert.Equal(0, tk.SoLanSaiMatKhau);
        Assert.Null(tk.KhoaDen);
    }

    [Fact]
    public async Task GhiNhanLanThu_HaiYeuCauCungDocBoDemCu_KhongGhiDeNhau()
    {
        var ma = _mt.Csdl.ThemTaiKhoan(Ten);
        SuaTaiKhoan(t => t.SoLanSaiMatKhau = 3);
        var bayGio = DateTime.Now;
        var khoaDen = bayGio.AddMinutes(LuatChoi.SoPhutKhoaTaiKhoan);

        // Hai yêu cầu đăng nhập song song cùng đọc bộ đếm = 3; cả hai lần thử đều phải được tính.
        await using var a = _mt.Csdl.UowFactory.Tao();
        await using var b = _mt.Csdl.UowFactory.Tao();
        Assert.Equal(3, (await a.TaiKhoan.LayTheoIdAsync(ma))!.SoLanSaiMatKhau);
        Assert.Equal(3, (await b.TaiKhoan.LayTheoIdAsync(ma))!.SoLanSaiMatKhau);
        Assert.True(await a.TaiKhoan.GhiNhanLanThuMatKhauAsync(ma, LuatChoi.SoLanSaiMatKhauToiDa, bayGio, khoaDen));
        Assert.True(await b.TaiKhoan.GhiNhanLanThuMatKhauAsync(ma, LuatChoi.SoLanSaiMatKhauToiDa, bayGio, khoaDen));

        var tk = DocTaiKhoan();
        Assert.Equal(khoaDen, tk.KhoaDen);
        Assert.Equal(0, tk.SoLanSaiMatKhau);
        // Đang khóa: lần thử tiếp theo bị từ chối trước khi so mật khẩu.
        Assert.False(await a.TaiKhoan.GhiNhanLanThuMatKhauAsync(ma, LuatChoi.SoLanSaiMatKhauToiDa, bayGio, khoaDen));
    }

    [Fact]
    public async Task DangNhap_HetThoiGianKhoa_VaoDuoc()
    {
        _mt.Csdl.ThemTaiKhoan(Ten);
        SuaTaiKhoan(t => t.KhoaDen = DateTime.Now.AddSeconds(-1));

        await _mt.Auth.DangNhapAsync(Ten, CsdlKiemThu.MatKhauThu);

        Assert.Null(DocTaiKhoan().KhoaDen);
    }

    [Fact]
    public async Task DangNhap_TaiKhoanKhongTonTai_CungThongDiepChung()
        => Assert.Equal(SaiThongTin, (await DangNhapLoi("MatKhau@123", "khong_co")).Message);

    [Fact]
    public async Task DangNhap_BiQuanTriKhoa_TuChoiDuDungMatKhau()
    {
        _mt.Csdl.ThemTaiKhoan(Ten, trangThai: false);

        var loi = await DangNhapLoi(CsdlKiemThu.MatKhauThu);

        Assert.Contains("đã bị khóa", loi.Message);
    }

    [Fact]
    public async Task DangNhap_ChuoiBamHong_KhongSapChuongTrinh()
    {
        _mt.Csdl.ThemTaiKhoan(Ten);
        SuaTaiKhoan(t => t.MatKhauHash = "khong-phai-bcrypt");

        Assert.Equal(SaiThongTin, (await DangNhapLoi(CsdlKiemThu.MatKhauThu)).Message);
    }

    [Theory]
    [InlineData("", "abc123")]
    [InlineData("tham_tu", "   ")]
    public async Task DangNhap_BoTrong_YeuCauNhap(string ten, string matKhau)
        => Assert.Contains("Vui lòng nhập", (await DangNhapLoi(matKhau, ten)).Message);

    // ---------- Đăng ký ----------

    [Fact]
    public async Task DangKy_ThanhCong_VaiTroNguoiChoi_BamCost11_KhongTuDangNhap()
    {
        var tk = await _mt.Auth.DangKyAsync(DangKy(email: "Moi@HoSoMat.VN"));

        Assert.Equal((VaiTroTen.NguoiChoi, "Người Mới", "moi@hosomat.vn"), (tk.TenVaiTro, tk.HoTen, tk.Email));
        Assert.StartsWith("$2a$11$", DocTaiKhoan("nguoi_moi").MatKhauHash);
        Assert.False(_mt.Phien.DaDangNhap);
    }

    [Fact]
    public async Task TC05_DangKyTrungTenDangNhap_BaoLoi()
    {
        var loi = await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Auth.DangKyAsync(DangKy("NguoiChoi")));

        Assert.Equal("Tên đăng nhập đã tồn tại.", loi.Message);
        Assert.Equal(3, _mt.Csdl.Doc(db => db.TaiKhoans.Count()));
    }

    [Fact]
    public async Task DangKy_TrungEmail_BaoLoi()
    {
        _mt.Csdl.ThemTaiKhoan(Ten, email: "trung@hosomat.vn");

        var loi = await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.Auth.DangKyAsync(DangKy(email: "TRUNG@hosomat.vn")));

        Assert.Contains("Email đã được sử dụng", loi.Message);
    }

    [Fact]
    public async Task DangKy_XacNhanKhongKhop_KhongTaoTaiKhoan()
    {
        var dto = DangKy();
        dto.XacNhanMatKhau = "Khac@123";

        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Auth.DangKyAsync(dto));

        Assert.Equal(3, _mt.Csdl.Doc(db => db.TaiKhoans.Count()));
    }

    // ---------- Hồ sơ, đổi mật khẩu ----------

    [Fact]
    public async Task HoSoVaMatKhau_ChuaDangNhap_KhongDuQuyen()
    {
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.Auth.CapNhatHoSoAsync("A", null));
        await Assert.ThrowsAsync<KhongDuQuyenException>(
            () => _mt.Auth.DoiMatKhauAsync("a", "MatKhau@1", "MatKhau@1"));
    }

    [Fact]
    public async Task CapNhatHoSo_LuuVaCapNhatPhien_EmailTrungBiTuChoi()
    {
        _mt.Csdl.ThemTaiKhoan(Ten, email: "trung@hosomat.vn");
        _mt.LaNguoiChoi();

        await _mt.Auth.CapNhatHoSoAsync(" Tên  Mới ", "moi@hosomat.vn");
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Auth.CapNhatHoSoAsync("X", "trung@hosomat.vn"));
        await _mt.Auth.CapNhatHoSoAsync("Tên Mới", "moi@hosomat.vn");   // giữ email của chính mình

        Assert.Equal("Tên Mới", _mt.Phien.NguoiDung!.HoTen);
        Assert.Equal("moi@hosomat.vn", DocTaiKhoan("nguoichoi").Email);
    }

    [Fact]
    public void GioiHanDoiEmail_HetLuotThiChoHetChuKy_TaiKhoanKhacKhongAnhHuong()
    {
        var gioiHan = new GioiHanDoiEmail();
        var bayGio = DateTime.Now;
        var hetChuKy = bayGio.AddMinutes(LuatChoi.SoPhutDemDoiEmail);

        for (var i = 0; i < LuatChoi.SoLanDoiEmailToiDa; i++)
            Assert.True(gioiHan.GhiNhanLanDoi(1, bayGio.AddMinutes(i), out _));

        Assert.False(gioiHan.GhiNhanLanDoi(1, hetChuKy.AddSeconds(-1), out var den));
        Assert.Equal(hetChuKy, den);
        Assert.True(gioiHan.GhiNhanLanDoi(2, bayGio, out _));
        Assert.True(gioiHan.GhiNhanLanDoi(1, hetChuKy, out _));   // chu kỳ mới
    }

    [Fact]
    public async Task CapNhatHoSo_DoiEmailQuaHanMuc_TuChoiMaKhongBaoTrung_GiuEmailVanLuuDuoc()
    {
        _mt.Csdl.ThemTaiKhoan(Ten, email: "trung@hosomat.vn");
        _mt.LaNguoiChoi();

        // Lần 1 bị từ chối vì trùng vẫn tính: câu báo trùng cũng cho biết địa chỉ đã có tài khoản.
        Assert.Contains("đã được sử dụng", (await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.Auth.CapNhatHoSoAsync("Tên Mới", "trung@hosomat.vn"))).Message);
        for (var i = 2; i <= LuatChoi.SoLanDoiEmailToiDa; i++)
            await _mt.Auth.CapNhatHoSoAsync("Tên Mới", $"moi{i}@hosomat.vn");
        var loi = await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.Auth.CapNhatHoSoAsync("Tên Mới", "trung@hosomat.vn"));

        Assert.StartsWith("Bạn chỉ được thử đổi email 5 lần trong 60 phút.", loi.Message);
        Assert.DoesNotContain("đã được sử dụng", loi.Message);
        Assert.Equal("moi5@hosomat.vn", DocTaiKhoan("nguoichoi").Email);
        // Giữ email (khác hoa thường) hay xóa email thì không tính lượt.
        await _mt.Auth.CapNhatHoSoAsync("Tên Mới", "MOI5@HoSoMat.vn");
        await _mt.Auth.CapNhatHoSoAsync("Tên Mới Hơn", null);
        var tk = DocTaiKhoan("nguoichoi");
        Assert.Equal(("Tên Mới Hơn", (string?)null), (tk.HoTen, tk.Email));
    }

    [Fact]
    public async Task DoiMatKhau_SaiMatKhauCuHoacTrungMatKhauMoi_BaoLoi_DungThiDoiDuoc()
    {
        _mt.Csdl.ThemTaiKhoan(Ten);
        _mt.DangNhapLam(Ten);

        var saiCu = await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.Auth.DoiMatKhauAsync("Sai@12345", "Moi@12345", "Moi@12345"));
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Auth.DoiMatKhauAsync(
            CsdlKiemThu.MatKhauThu, CsdlKiemThu.MatKhauThu, CsdlKiemThu.MatKhauThu));
        await _mt.Auth.DoiMatKhauAsync(CsdlKiemThu.MatKhauThu, "Moi@12345", "Moi@12345");

        Assert.Equal("Mật khẩu hiện tại không đúng.", saiCu.Message);
        Assert.True(BCrypt.Net.BCrypt.Verify("Moi@12345", DocTaiKhoan().MatKhauHash));
    }

    [Fact]
    public async Task DoiMatKhauTheoNguon_SaiMatKhauCu5Lan_KhoaNguonDoChungVoiDangNhap()
    {
        _mt.Csdl.ThemTaiKhoan(Ten);
        _mt.DangNhapLam(Ten);
        const string nguon = "198.51.100.1";
        Task<NghiepVuException> DoiLoi(string matKhauCu) => Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.Auth.DoiMatKhauAsync(matKhauCu, "Moi@12345", "Moi@12345", nguon));

        for (var i = 0; i < 4; i++)
            Assert.Equal("Mật khẩu hiện tại không đúng.", (await DoiLoi("Sai@12345")).Message);
        Assert.Contains("tạm khóa 15 phút", (await DoiLoi("Sai@12345")).Message);
        // Nguồn đã bị khóa: mật khẩu cũ đúng cũng bị từ chối, đăng nhập từ nguồn đó cũng vậy.
        Assert.Contains("Thử lại sau 15 phút", (await DoiLoi(CsdlKiemThu.MatKhauThu)).Message);
        Assert.Contains("Thử lại sau 15 phút", (await DangNhapLoi(CsdlKiemThu.MatKhauThu, nguon: nguon)).Message);

        await _mt.Auth.DoiMatKhauAsync(CsdlKiemThu.MatKhauThu, "Moi@12345", "Moi@12345", "203.0.113.5");
        Assert.True(BCrypt.Net.BCrypt.Verify("Moi@12345", DocTaiKhoan().MatKhauHash));
    }

    // ---------- Yêu cầu khác ghi trùng sau bước kiểm tra, trước lúc lưu ----------

    [Fact]
    public async Task DangKy_YeuCauKhacVuaGhiTrungTenSauBuocKiemTra_BaoTenDaTonTai()
    {
        var auth = AuthGhiChen(() => _mt.Csdl.ThemTaiKhoan("nguoi_moi"));

        var loi = await Assert.ThrowsAsync<NghiepVuException>(() => auth.DangKyAsync(DangKy(email: null)));

        Assert.Equal("Tên đăng nhập đã tồn tại.", loi.Message);
    }

    [Fact]
    public async Task CapNhatHoSo_YeuCauKhacVuaGhiTrungEmailSauBuocKiemTra_BaoEmailDaDung()
    {
        _mt.Csdl.ThemTaiKhoan(Ten);
        _mt.DangNhapLam(Ten);
        var auth = AuthGhiChen(() => _mt.Csdl.ThemTaiKhoan("nguoi_khac", email: "trung@hosomat.vn"));

        var loi = await Assert.ThrowsAsync<NghiepVuException>(
            () => auth.CapNhatHoSoAsync("Thám Tử", "Trung@HoSoMat.vn"));

        Assert.Equal("Email đã được sử dụng bởi tài khoản khác.", loi.Message);
        Assert.Null(DocTaiKhoan().Email);
    }

    [Fact]
    public async Task CapNhatHoSo_LoiGhiKhongPhaiTrung_GiuNguyenNgoaiLe()
    {
        _mt.Csdl.ThemTaiKhoan(Ten);
        _mt.DangNhapLam(Ten);
        var auth = AuthGhiChen(() => _mt.Csdl.Sua(db => db.TaiKhoans.Remove(db.TaiKhoans.Single(t => t.TenDangNhap == Ten))));

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => auth.CapNhatHoSoAsync("Thám Tử", "moi@hosomat.vn"));
    }

    [Fact]
    public async Task CapNhatHoSo_PhienBiDangXuatTrongLucLuu_KhongDungLaiPhien()
    {
        _mt.LaNguoiChoi();
        var auth = AuthGhiChen(_mt.Phien.DangXuat);   // lần kiểm tra phiên định kỳ đăng xuất mạch đúng lúc đang lưu

        await auth.CapNhatHoSoAsync("Tên Mới", null);

        Assert.Null(_mt.Phien.NguoiDung);
        Assert.Equal("Tên Mới", DocTaiKhoan("nguoichoi").HoTen);
    }

    [Fact]
    public async Task CapNhatHoSo_PhienCuDuocDungLaiTrongLucLuu_KhongTraPhienCuVe()
    {
        var phienCu = _mt.LaNguoiChoi();
        _mt.Csdl.Sua(db => db.TaiKhoans.Single(t => t.MaTaiKhoan == phienCu.MaTaiKhoan).MatKhauHash = "doi-o-the-khac");
        var phienMoi = _mt.DangNhapLam("nguoichoi");   // dấu phiên theo mật khẩu mới, như cookie mới
        _mt.Phien.DatNguoiDung(phienCu);
        // Mạch nối lại bằng cookie mới và dựng lại phiên đúng lúc hồ sơ đang lưu trên phiên cũ.
        var auth = AuthGhiChen(() => _mt.Phien.DatNguoiDung(phienMoi));

        await auth.CapNhatHoSoAsync("Tên Mới", null);

        Assert.Same(phienMoi, _mt.Phien.NguoiDung);
    }

    [Fact]
    public async Task DangKy_LuuLoiRoiKiemTraLaiCungLoi_NemLoiGhiGoc()
    {
        var matKetNoi = false; // mất kết nối từ lúc lưu: câu lệnh ghi và lần kiểm tra lại đều lỗi
        var auth = new AuthService(_mt.Csdl.TaoUowFactory(new GhiChenTruocKhiLuu(() => matKetNoi = true),
            new LoiKhiDocCsdl(() => matKetNoi)), _mt.Phien, _mt.GioiHanDangNhap, _mt.GioiHanDoiEmail);

        var loi = await Assert.ThrowsAsync<DbUpdateException>(() => auth.DangKyAsync(DangKy(email: null)));

        Assert.IsType<InvalidOperationException>(loi.InnerException);
    }

    /// <summary>AuthService mà ngay trước lần lưu đầu tiên, <paramref name="ghiChen"/> ghi vào CSDL như một yêu cầu khác.</summary>
    private AuthService AuthGhiChen(Action ghiChen)
        => new(_mt.Csdl.TaoUowFactory(new GhiChenTruocKhiLuu(ghiChen)), _mt.Phien, _mt.GioiHanDangNhap,
            _mt.GioiHanDoiEmail);
}
