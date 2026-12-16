using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HoSoMat.Tests.TangNghiepVu;

public sealed class GameSanhVaHienTruongTests : IDisposable
{
    private readonly MoiTruongKiemThu _mt = new();
    private MaMau Ma => _mt.Ma;

    public void Dispose() => _mt.Dispose();

    private void DatTrangThaiVuAn(string trangThai)
        => _mt.Csdl.Sua(db => db.VuAns.Single().TrangThai = trangThai);

    /// <summary>GameService mà mỗi DbContext gắn thêm <paramref name="boChan"/> (vd yêu cầu khác ghi chen vào).</summary>
    private GameService GameCoBoChan(params IInterceptor[] boChan)
        => new(_mt.Csdl.TaoUowFactory(boChan), _mt.Phien, _mt.DieuTra, _mt.NhatKy, _mt.Npc, _mt.TroLy, _mt.ThamPhan,
            _mt.GioiHanAI);

    // ---------- Sảnh ----------

    [Fact]
    public async Task ChuaDangNhap_KhongChoiDuoc()
    {
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.Game.LayDanhSachVuAnAsync());
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.Game.BatDauHoacTiepTucAsync(Ma.VuAn));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.Game.LayBangXepHangAsync());
    }

    [Fact]
    public async Task Sanh_TrangThaiTheoLuotChoiCuaToi()
    {
        _mt.LaNguoiChoi();
        async Task<VuAnTomTatDTO> The() => Assert.Single(await _mt.Game.LayDanhSachVuAnAsync());

        var chua = await The();
        _mt.Csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn, TrangThaiLuotChoi.Bo);
        var thatBai = await The();
        _mt.Csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn, TrangThaiLuotChoi.Thang, 750);
        var daPha = await The();
        var dang = _mt.Csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn);
        var dangChoi = await The();

        Assert.Equal((TrangThaiCuaNguoiChoi.ChuaChoi, 4, (int?)null),
            (chua.TrangThaiCuaToi, chua.SoNghiPham, chua.DiemCaoNhat));
        Assert.Equal(TrangThaiCuaNguoiChoi.ThatBai, thatBai.TrangThaiCuaToi);
        Assert.Equal((TrangThaiCuaNguoiChoi.DaPha, (int?)750), (daPha.TrangThaiCuaToi, daPha.DiemCaoNhat));
        Assert.Equal((TrangThaiCuaNguoiChoi.DangChoi, (int?)dang), (dangChoi.TrangThaiCuaToi, dangChoi.MaLuotChoiDangChoi));
    }

    [Theory]
    [InlineData(TrangThaiVuAn.Nhap)]
    [InlineData(TrangThaiVuAn.An)]
    public async Task VuAnChuaXuatBan_KhongHienOSanh_ChiBienKichChuVuAnChoiThu(string trangThai)
    {
        DatTrangThaiVuAn(trangThai);
        _mt.LaNguoiChoi();
        Assert.Empty(await _mt.Game.LayDanhSachVuAnAsync());
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Game.BatDauHoacTiepTucAsync(Ma.VuAn));
        _mt.LaQuanTri();
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Game.BatDauHoacTiepTucAsync(Ma.VuAn));

        _mt.LaBienKich();
        var luot = await _mt.Game.BatDauHoacTiepTucAsync(Ma.VuAn);

        Assert.Equal(TrangThaiLuotChoi.DangChoi, luot.TrangThai);
    }

    [Fact]
    public async Task BatDau_DangChoiThiTiepTuc_BoCuocRoiThiTaoLuotMoi()
    {
        var luot1 = await _mt.BatDauVuAnMauAsync();
        Assert.Equal(luot1, (await _mt.Game.BatDauHoacTiepTucAsync(Ma.VuAn)).MaLuotChoi);

        await _mt.Game.BoCuocAsync(luot1);
        var luot2 = (await _mt.Game.BatDauHoacTiepTucAsync(Ma.VuAn)).MaLuotChoi;

        Assert.NotEqual(luot1, luot2);
        var cu = _mt.Csdl.Doc(db => db.LuotChois.Single(l => l.MaLuotChoi == luot1));
        Assert.Equal(TrangThaiLuotChoi.Bo, cu.TrangThai);
        Assert.NotNull(cu.KetThuc);
        await Assert.ThrowsAsync<LuotChoiDaKetThucException>(() => _mt.Game.BoCuocAsync(luot1));
        await Assert.ThrowsAsync<LuotChoiDaKetThucException>(() => _mt.Game.ThuThapManhMoiAsync(luot1, Ma.M1));
        await Assert.ThrowsAsync<LuotChoiDaKetThucException>(() => _mt.Game.YeuCauGoiYAsync(luot1));
        Assert.Equal(new[] { luot2, luot1 }, (await _mt.Game.LayLichSuAsync()).Select(l => l.MaLuotChoi));
    }

    [Fact]
    public async Task BatDau_VuAnKhongTonTai_BaoLoi()
    {
        _mt.LaNguoiChoi();

        await Assert.ThrowsAsync<KhongTimThayException>(() => _mt.Game.BatDauHoacTiepTucAsync(999));
    }

    // ---------- Hai thẻ cùng bấm "Bắt đầu" ----------

    [Fact]
    public async Task BatDau_TheKhacVuaTaoLuotSauBuocKiemTra_TraVeLuotDo()
    {
        _mt.LaNguoiChoi();
        var maTheKhac = 0;
        var game = GameCoBoChan(new GhiChenTruocKhiLuu(() => maTheKhac = _mt.Csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn)));

        var luot = await game.BatDauHoacTiepTucAsync(Ma.VuAn);

        Assert.Equal(maTheKhac, luot.MaLuotChoi);
        Assert.Equal(1, _mt.Csdl.Doc(db => db.LuotChois.Count(l => l.MaTaiKhoan == Ma.NguoiChoi)));
    }

    [Fact]
    public async Task BatDau_LoiGhiKhongPhaiTrungLuot_NemLaiLoiGhi()
    {
        _mt.LaNguoiChoi();
        _mt.Csdl.ChayLenh("CREATE TRIGGER chan_ghi BEFORE INSERT ON LuotChoi BEGIN SELECT RAISE(ABORT, 'loi ghi'); END");

        await Assert.ThrowsAsync<DbUpdateException>(() => _mt.Game.BatDauHoacTiepTucAsync(Ma.VuAn));
    }

    [Fact]
    public async Task BatDau_LuuLoiRoiDocLaiCungLoi_NemLoiGhiGoc()
    {
        _mt.LaNguoiChoi();
        var matKetNoi = false; // mất kết nối từ lúc lưu: câu lệnh ghi và lần đọc lại đều lỗi
        var game = GameCoBoChan(new GhiChenTruocKhiLuu(() => matKetNoi = true), new LoiKhiDocCsdl(() => matKetNoi));

        var loi = await Assert.ThrowsAsync<DbUpdateException>(() => game.BatDauHoacTiepTucAsync(Ma.VuAn));

        Assert.IsType<InvalidOperationException>(loi.InnerException);
    }

    // ---------- Hiện trường ----------

    [Fact]
    public async Task HienTruong_DuDiaDiemNhanVat_NanNhanDungDau()
    {
        var luot = await _mt.BatDauVuAnMauAsync();

        var ht = await _mt.Game.LayHienTruongAsync(luot);

        Assert.Equal(5, ht.DiaDiems.Count);
        Assert.Equal(5, ht.NhanVats.Count);
        Assert.True(ht.NhanVats[0].LaNanNhan);
        Assert.Equal((0, 3), (ht.SoManhMoiDaThu, ht.SoGoiYConLai));
    }

    [Fact]
    public async Task LuotChoiCuaNguoiKhac_KhongTruyCapDuoc()
    {
        var luot = await _mt.BatDauVuAnMauAsync();
        _mt.LaBienKich();

        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.Game.LayHienTruongAsync(luot));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.Game.KhamPhaDiaDiemAsync(luot, Ma.ThuPhong));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.Game.ThuThapManhMoiAsync(luot, Ma.M1));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.Game.ThamVanAsync(luot, Ma.Quan, "Hỏi", null));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.Game.LaySoTayAsync(luot));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.Game.BoCuocAsync(luot));
    }

    [Fact]
    public async Task KhamPha_MoTaChiHienSauKhiThuThap()
    {
        var luot = await _mt.BatDauVuAnMauAsync();

        var truoc = await _mt.Game.KhamPhaDiaDiemAsync(luot, Ma.ThuPhong);
        await _mt.Game.ThuThapManhMoiAsync(luot, Ma.M1);
        var sau = await _mt.Game.KhamPhaDiaDiemAsync(luot, Ma.ThuPhong);

        Assert.Equal(new[] { Ma.M1, Ma.M4 }, truoc.VatThes.Select(v => v.MaManhMoi));
        Assert.All(truoc.VatThes, v => Assert.Null(v.MoTa));
        Assert.True(sau.VatThes[0].DaThuThap);
        Assert.NotNull(sau.VatThes[0].MoTa);
        Assert.Null(sau.VatThes[1].MoTa);
        await Assert.ThrowsAsync<KhongTimThayException>(() => _mt.Game.KhamPhaDiaDiemAsync(luot, 999));
    }

    [Fact]
    public async Task TC06_ThuThapTachTraHaiLan_ChiMotBanGhi()
    {
        var luot = await _mt.BatDauVuAnMauAsync();

        var lan1 = await _mt.Game.ThuThapManhMoiAsync(luot, Ma.M1);
        var lan2 = await _mt.Game.ThuThapManhMoiAsync(luot, Ma.M1);

        Assert.Equal((NguonThuManhMoi.KhamPha, "Thư phòng"), (lan1.NguonThu, lan1.TenNguon));
        Assert.Equal((lan1.MaManhMoi, lan1.ThoiGian), (lan2.MaManhMoi, lan2.ThoiGian));
        Assert.Equal(1, _mt.Csdl.Doc(db => db.ManhMoiDaThus.Count()));
        Assert.Single((await _mt.Game.LaySoTayAsync(luot)).ManhMois);
    }

    [Fact]
    public async Task ThuThap_ManhMoiLoiKhaiHoacKhongTonTai_TuChoi()
    {
        var luot = await _mt.BatDauVuAnMauAsync();

        await Assert.ThrowsAsync<KhongTimThayException>(() => _mt.Game.ThuThapManhMoiAsync(luot, Ma.M3));
        await Assert.ThrowsAsync<KhongTimThayException>(() => _mt.Game.ThuThapManhMoiAsync(luot, 999));
        Assert.Equal(0, _mt.Csdl.Doc(db => db.ManhMoiDaThus.Count()));
    }

    // ---------- Bảng xếp hạng ----------

    [Fact]
    public async Task BangXepHang_BoTaiKhoanChuaChoi_DongHangCungHang()
    {
        var a = _mt.Csdl.ThemTaiKhoan("a", hoTen: "An");
        var b = _mt.Csdl.ThemTaiKhoan("b", hoTen: "Bình");
        _mt.Csdl.ThemLuotChoi(a, Ma.VuAn, TrangThaiLuotChoi.Thang, 800);
        _mt.Csdl.ThemLuotChoi(b, Ma.VuAn, TrangThaiLuotChoi.Thang, 800);
        _mt.Csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn, TrangThaiLuotChoi.Thua, 100);
        _mt.LaNguoiChoi();

        var bang = await _mt.Game.LayBangXepHangAsync();

        Assert.Equal(new[] { a, b, Ma.NguoiChoi }, bang.Select(d => d.MaTaiKhoan));
        Assert.Equal(new[] { 1, 1, 3 }, bang.Select(d => d.Hang));
    }

    [Fact]
    public async Task BangXepHang_NguoiChoi0Diem_KhongBiTaiKhoanChuaChoiDayRaNgoaiTopN()
    {
        // quantri, bienkich chưa chơi (mã nhỏ hơn) chiếm hết 2 chỗ của top 2.
        _mt.Csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn, TrangThaiLuotChoi.Thua, 0);
        _mt.LaNguoiChoi();

        var bang = await _mt.Game.LayBangXepHangAsync(2);

        Assert.Equal(Ma.NguoiChoi, Assert.Single(bang).MaTaiKhoan);
    }
}
