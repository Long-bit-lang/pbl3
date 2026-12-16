using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Services;
using HoSoMat.DAL.Seed;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;

namespace HoSoMat.Tests.TangNghiepVu;

/// <summary>Phần BLL mà bản web cần: dựng lại phiên từ CSDL, một yêu cầu AI mỗi tài khoản, bảo vệ tài khoản mẫu.</summary>
public sealed class PhienVaGioiHanWebTests : IDisposable
{
    private readonly MoiTruongKiemThu _mt = new();
    private MaMau Ma => _mt.Ma;

    public void Dispose() => _mt.Dispose();

    // ---------- Khôi phục phiên ----------

    [Fact]
    public async Task KhoiPhucPhien_DungDauPhien_DatPhien_SaiDauPhienThiDangXuat()
    {
        var tk = await _mt.Auth.DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi);
        _mt.Auth.DangXuat();

        var khoiPhuc = await _mt.Auth.KhoiPhucPhienAsync(tk.MaTaiKhoan, tk.DauPhien);

        Assert.Equal((tk.MaTaiKhoan, tk.DauPhien), (khoiPhuc!.MaTaiKhoan, khoiPhuc.DauPhien));
        Assert.Equal(tk.MaTaiKhoan, _mt.Phien.NguoiDung!.MaTaiKhoan);
        Assert.Null(await _mt.Auth.KhoiPhucPhienAsync(tk.MaTaiKhoan, "dau-phien-gia"));
        Assert.False(_mt.Phien.DaDangNhap);
        Assert.Null(await _mt.Auth.KhoiPhucPhienAsync(-1, tk.DauPhien));
    }

    [Fact]
    public async Task KhoiPhucPhien_SauKhiBiKhoa_DoiVaiTro_HoacDatLaiMatKhau_HetHieuLuc()
    {
        var ma = _mt.Csdl.ThemTaiKhoan("tham_tu");
        var tk = await _mt.Auth.DangNhapAsync("tham_tu", CsdlKiemThu.MatKhauThu);
        _mt.LaQuanTri();

        await _mt.Admin.DoiVaiTroAsync(ma, VaiTroTen.BienKich);
        Assert.Null(await _mt.Auth.KhoiPhucPhienAsync(ma, tk.DauPhien));

        var sauDoiVaiTro = await _mt.Auth.DangNhapAsync("tham_tu", CsdlKiemThu.MatKhauThu);
        _mt.LaQuanTri();
        await _mt.Admin.DatLaiMatKhauAsync(ma, "MatKhauMoi@1");
        Assert.Null(await _mt.Auth.KhoiPhucPhienAsync(ma, sauDoiVaiTro.DauPhien));

        var sauDatLai = await _mt.Auth.DangNhapAsync("tham_tu", "MatKhauMoi@1");
        _mt.LaQuanTri();
        await _mt.Admin.KhoaTaiKhoanAsync(ma);
        Assert.Null(await _mt.Auth.KhoiPhucPhienAsync(ma, sauDatLai.DauPhien));
    }

    [Fact]
    public async Task DoiMatKhau_TraDauPhienMoi_DauPhienCuHetHieuLuc()
    {
        var cu = await _mt.Auth.DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi);

        var moi = await _mt.Auth.DoiMatKhauAsync(DuLieuMau.MatKhauNguoiChoi, "MatKhauMoi@1", "MatKhauMoi@1");

        Assert.NotEqual(cu.DauPhien, moi.DauPhien);
        Assert.Equal(moi.DauPhien, _mt.Phien.NguoiDung!.DauPhien);
        Assert.NotNull(await _mt.Auth.KhoiPhucPhienAsync(moi.MaTaiKhoan, moi.DauPhien));
        Assert.Null(await _mt.Auth.KhoiPhucPhienAsync(cu.MaTaiKhoan, cu.DauPhien));
    }

    // ---------- Một yêu cầu AI mỗi tài khoản ----------

    [Fact]
    public void GioiHanAI_CungTaiKhoanBiTuChoi_KhacTaiKhoanVaSauKhiTraThiDuoc()
    {
        var gioiHan = new GioiHanYeuCauAI();

        var luot = gioiHan.Giu(1);
        Assert.Throws<NghiepVuException>(() => gioiHan.Giu(1));
        gioiHan.Giu(2).Dispose();
        luot.Dispose();

        using var sau = gioiHan.Giu(1);
        luot.Dispose(); // trả hai lần không gỡ lượt của yêu cầu sau
        Assert.Throws<NghiepVuException>(() => gioiHan.Giu(1));
    }

    private static async Task DangBanAI(Func<Task> thaoTac)
        => Assert.Contains("yêu cầu AI chưa xong", (await Assert.ThrowsAsync<NghiepVuException>(thaoTac)).Message);

    [Fact]
    public async Task GioiHanAI_DangCoYeuCauKhac_TuChoiTruocKhiGhiGiHayTruLuot()
    {
        var luot = await _mt.BatDauVuAnMauAsync();

        using (_mt.GioiHanAI.Giu(Ma.NguoiChoi))
        {
            await DangBanAI(() => _mt.Game.ThamVanAsync(luot, Ma.Loc, "Anh ở đâu?", null));
            await DangBanAI(() => _mt.Game.YeuCauGoiYAsync(luot));
            await DangBanAI(() => _mt.Game.KetLuanAsync(luot, Ma.Loc, "Tôi nghĩ người này là thủ phạm của vụ án mạng."));
        }

        Assert.Equal(0, _mt.Csdl.Doc(db => db.TinNhans.Count()));
        Assert.Equal(0, _mt.Csdl.Doc(db => db.LuotChois.Single().SoGoiYDaDung));
        Assert.Equal(0, _mt.Csdl.Doc(db => db.KetLuans.Count()));
        // Lượt được trả: yêu cầu tiếp theo chạy bình thường.
        Assert.False(string.IsNullOrEmpty((await _mt.Game.ThamVanAsync(luot, Ma.Loc, "Anh ở đâu?", null)).NoiDung));
    }

    [Fact]
    public async Task SinhBanNhap_DangCoYeuCauAIKhac_TuChoi_GhiChuThemQuaDai_BaoLoi()
    {
        var bienKich = _mt.LaBienKich();
        var yeuCau = new YeuCauSinhVuAnDTO { BoiCanh = "Nhà máy ngoại ô", SoNghiPham = 4, DoKho = 3 };

        using (_mt.GioiHanAI.Giu(bienKich.MaTaiKhoan))
            await DangBanAI(() => _mt.BanNhap.SinhBanNhapAsync(yeuCau));
        yeuCau.GhiChuThem = new string('a', DraftService.DoDaiGhiChuThemToiDa + 1);
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.BanNhap.SinhBanNhapAsync(yeuCau));
        yeuCau.GhiChuThem = null;
        yeuCau.ThoiDai = new string('a', DraftService.DoDaiThoiDaiToiDa + 1);
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.BanNhap.SinhBanNhapAsync(yeuCau));

        Assert.Equal(0, _mt.Csdl.Doc(db => db.BanNhapVuAns.Count()));
    }

    // ---------- Một lần soạn vụ án cho cả máy chủ ----------

    [Fact]
    public void GioiHanAI_SoanVuAn_MotLanChoCaMayChu_DocLapVoiLuotTaiKhoan()
    {
        var gioiHan = new GioiHanYeuCauAI();

        var soan = gioiHan.GiuSoanVuAn();
        Assert.Contains("đang soạn vụ án cho một biên kịch khác",
            Assert.Throws<NghiepVuException>(() => gioiHan.GiuSoanVuAn()).Message);
        gioiHan.Giu(1).Dispose(); // lượt của tài khoản không dính tới khóa soạn vụ án
        soan.Dispose();

        using var sau = gioiHan.GiuSoanVuAn();
        soan.Dispose(); // trả hai lần không gỡ khóa của lần soạn sau
        Assert.Throws<NghiepVuException>(() => gioiHan.GiuSoanVuAn());
    }

    [Fact]
    public async Task SinhBanNhap_BienKichKhacDangSoan_TuChoiNgay_KhongGoiAgentKhongLuu()
    {
        var bienKich = _mt.LaBienKich();
        var yeuCau = new YeuCauSinhVuAnDTO { BoiCanh = "Nhà máy ngoại ô", SoNghiPham = 4, DoKho = 3 };

        using (_mt.GioiHanAI.GiuSoanVuAn())
        {
            Assert.Contains("đang soạn vụ án cho một biên kịch khác",
                (await Assert.ThrowsAsync<NghiepVuException>(() => _mt.BanNhap.SinhBanNhapAsync(yeuCau))).Message);
            // Chính biên kịch này đang soạn ở thẻ khác: báo như mọi yêu cầu AI chưa xong (khóa tài khoản đứng trước).
            using (_mt.GioiHanAI.Giu(bienKich.MaTaiKhoan))
                await DangBanAI(() => _mt.BanNhap.SinhBanNhapAsync(yeuCau));
        }

        Assert.Equal(0, _mt.BienKich.SoLanGoi);
        Assert.Equal(0, _mt.Csdl.Doc(db => db.BanNhapVuAns.Count()));
        // Cả khóa soạn vụ án lẫn lượt của tài khoản đã được trả: lần sau soạn được.
        await _mt.BanNhap.SinhBanNhapAsync(yeuCau);
        Assert.Equal(1, _mt.BienKich.SoLanGoi);
        Assert.Equal(1, _mt.Csdl.Doc(db => db.BanNhapVuAns.Count()));
        // Soạn xong, bị hủy hay agent lỗi đều trả khóa soạn vụ án (còn bị giữ thì GiuSoanVuAn ném): giữ mãi thì không
        // biên kịch nào soạn được nữa cho tới khi khởi động lại máy chủ.
        _mt.GioiHanAI.GiuSoanVuAn().Dispose();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _mt.BanNhap.SinhBanNhapAsync(yeuCau, new CancellationToken(canceled: true)));
        _mt.GioiHanAI.GiuSoanVuAn().Dispose();
        _mt.BienKich.Loi = new InvalidOperationException("mất kết nối");
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.BanNhap.SinhBanNhapAsync(yeuCau));
        _mt.GioiHanAI.GiuSoanVuAn().Dispose();
    }

    // ---------- Bảo vệ tài khoản mẫu khi chạy công khai ----------

    [Fact]
    public async Task BaoVeTaiKhoanMau_DoiMatKhauCongKhai_ChayLaiKhongDoiNua()
    {
        var cauHinh = new Dictionary<string, string?> { [DuLieuMau.TenDangNhapQuanTri] = "QuanTriRieng@2026" };

        var daDoi = await BaoVeTaiKhoanMau.DoiMatKhauCongKhaiAsync(_mt.Csdl.UowFactory, cauHinh);

        Assert.Equal(3, daDoi.Count);
        await _mt.Auth.DangNhapAsync(DuLieuMau.TenDangNhapQuanTri, "QuanTriRieng@2026");
        await Assert.ThrowsAsync<NghiepVuException>(() =>
            _mt.Auth.DangNhapAsync(DuLieuMau.TenDangNhapBienKich, DuLieuMau.MatKhauBienKich));
        await Assert.ThrowsAsync<NghiepVuException>(() =>
            _mt.Auth.DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi));
        Assert.Empty(await BaoVeTaiKhoanMau.DoiMatKhauCongKhaiAsync(_mt.Csdl.UowFactory, cauHinh));
    }

    [Fact]
    public async Task BaoVeTaiKhoanMau_QuanTriChuaCauHinh_BaoLoiVaKhongDoiGi()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            BaoVeTaiKhoanMau.DoiMatKhauCongKhaiAsync(_mt.Csdl.UowFactory, new Dictionary<string, string?>()));

        await _mt.Auth.DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi);
    }

    [Fact]
    public async Task BaoVeTaiKhoanMau_MatKhauCauHinhKhongHopLe_BaoLoiKhoiDongCoTenTaiKhoan()
    {
        var loi = await Assert.ThrowsAsync<InvalidOperationException>(() => BaoVeTaiKhoanMau.DoiMatKhauCongKhaiAsync(
            _mt.Csdl.UowFactory, new Dictionary<string, string?> { [DuLieuMau.TenDangNhapQuanTri] = "abc" }));

        Assert.Contains(DuLieuMau.TenDangNhapQuanTri, loi.Message);
        await _mt.Auth.DangNhapAsync(DuLieuMau.TenDangNhapQuanTri, DuLieuMau.MatKhauQuanTri);
    }
}
