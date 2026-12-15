using HoSoMat.BLL.Services;
using HoSoMat.BLL.Validators;
using HoSoMat.DAL;
using HoSoMat.DAL.Seed;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.Tests.TangDuLieu;

public class KhoiTaoDuLieuTests
{
    private static int[] DemDong(CsdlKiemThu csdl) => csdl.Doc(db => new[]
    {
        db.VaiTros.Count(), db.TaiKhoans.Count(), db.VuAns.Count(), db.DiaDiems.Count(), db.NhanVats.Count(),
        db.ManhMois.Count(), db.BiMats.Count(), db.KyUcs.Count(), db.DongThoiGians.Count(),
        db.CauTraLoiDuPhongs.Count(), db.CauHinhAIs.Count()
    });

    private static readonly int[] SoDongDayDu = { 3, 3, 1, 5, 5, 5, 5, 24, 13, 12, 4 };

    [Fact]
    public void KhoiTao_NapDuSoLuongDuLieuMau()
    {
        using var csdl = CsdlKiemThu.CoDuLieuMau();

        Assert.Equal(SoDongDayDu, DemDong(csdl));
    }

    [Fact]
    public async Task KhoiTao_ChayHaiLan_KhongTrungDuLieu()
    {
        using var csdl = CsdlKiemThu.CoDuLieuMau();

        await HoSoMatDbInitializer.KhoiTaoAsync(csdl.Factory);

        Assert.Equal(SoDongDayDu, DemDong(csdl));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task KhoiTao_VuAnMauDaDoiTenHoacXoa_KhongNapLai(bool xoa)
    {
        using var csdl = CsdlKiemThu.CoDuLieuMau();
        if (xoa)
        {
            var phien = new PhienLamViec();
            phien.DatNguoiDung(new TaiKhoanDTO { MaTaiKhoan = CsdlKiemThu.Ma.BienKich, TenVaiTro = VaiTroTen.BienKich });
            await new CaseService(csdl.UowFactory, phien, new CaseValidator()).XoaVuAnAsync(CsdlKiemThu.Ma.VuAn);
        }
        else
        {
            csdl.Sua(db => db.VuAns.Single().TenVuAn = "Tên mới");
        }

        await HoSoMatDbInitializer.KhoiTaoAsync(csdl.Factory);

        Assert.Equal(xoa ? Array.Empty<string>() : new[] { "Tên mới" },
            csdl.Doc(db => db.VuAns.Select(v => v.TenVuAn).ToArray()));
    }

    [Fact]
    public async Task KhoiTao_KhongNapDuLieuMau_ChiCoDuLieuCoBan_NapMauSauKhongTrung()
    {
        using var csdl = CsdlKiemThu.Trong();

        await HoSoMatDbInitializer.KhoiTaoAsync(csdl.Factory, napDuLieuMau: false);
        Assert.Equal(new[] { 3, 0, 0, 0, 0, 0, 0, 0, 0, 4, 4 }, DemDong(csdl));

        await HoSoMatDbInitializer.KhoiTaoAsync(csdl.Factory);
        Assert.Equal(SoDongDayDu, DemDong(csdl));
    }

    [Fact]
    public async Task KhoiTao_ThieuViewBangXepHang_TaoLai()
    {
        using var csdl = CsdlKiemThu.CoDuLieuMau();
        csdl.ChayLenh(SqlScripts.XoaViewBangXepHang);

        await HoSoMatDbInitializer.KhoiTaoAsync(csdl.Factory);

        Assert.Equal(3, csdl.Doc(db => db.BangXepHangs.ToList()).Count);
    }

    [Fact]
    public void DuLieuMau_HungThuLaLoc_NanNhanLaKhai_VuAnDaXuatBan()
    {
        using var csdl = CsdlKiemThu.CoDuLieuMau();
        var ma = CsdlKiemThu.Ma;

        var vuAn = csdl.Doc(db => db.VuAns.Include(v => v.NhanVats).Single());

        Assert.Equal(DuLieuMau.TenVuAnMau, vuAn.TenVuAn);
        Assert.Equal(ma.Loc, vuAn.MaHungThu);
        Assert.Equal(ma.BienKich, vuAn.MaNguoiTao);
        Assert.Equal(TrangThaiVuAn.XuatBan, vuAn.TrangThai);
        Assert.Equal(ma.Khai, vuAn.NhanVats.Single(n => n.LaNanNhan).MaNhanVat);
    }

    [Fact]
    public void DuLieuMau_BaManhMoiBatBuoc_VaNguonDung()
    {
        using var csdl = CsdlKiemThu.CoDuLieuMau();
        var ma = CsdlKiemThu.Ma;

        var manhMois = csdl.Doc(db => db.ManhMois.ToList());

        Assert.Equal(new[] { ma.M1, ma.M2, ma.M3 }.Order(),
            manhMois.Where(m => m.LaBatBuoc).Select(m => m.MaManhMoi).Order());
        var m3 = manhMois.Single(m => m.MaManhMoi == ma.M3);
        Assert.Equal(ma.Trang, m3.MaNhanVatNguon);
        Assert.Null(m3.MaDiaDiem);
    }

    [Theory]
    [InlineData(DuLieuMau.TenDangNhapQuanTri, DuLieuMau.MatKhauQuanTri, VaiTroTen.QuanTri)]
    [InlineData(DuLieuMau.TenDangNhapBienKich, DuLieuMau.MatKhauBienKich, VaiTroTen.BienKich)]
    [InlineData(DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi, VaiTroTen.NguoiChoi)]
    public void DuLieuMau_TaiKhoanMacDinh_BamBCryptCost11_DungVaiTro(string ten, string matKhau, string vaiTro)
    {
        using var csdl = CsdlKiemThu.CoDuLieuMau();

        var tk = csdl.Doc(db => db.TaiKhoans.Include(t => t.VaiTro).Single(t => t.TenDangNhap == ten));

        Assert.StartsWith("$2a$11$", tk.MatKhauHash);
        Assert.True(BCrypt.Net.BCrypt.Verify(matKhau, tk.MatKhauHash));
        Assert.Equal(vaiTro, tk.VaiTro.TenVaiTro);
    }
}
