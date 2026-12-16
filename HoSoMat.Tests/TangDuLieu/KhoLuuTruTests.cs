using HoSoMat.DAL.Entities;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.Tests.TangDuLieu;

public sealed class KhoLuuTruTests : IDisposable
{
    private readonly CsdlKiemThu _csdl = CsdlKiemThu.CoDuLieuMau();
    private static MaMau Ma => CsdlKiemThu.Ma;

    public void Dispose() => _csdl.Dispose();

    // ---------- Tài khoản ----------

    [Fact]
    public async Task TaiKhoan_LayTheoTenDangNhap_KhongPhanBietHoaThuong_KemVaiTro()
    {
        await using var uow = _csdl.UowFactory.Tao();

        var tk = await uow.TaiKhoan.LayTheoTenDangNhapAsync("NguoiCHOI");

        Assert.NotNull(tk);
        Assert.Equal(Ma.NguoiChoi, tk.MaTaiKhoan);
        Assert.Equal(VaiTroTen.NguoiChoi, tk.VaiTro.TenVaiTro);
        Assert.True(await uow.TaiKhoan.TonTaiTenDangNhapAsync("QUANTRI"));
    }

    [Fact]
    public async Task TaiKhoan_TimKiem_TheoTuKhoaVaVaiTro()
    {
        _csdl.ThemTaiKhoan("tham_tu_1", email: "tt1@hosomat.vn");
        await using var uow = _csdl.UowFactory.Tao();

        Assert.Single(await uow.TaiKhoan.TimKiemAsync("HOSOMAT.vn", null));
        Assert.Equal(2, (await uow.TaiKhoan.TimKiemAsync(null, VaiTroTen.NguoiChoi)).Count);
        Assert.Empty(await uow.TaiKhoan.TimKiemAsync("tham_tu", VaiTroTen.QuanTri));
        Assert.Equal(4, (await uow.TaiKhoan.TimKiemAsync("  ", "")).Count);
    }

    [Fact]
    public async Task TaiKhoan_TonTaiEmail_BoQuaChinhMinh()
    {
        var ma = _csdl.ThemTaiKhoan("co_email", email: "a@b.vn");
        await using var uow = _csdl.UowFactory.Tao();

        Assert.True(await uow.TaiKhoan.TonTaiEmailAsync("A@B.VN"));
        Assert.False(await uow.TaiKhoan.TonTaiEmailAsync("a@b.vn", ma));
        Assert.True(await uow.TaiKhoan.TonTaiEmailAsync("a@b.vn", Ma.NguoiChoi));
    }

    [Fact]
    public async Task TaiKhoan_GiuVaDemTheoVaiTro_KhongTinhTaiKhoanBiKhoa()
    {
        var quanTri2 = _csdl.ThemTaiKhoan("quantri2", VaiTroTen.QuanTri, trangThai: false);
        await using var uow = _csdl.UowFactory.Tao();

        Assert.Equal(1, await uow.TaiKhoan.GiuVaDemTheoVaiTroAsync(VaiTroTen.QuanTri));
        // UPDATE giữ dòng không đổi dữ liệu: tài khoản bị khóa vẫn bị khóa.
        Assert.False(_csdl.Doc(db => db.TaiKhoans.Single(t => t.MaTaiKhoan == quanTri2).TrangThai));
    }

    // ---------- Bản nháp ----------

    [Fact]
    public async Task BanNhap_ChotVaSuaNoiDung_ChiGhiKhiConChoDuyet()
    {
        _csdl.Sua(db => db.BanNhapVuAns.Add(new BanNhapVuAn { MaNguoiYeuCau = Ma.BienKich }));
        var ma = _csdl.Doc(db => db.BanNhapVuAns.Single().MaBanNhap);
        await using var uow = _csdl.UowFactory.Tao();

        Assert.True(await uow.BanNhap.SuaNoiDungAsync(ma, "{\"lan\":1}", null));
        Assert.True(await uow.BanNhap.ChotAsync(ma, TrangThaiBanNhap.TuChoi, Ma.BienKich, DateTime.Now, "Trùng", null));
        // Đã rời ChoDuyet (như thẻ khác vừa từ chối): duyệt hay sửa nội dung đều không ghi đè.
        Assert.False(
            await uow.BanNhap.ChotAsync(ma, TrangThaiBanNhap.DaDuyet, Ma.BienKich, DateTime.Now, null, Ma.VuAn));
        Assert.False(await uow.BanNhap.SuaNoiDungAsync(ma, "{\"lan\":2}", null));

        var bn = _csdl.Doc(db => db.BanNhapVuAns.Single());
        Assert.Equal((TrangThaiBanNhap.TuChoi, "Trùng", (int?)null, "{\"lan\":1}"),
            (bn.TrangThai, bn.GhiChuDuyet, bn.MaVuAnTao, bn.NoiDungJson));
    }

