using HoSoMat.BLL.Exceptions;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.Tests.TangNghiepVu;

public sealed class DraftServiceTests : IDisposable
{
    private readonly MoiTruongKiemThu _mt = new();
    private MaMau Ma => _mt.Ma;

    public DraftServiceTests() => _mt.LaBienKich();

    public void Dispose() => _mt.Dispose();

    private static YeuCauSinhVuAnDTO YeuCau() => new() { BoiCanh = "Nhà máy ngoại ô", SoNghiPham = 4, DoKho = 3 };

    private int SoVuAn() => _mt.Csdl.Doc(db => db.VuAns.Count());

    private DAL.Entities.BanNhapVuAn DocBanNhap() => _mt.Csdl.Doc(db => db.BanNhapVuAns.Single());

    private async Task<BanNhapVuAnDTO> SinhHaiHungThu()
    {
        _mt.BienKich.KetQua!.NhanVat[2].LaHungThu = true;
        return await _mt.BanNhap.SinhBanNhapAsync(YeuCau());
    }

    // ---------- UC16: sinh bản nháp ----------

    [Fact]
    public async Task TC17_SinhVuAn4NghiPham_LuuChoDuyet()
    {
        var bn = await _mt.BanNhap.SinhBanNhapAsync(YeuCau());

        Assert.Equal((TrangThaiBanNhap.ChoDuyet, "Bóng tối trong kho lạnh", true, true),
            (bn.TrangThai, bn.TenVuAn, bn.KiemTra.HopLe, bn.CoTheDuyet));
        var trongCsdl = DocBanNhap();
        Assert.Equal(Ma.BienKich, trongCsdl.MaNguoiYeuCau);
        Assert.Equal(5, JsonVuAnNhap.DocJson(trongCsdl.NoiDungJson).NhanVat.Count);
        Assert.Contains("Nhà máy ngoại ô", trongCsdl.YeuCauDauVao);
        Assert.Equal(1, SoVuAn());   // chưa tạo vụ án thật
        Assert.Equal(bn.MaBanNhap, Assert.Single(await _mt.BanNhap.LayDanhSachAsync("ChoDuyet")).MaBanNhap);
        Assert.Empty(await _mt.BanNhap.LayDanhSachAsync(TrangThaiBanNhap.DaDuyet));
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.BanNhap.LayDanhSachAsync("Khac"));
    }

    [Theory]
    [InlineData("", 4, 3)]
    [InlineData("Bối cảnh", 2, 3)]
    [InlineData("Bối cảnh", 6, 3)]
    [InlineData("Bối cảnh", 4, 0)]
    [InlineData("Bối cảnh", 4, 6)]
    public async Task SinhBanNhap_YeuCauSai_KhongGoiAgent(string boiCanh, int soNghiPham, int doKho)
    {
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.BanNhap.SinhBanNhapAsync(
            new YeuCauSinhVuAnDTO { BoiCanh = boiCanh, SoNghiPham = soNghiPham, DoKho = doKho }));

        Assert.Equal(0, _mt.BienKich.SoLanGoi);
    }

    [Fact]
    public async Task SinhBanNhap_HetLuot_KhongGoiAgent()
    {
        _mt.DatHanMuc(LoaiAgent.BienKich, 0);

        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.BanNhap.SinhBanNhapAsync(YeuCau()));

        Assert.Equal(0, _mt.BienKich.SoLanGoi);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SinhBanNhap_AgentLoiHoacKhongTraNoiDung_BaoLoiKhongLuu(bool nemLoi)
    {
        if (nemLoi) _mt.BienKich.Loi = new HttpRequestException("mất mạng");
        else _mt.BienKich.KetQua = null;

        var loi = await Assert.ThrowsAsync<NghiepVuException>(() => _mt.BanNhap.SinhBanNhapAsync(YeuCau()));

        if (nemLoi) Assert.Contains("mất mạng", loi.Message);
        Assert.Equal(0, _mt.Csdl.Doc(db => db.BanNhapVuAns.Count()));
    }

    // ---------- UC17: duyệt, từ chối, sửa ----------

    [Fact]
    public async Task TC18_BanNhapHaiHungThu_KhongChoDuyet()
    {
        var bn = await SinhHaiHungThu();

        Assert.False(bn.KiemTra.HopLe);
        Assert.False(bn.CoTheDuyet);
        // Dù kết quả kiểm tra đã lưu bị sửa thành hợp lệ, DuyetAsync vẫn kiểm tra lại.
        _mt.Csdl.Sua(db => db.BanNhapVuAns.Single().KetQuaKiemTra = "{\"hop_le\": true}");
        var loi = await Assert.ThrowsAsync<NghiepVuException>(() => _mt.BanNhap.DuyetAsync(bn.MaBanNhap));
        Assert.Contains("đúng một hung thủ", loi.Message);
        Assert.Equal(1, SoVuAn());
        Assert.Equal(TrangThaiBanNhap.ChoDuyet, DocBanNhap().TrangThai);
    }

    [Fact]
    public async Task TC19_DuyetBanNhapHopLe_TaoVuAnTrongMotGiaoDich()
    {
        var bn = await _mt.BanNhap.SinhBanNhapAsync(YeuCau());

        var maVuAn = await _mt.BanNhap.DuyetAsync(bn.MaBanNhap);

        var vuAn = await _mt.VuAn.LayChiTietAsync(maVuAn);
        Assert.Equal((TrangThaiVuAn.Nhap, Ma.BienKich), (vuAn.TrangThai, vuAn.MaNguoiTao));
        Assert.Equal((5, 2, 3, 2), (vuAn.NhanVats.Count, vuAn.DiaDiems.Count, vuAn.ManhMois.Count,
            vuAn.DongThoiGians.Count));
        var hungThu = vuAn.NhanVats.Single(n => n.MaNhanVat == vuAn.MaHungThu);
        Assert.Equal("Vũ Thị Bích", hungThu.HoTen);
        var soQuy = vuAn.ManhMois.Single(m => m.TenManhMoi == "Sổ quỹ");
        Assert.Equal(soQuy.MaManhMoi, Assert.Single(hungThu.BiMats).MaManhMoiMoKhoa);
        var chiaKhoa = vuAn.ManhMois.Single(m => m.TenManhMoi == "Chìa khóa kho");
        Assert.Equal(("Kho lạnh", true), (chiaKhoa.TenDiaDiem, chiaKhoa.LaBatBuoc));
        Assert.Equal(chiaKhoa.MaManhMoi, hungThu.KyUcs.Single(k => k.LaSuThat).MaManhMoiDieuKien);
        Assert.Equal("Ngô Văn Cường", vuAn.ManhMois.Single(m => m.Loai == LoaiManhMoi.LoiKhai).TenNhanVatNguon);
        Assert.Equal(new[] { new TimeOnly(9, 5), new TimeOnly(21, 0) }, vuAn.DongThoiGians.Select(s => s.ThoiDiem));
        var trongCsdl = DocBanNhap();
        Assert.Equal((TrangThaiBanNhap.DaDuyet, (int?)maVuAn, (int?)Ma.BienKich),
            (trongCsdl.TrangThai, trongCsdl.MaVuAnTao, trongCsdl.MaNguoiDuyet));
        Assert.NotNull(trongCsdl.NgayDuyet);
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.BanNhap.DuyetAsync(bn.MaBanNhap));
        await _mt.VuAn.DoiTrangThaiAsync(maVuAn, TrangThaiVuAn.XuatBan);
    }

    [Fact]
    public async Task TC19_LoiGiuaChung_HoanTacToanBo()
    {
        var bn = await _mt.BanNhap.SinhBanNhapAsync(YeuCau());
        // Lỗi ở bước ghi dòng thời gian (sau khi đã ghi vụ án, địa điểm, nhân vật, manh mối...).
        _mt.Csdl.ChayLenh("CREATE TRIGGER chan BEFORE INSERT ON DongThoiGian BEGIN SELECT RAISE(ABORT, 'loi gia lap'); END");

        var loi = await Assert.ThrowsAsync<NghiepVuException>(() => _mt.BanNhap.DuyetAsync(bn.MaBanNhap));

        Assert.Contains("hoàn tác", loi.Message);
        Assert.Equal((1, 5, 5, 5), _mt.Csdl.Doc(db =>
            (db.VuAns.Count(), db.NhanVats.Count(), db.DiaDiems.Count(), db.ManhMois.Count())));
        var trongCsdl = DocBanNhap();
        Assert.Equal((TrangThaiBanNhap.ChoDuyet, (int?)null), (trongCsdl.TrangThai, trongCsdl.MaVuAnTao));
    }

    [Fact]
    public async Task TC04_NguoiChoiGoiDuyetBanNhap_KhongDuQuyen()
    {
        var bn = await _mt.BanNhap.SinhBanNhapAsync(YeuCau());
        _mt.LaNguoiChoi();

        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.BanNhap.DuyetAsync(bn.MaBanNhap));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.BanNhap.TuChoiAsync(bn.MaBanNhap, ""));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.BanNhap.SinhBanNhapAsync(YeuCau()));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.BanNhap.LayDanhSachAsync());
        Assert.Equal(1, SoVuAn());
    }

    [Fact]
    public async Task BanNhapCuaBienKichKhac_KhongDuQuyen()
    {
        var bn = await _mt.BanNhap.SinhBanNhapAsync(YeuCau());
        _mt.Csdl.ThemTaiKhoan("bk2", VaiTroTen.BienKich);
        _mt.DangNhapLam("bk2");

        Assert.Empty(await _mt.BanNhap.LayDanhSachAsync());
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.BanNhap.LayChiTietAsync(bn.MaBanNhap));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.BanNhap.DuyetAsync(bn.MaBanNhap));
        await Assert.ThrowsAsync<KhongTimThayException>(() => _mt.BanNhap.LayChiTietAsync(999));
    }

    [Fact]
    public async Task TuChoi_GhiChu_SauDoKhongSuaKhongDuyetDuoc()
    {
        var bn = await _mt.BanNhap.SinhBanNhapAsync(YeuCau());
        await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.BanNhap.TuChoiAsync(bn.MaBanNhap, new string('a', 501)));

        await _mt.BanNhap.TuChoiAsync(bn.MaBanNhap, "  Nội dung trùng lặp  ");

        var sau = await _mt.BanNhap.LayChiTietAsync(bn.MaBanNhap);
        Assert.Equal((TrangThaiBanNhap.TuChoi, "Nội dung trùng lặp"), (sau.TrangThai, sau.GhiChuDuyet));
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.BanNhap.DuyetAsync(bn.MaBanNhap));
        await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.BanNhap.CapNhatNoiDungAsync(bn.MaBanNhap, bn.NoiDungJson));
    }

    [Fact]
    public async Task CapNhatNoiDung_SuaHetLoi_DuyetDuoc_JsonHongBaoLoi()
    {
        var bn = await SinhHaiHungThu();
        await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.BanNhap.CapNhatNoiDungAsync(bn.MaBanNhap, "{ hỏng"));

        // Chấp nhận JSON bọc trong khối mã như mô hình hay trả.
        var sua = "```json\n" + JsonVuAnNhap.GhiJson(VuAnNhapMau.HopLe()) + "\n```";
        var sau = await _mt.BanNhap.CapNhatNoiDungAsync(bn.MaBanNhap, sua);

        Assert.True(sau.CoTheDuyet);
        Assert.StartsWith("{", DocBanNhap().NoiDungJson);
        Assert.True(await _mt.BanNhap.DuyetAsync(bn.MaBanNhap) > Ma.VuAn);
    }
}