    // ---------- Lượt chơi ----------

    [Fact]
    public async Task LuotChoi_LayDangChoi_BoQuaLuotDaKetThuc()
    {
        _csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn, TrangThaiLuotChoi.Bo, batDau: DateTime.Now.AddHours(-2));
        var moi = _csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn, batDau: DateTime.Now.AddHours(-1));
        _csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn, TrangThaiLuotChoi.Thua);
        await using var uow = _csdl.UowFactory.Tao();

        var luot = await uow.LuotChoi.LayDangChoiAsync(Ma.NguoiChoi, Ma.VuAn);

        Assert.Equal(moi, luot!.MaLuotChoi);
        Assert.Null(await uow.LuotChoi.LayDangChoiAsync(Ma.BienKich, Ma.VuAn));
    }

    [Fact]
    public async Task LuotChoi_ManhMoiDaThuVaThaiDo_ThayCaBanGhiChuaLuu()
    {
        var maLuot = _csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn);
        _csdl.ThemManhMoiDaThu(maLuot, Ma.M1);
        await using var uow = _csdl.UowFactory.Tao();

        uow.Them(new ManhMoiDaThu { MaLuotChoi = maLuot, MaManhMoi = Ma.M2, NguonThu = NguonThuManhMoi.GoiY });
        uow.Them(new ThaiDoNPC { MaLuotChoi = maLuot, MaNhanVat = Ma.Loc, DoTinTuong = 70 });

        Assert.Equal(new[] { Ma.M1, Ma.M2 }.Order(), (await uow.LuotChoi.LayMaManhMoiDaThuAsync(maLuot)).Order());
        Assert.True(await uow.LuotChoi.DaThuManhMoiAsync(maLuot, Ma.M2));
        Assert.False(await uow.LuotChoi.DaThuManhMoiAsync(maLuot, Ma.M3));
        Assert.Equal(70, (await uow.LuotChoi.LayThaiDoAsync(maLuot, Ma.Loc))!.DoTinTuong);
        Assert.Null(await uow.LuotChoi.LayThaiDoAsync(maLuot, Ma.Quan));
    }

    [Fact]
    public void ThaiDo_GiaTri0_DuocGhiDung_KhongBiThayBangMacDinh()
    {
        var maLuot = _csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn);
        _csdl.Sua(db => db.ThaiDoNPCs.Add(new ThaiDoNPC
        {
            MaLuotChoi = maLuot,
            MaNhanVat = Ma.Loc,
            DoTinTuong = 0,
            DoCangThang = 0
        }));

        var thaiDo = _csdl.Doc(db => db.ThaiDoNPCs.Single());

        Assert.Equal((0, 0), (thaiDo.DoTinTuong, thaiDo.DoCangThang));
    }

    // ---------- Thẩm vấn ----------

    [Fact]
    public async Task ThamVan_LayTinNhanGanNhat_DungThuTuThoiGian_VaDemCauHoi()
    {
        var maLuot = _csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn);
        var goc = DateTime.Now.AddMinutes(-10);
        _csdl.Sua(db =>
        {
            var phien = new PhienThamVan { MaLuotChoi = maLuot, MaNhanVat = Ma.Quan };
            for (var i = 0; i < 6; i++)
                phien.TinNhans.Add(new TinNhan
                {
                    NguoiGui = i % 2 == 0 ? NguoiGuiTinNhan.NguoiChoi : NguoiGuiTinNhan.NPC,
                    NoiDung = $"tin {i}",
                    ThoiGian = goc.AddMinutes(i)
                });
            // Phiên chỉ có lời chào của NPC: chưa tính là đã thẩm vấn.
            var phienHanh = new PhienThamVan { MaLuotChoi = maLuot, MaNhanVat = Ma.Hanh };
            phienHanh.TinNhans.Add(new TinNhan { NguoiGui = NguoiGuiTinNhan.NPC, NoiDung = "chào" });
            db.PhienThamVans.AddRange(phien, phienHanh);
        });
        await using var uow = _csdl.UowFactory.Tao();

        var ganNhat = await uow.ThamVan.LayTinNhanGanNhatAsync(maLuot, Ma.Quan, 3);

        Assert.Equal(new[] { "tin 3", "tin 4", "tin 5" }, ganNhat.Select(t => t.NoiDung));
        Assert.Empty(await uow.ThamVan.LayTinNhanGanNhatAsync(maLuot, Ma.Quan, 0));
        Assert.Equal(3, await uow.ThamVan.DemCauHoiAsync(maLuot));
        Assert.Equal(new[] { Ma.Quan }, await uow.ThamVan.LayNhanVatDaThamVanAsync(maLuot));
    }

    // ---------- Vụ án ----------

    [Fact]
    public async Task VuAn_LayDayDu_NapDuBangConTheoThuTu()
    {
        await using var uow = _csdl.UowFactory.Tao();

        var vuAn = (await uow.VuAn.LayDayDuAsync(Ma.VuAn))!;

        Assert.Equal(5, vuAn.DiaDiems.Count);
        Assert.Equal(5, vuAn.NhanVats.Count);
        Assert.Equal(5, vuAn.ManhMois.Count);
        Assert.Equal(5, vuAn.NhanVats.Sum(n => n.BiMats.Count));
        Assert.Equal(24, vuAn.NhanVats.Sum(n => n.KyUcs.Count));
        Assert.Equal(13, vuAn.DongThoiGians.Count);
        Assert.Equal(vuAn.DongThoiGians.Select(s => s.ThoiDiem).Order(), vuAn.DongThoiGians.Select(s => s.ThoiDiem));
        Assert.Equal("Phạm Văn Lộc", vuAn.HungThu!.HoTen);
    }

    [Fact]
    public async Task VuAn_XoaDayDu_XoaMoiBangCon_GiuBanNhapVaCauDuPhongChung()
    {
        _csdl.Sua(db => db.BanNhapVuAns.Add(new BanNhapVuAn
        {
            MaNguoiYeuCau = Ma.BienKich,
            TrangThai = TrangThaiBanNhap.DaDuyet,
            MaVuAnTao = Ma.VuAn
        }));

        await using (var uow = _csdl.UowFactory.Tao())
        {
            await uow.VuAn.XoaDayDuAsync(Ma.VuAn);
            await uow.SaveChangesAsync();
        }

        using var db = _csdl.TaoDb();
        Assert.Empty(db.VuAns);
        Assert.Empty(db.NhanVats);
        Assert.Empty(db.DiaDiems);
        Assert.Empty(db.ManhMois);
        Assert.Empty(db.BiMats);
        Assert.Empty(db.KyUcs);
        Assert.Empty(db.DongThoiGians);
        Assert.Equal(4, db.CauTraLoiDuPhongs.Count());
        Assert.Null(db.BanNhapVuAns.Single().MaVuAnTao);
    }

    [Fact]
    public async Task VuAn_XoaDayDu_CoLuotChoi_LoiKhoaNgoai_HoanTacGiuNguyen()
    {
        _csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn);

        await using (var uow = _csdl.UowFactory.Tao())
        {
            await using var giaoDich = await uow.BatDauGiaoDichAsync();
            await uow.VuAn.XoaDayDuAsync(Ma.VuAn);
            await Assert.ThrowsAsync<DbUpdateException>(() => uow.SaveChangesAsync());
        }

        Assert.Equal(Ma.Loc, _csdl.Doc(db => db.VuAns.Single()).MaHungThu);
        Assert.Equal(5, _csdl.Doc(db => db.NhanVats.Count()));
    }

    [Fact]
    public async Task VuAn_ManhMoiDangDuocDung_TheoBiMatKyUcVaLuotChoi()
    {
        var maLuot = _csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn);
        await using var uow = _csdl.UowFactory.Tao();

        Assert.True(await uow.VuAn.ManhMoiDangDuocDungAsync(Ma.M1));   // mở khóa bí mật của Trang
        Assert.False(await uow.VuAn.ManhMoiDangDuocDungAsync(Ma.M5));
        _csdl.ThemManhMoiDaThu(maLuot, Ma.M5);
        Assert.True(await uow.VuAn.ManhMoiDangDuocDungAsync(Ma.M5));
    }

    [Fact]
    public async Task CauDuPhong_CauRiengDungTruocCauChung()
    {
        await using var uow = _csdl.UowFactory.Tao();

        var caus = await uow.CauTraLoiDuPhong.LayAsync(Ma.Loc, TinhHuongDuPhong.ChaoHoi);

        Assert.Equal(new int?[] { Ma.Loc, null }, caus.Select(c => c.MaNhanVat));
        Assert.Single(await uow.CauTraLoiDuPhong.LayAsync(null, TinhHuongDuPhong.ChaoHoi));
    }
}
