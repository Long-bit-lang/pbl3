using HoSoMat.BLL.Abstractions;
using HoSoMat.BLL.Exceptions;
using HoSoMat.DAL.Entities;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;

namespace HoSoMat.Tests.TangNghiepVu;

public sealed class DieuTraServiceTests : IDisposable
{
    private readonly MoiTruongKiemThu _mt = new();
    private readonly int _luot;

    public DieuTraServiceTests()
        => _luot = _mt.Csdl.ThemLuotChoi(_mt.Ma.NguoiChoi, _mt.Ma.VuAn);

    private MaMau Ma => _mt.Ma;

    public void Dispose() => _mt.Dispose();

    private NguCanhCongCu NguCanh(int? maNhanVat = null, int? bangChung = null)
        => new(Ma.NguoiChoi, _luot, maNhanVat, null, bangChung);

    private bool DaThu(int maManhMoi)
        => _mt.Csdl.Doc(db => db.ManhMoiDaThus.Any(m => m.MaLuotChoi == _luot && m.MaManhMoi == maManhMoi));

    private void DatTinTuong(int maNhanVat, byte tinTuong)
        => _mt.Csdl.Sua(db => db.ThaiDoNPCs.Add(
            new ThaiDoNPC { MaLuotChoi = _luot, MaNhanVat = maNhanVat, DoTinTuong = tinTuong }));

    private void KetThucLuot()
        => _mt.Csdl.Sua(db => db.LuotChois.Single().TrangThai = TrangThaiLuotChoi.Thua);

    private void ThemKetLuan()
        => _mt.Csdl.Sua(db => db.KetLuans.Add(new KetLuan
        {
            MaLuotChoi = _luot,
            MaNhanVatBiBuocToi = Ma.Loc,
            LapLuan = "Lộc bỏ thuốc ngủ vào trà.",
            DungHungThu = true
        }));

    // ---------- Ký ức ----------

    [Fact]
    public async Task TC07_HoiQuanKhiChuaCoBangChung_ChiCoLoiKhaiGia()
    {
        var kyUcs = await _mt.DieuTra.TraCuuKyUcAsync(NguCanh(Ma.Quan), "tối qua anh ở đâu lúc 21h");

        Assert.Contains("chơi game", kyUcs[0].NoiDung);
        Assert.False(kyUcs[0].LaSuThat);
        Assert.DoesNotContain(kyUcs, k => k.NoiDung.Contains("lẻn vào thư phòng"));
        Assert.DoesNotContain(kyUcs, k => k.LaKyUcMoKhoa);
    }

    [Fact]
    public async Task TraCuuKyUc_DaCoKetSat_SuThatMoKhoaDungDau()
    {
        _mt.Csdl.ThemManhMoiDaThu(_luot, Ma.M4);

        var kyUcs = await _mt.DieuTra.TraCuuKyUcAsync(NguCanh(Ma.Quan), "tối qua anh ở đâu lúc 21h");

        Assert.Contains("lẻn vào thư phòng", kyUcs[0].NoiDung);
        Assert.True(kyUcs[0].LaSuThat);
        Assert.True(kyUcs[0].LaKyUcMoKhoa);
    }

    [Fact]
    public async Task TraCuuKyUc_KhongKhopChuDe_TraMoiKyUcDuocPhep()
    {
        var kyUcs = await _mt.DieuTra.TraCuuKyUcAsync(NguCanh(Ma.Quan), "xyz");

        Assert.Equal(5, kyUcs.Count);   // 7 ký ức của Quân trừ 2 ký ức cần M4
    }

    [Fact]
    public async Task TraCuuKyUc_GoKhongDau_VanKhop()
    {
        var kyUcs = await _mt.DieuTra.TraCuuKyUcAsync(NguCanh(Ma.Quan), "no nan co bac");

        Assert.Contains("không nợ ai", kyUcs[0].NoiDung);
    }

    [Fact]
    public async Task LayHoSoNpc_ChiThongTinCongKhai_ThaiDoMacDinh_20TinNhanGanNhat()
    {
        _mt.Csdl.Sua(db =>
        {
            var phien = new PhienThamVan { MaLuotChoi = _luot, MaNhanVat = Ma.Quan };
            for (var i = 0; i < 25; i++)
                phien.TinNhans.Add(new TinNhan { NoiDung = $"câu {i}", ThoiGian = DateTime.Now.AddMinutes(i - 30) });
            db.PhienThamVans.Add(phien);
        });

        var hoSo = await _mt.DieuTra.LayHoSoNpcAsync(NguCanh(Ma.Quan));

        Assert.Equal((50, 20), (hoSo.DoTinTuong, hoSo.DoCangThang));
        Assert.Equal(20, hoSo.LichSu.Count);
        Assert.Equal(("câu 5", "câu 24"), (hoSo.LichSu[0].NoiDung, hoSo.LichSu[^1].NoiDung));
        Assert.Contains("két sắt, tiền", hoSo.ChuDeNhayCam);
        Assert.DoesNotContain("bố, gia đình", hoSo.ChuDeNhayCam);
    }

    // ---------- Phân quyền, nạn nhân ----------

    [Fact]
    public async Task CongCu_LuotChoiCuaNguoiKhac_KhongDuQuyen()
    {
        var nguCanh = new NguCanhCongCu(Ma.BienKich, _luot, Ma.Quan);

        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.DieuTra.LayHoSoNpcAsync(nguCanh));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.DieuTra.TraCuuKyUcAsync(nguCanh, "tối"));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.DieuTra.TietLoManhMoiAsync(nguCanh, Ma.M3));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.DieuTra.CapNhatThaiDoAsync(nguCanh, 1, 1, ""));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.DieuTra.XemSoTayAsync(nguCanh));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.DieuTra.XemManhMoiConThieuAsync(nguCanh));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.DieuTra.DocHoSoKetLuanAsync(nguCanh));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.DieuTra.LuuDanhGiaAsync(nguCanh, 50, "x"));
    }

    [Fact]
    public async Task CongCu_NanNhanHoacNhanVatLa_TuChoi()
    {
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.DieuTra.LayHoSoNpcAsync(NguCanh(Ma.Khai)));
        await Assert.ThrowsAsync<KhongTimThayException>(() => _mt.DieuTra.LayHoSoNpcAsync(NguCanh(9999)));
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.DieuTra.LayHoSoNpcAsync(NguCanh()));
    }

    // ---------- Bằng chứng ----------

    [Fact]
    public async Task XemBangChung_KhongDinhKemTraNull_ChuaCoTrongSoTayBaoLoi()
    {
        Assert.Null(await _mt.DieuTra.XemBangChungAsync(NguCanh(Ma.Quan)));
        await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.DieuTra.XemBangChungAsync(NguCanh(Ma.Quan, Ma.M4)));
    }

    [Fact]
    public async Task XemBangChung_KhongLienQuan_KhongLoGi()
    {
        _mt.Csdl.ThemManhMoiDaThu(_luot, Ma.M5);

        var bangChung = (await _mt.DieuTra.XemBangChungAsync(NguCanh(Ma.Hanh, Ma.M5)))!;

        Assert.False(bangChung.LienQuanDenNhanVat);
        Assert.Empty(bangChung.BiMatBiLo);
        Assert.Empty(bangChung.KyUcMoKhoa);
        Assert.Empty(bangChung.ManhMoiCoTheKhai);
    }

    [Fact]
    public async Task XemBangChung_LienQuan_TraBiMatKyUcVaManhMoiCoTheKhai()
    {
        _mt.Csdl.ThemManhMoiDaThu(_luot, Ma.M1);

        var bangChung = (await _mt.DieuTra.XemBangChungAsync(NguCanh(Ma.Trang, Ma.M1)))!;

        Assert.True(bangChung.LienQuanDenNhanVat);
        Assert.Single(bangChung.BiMatBiLo);
        Assert.Equal(2, bangChung.KyUcMoKhoa.Count);
        Assert.Equal(Ma.M3, Assert.Single(bangChung.ManhMoiCoTheKhai).MaManhMoi);
    }

    // ---------- Tiết lộ manh mối ----------

    [Fact]
    public async Task TC10_TietLoKhiChuaDuDieuKien_TuChoiVaKhongGhi()
    {
        var kq = await _mt.DieuTra.TietLoManhMoiAsync(NguCanh(Ma.Trang), Ma.M3);

        Assert.False(kq.ThanhCong);
        Assert.StartsWith("Hệ thống từ chối", kq.ThongDiep);
        Assert.Null(kq.ManhMoi);
        Assert.False(DaThu(Ma.M3));
    }

    [Fact]
    public async Task TietLo_DaCoBangChungMoKhoa_GhiThamVan_GoiLaiKhongTrung()
    {
        _mt.Csdl.ThemManhMoiDaThu(_luot, Ma.M1);

        var lan1 = await _mt.DieuTra.TietLoManhMoiAsync(NguCanh(Ma.Trang), Ma.M3);
        var lan2 = await _mt.DieuTra.TietLoManhMoiAsync(NguCanh(Ma.Trang), Ma.M3);

        Assert.True(lan1.ThanhCong);
        Assert.Equal((NguonThuManhMoi.ThamVan, "Nguyễn Thu Trang"), (lan1.ManhMoi!.NguonThu, lan1.ManhMoi.TenNguon));
        Assert.Equal("Thám tử đã biết điều này.", lan2.ThongDiep);
        Assert.Equal(2, _mt.Csdl.Doc(db => db.ManhMoiDaThus.Count()));
    }

    [Theory]
    [InlineData(59, false)]
    [InlineData(60, true)]
    public async Task TietLo_TheoNguongTinTuong(byte tinTuong, bool duocPhep)
    {
        DatTinTuong(Ma.Trang, tinTuong);

        Assert.Equal(duocPhep, await _mt.DieuTra.DuocPhepTietLoAsync(_luot, Ma.Trang, Ma.M3));
        Assert.Equal(duocPhep, (await _mt.DieuTra.TietLoManhMoiAsync(NguCanh(Ma.Trang), Ma.M3)).ThanhCong);
        Assert.Equal(duocPhep, DaThu(Ma.M3));
    }

    [Fact]
    public async Task TietLo_KhongPhaiNguonCuaManhMoi_HoacLuotDaKetThuc_TuChoi()
    {
        DatTinTuong(Ma.Loc, 100);
        DatTinTuong(Ma.Trang, 100);

        Assert.False((await _mt.DieuTra.TietLoManhMoiAsync(NguCanh(Ma.Loc), Ma.M3)).ThanhCong);
        Assert.False((await _mt.DieuTra.TietLoManhMoiAsync(NguCanh(Ma.Trang), Ma.M1)).ThanhCong);
        KetThucLuot();
        Assert.False((await _mt.DieuTra.TietLoManhMoiAsync(NguCanh(Ma.Trang), Ma.M3)).ThanhCong);
        Assert.False(DaThu(Ma.M3));
    }

    // ---------- Thái độ ----------

    [Fact]
    public async Task CapNhatThaiDo_CongDonVaKepTrongKhoang0Den100()
    {
        var lan1 = await _mt.DieuTra.CapNhatThaiDoAsync(NguCanh(Ma.Quan), 10, -10, "thân thiện");
        for (var i = 0; i < 6; i++)
            await _mt.DieuTra.CapNhatThaiDoAsync(NguCanh(Ma.Quan), 10, -10, "");
        var cuoi = await _mt.DieuTra.CapNhatThaiDoAsync(NguCanh(Ma.Quan), 0, 0, "");

        Assert.Equal((60, 10), (lan1.DoTinTuong, lan1.DoCangThang));
        Assert.Equal((100, 0), (cuoi.DoTinTuong, cuoi.DoCangThang));
    }

    [Theory]
    [InlineData(11, 0)]
    [InlineData(0, -11)]
    public async Task CapNhatThaiDo_VuotBienMoiLan_BaoLoi(int tinTuong, int cangThang)
        => await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.DieuTra.CapNhatThaiDoAsync(NguCanh(Ma.Quan), tinTuong, cangThang, ""));

    [Fact]
    public async Task CapNhatThaiDo_LuotDaKetThuc_BaoLoi()
    {
        KetThucLuot();

        await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.DieuTra.CapNhatThaiDoAsync(NguCanh(Ma.Quan), 1, 1, ""));
    }

    // ---------- Trợ lý ----------

    [Fact]
    public async Task XemSoTay_KhongGomNanNhan_CoCoDaThamVan()
    {
        _mt.Csdl.ThemManhMoiDaThu(_luot, Ma.M1);
        _mt.Csdl.Sua(db =>
        {
            var phien = new PhienThamVan { MaLuotChoi = _luot, MaNhanVat = Ma.Quan };
            phien.TinNhans.Add(new TinNhan { NoiDung = "hỏi" });
            db.PhienThamVans.Add(phien);
        });

        var soTay = await _mt.DieuTra.XemSoTayAsync(NguCanh());

        Assert.Equal(4, soTay.NhanVats.Count);
        Assert.DoesNotContain(soTay.NhanVats, n => n.LaNanNhan);
        Assert.Equal(Ma.Quan, Assert.Single(soTay.NhanVats, n => n.DaThamVan).MaNhanVat);
        Assert.Equal("Thư phòng", Assert.Single(soTay.ManhMois).TenNguon);
        Assert.Equal((1, 3), (soTay.SoCauHoiDaHoi, soTay.SoGoiYConLai));
    }

    [Fact]
    public async Task XemManhMoiConThieu_ChiSoLuongVaLoai()
    {
        var dau = await _mt.DieuTra.XemManhMoiConThieuAsync(NguCanh());
        _mt.Csdl.ThemManhMoiDaThu(_luot, Ma.M1, Ma.M4);
        var sau = await _mt.DieuTra.XemManhMoiConThieuAsync(NguCanh());

        Assert.Equal(3, dau.SoLuongConThieu);
        Assert.Equal(1, dau.TheoLoai[LoaiManhMoi.LoiKhai]);
        Assert.Equal(2, sau.SoLuongConThieu);
        Assert.False(sau.TheoLoai.ContainsKey(LoaiManhMoi.VatChung));
    }

    // ---------- Thẩm phán ----------

    [Fact]
    public async Task DocHoSo_ChuaKetLuan_BaoLoi_DaKetLuanThiCoDapAn()
    {
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.DieuTra.DocHoSoKetLuanAsync(NguCanh()));
        ThemKetLuan();

        var hoSo = await _mt.DieuTra.DocHoSoKetLuanAsync(NguCanh());

        Assert.Equal("Phạm Văn Lộc", hoSo.TenHungThu);
        Assert.Equal("Phạm Văn Lộc", hoSo.TenNghiPhamBiBuocToi);
        Assert.Equal(10, hoSo.DongThoiGianThat.Count);
        Assert.Equal(3, hoSo.ManhMoiBatBuoc.Count);
    }

    [Theory]
    [InlineData(-1, "ổn")]
    [InlineData(101, "ổn")]
    [InlineData(50, "  ")]
    public async Task LuuDanhGia_DuLieuSai_BaoLoi(int diem, string nhanXet)
    {
        ThemKetLuan();

        await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.DieuTra.LuuDanhGiaAsync(NguCanh(), diem, nhanXet));
    }

    [Fact]
    public async Task LuuDanhGia_CanKetLuanVaLuotDangChoi_LuuDiemNhanXet()
    {
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.DieuTra.LuuDanhGiaAsync(NguCanh(), 50, "x"));
        ThemKetLuan();
        await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.DieuTra.LuuDanhGiaAsync(NguCanh(), 50, new string('a', 2001)));

        await _mt.DieuTra.LuuDanhGiaAsync(NguCanh(), 90, " Tốt ");
        var ketLuan = _mt.Csdl.Doc(db => db.KetLuans.Single());
        Assert.Equal(((byte?)90, "Tốt"), (ketLuan.DiemLapLuan, ketLuan.NhanXetAI));

        KetThucLuot();
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.DieuTra.LuuDanhGiaAsync(NguCanh(), 10, "x"));
    }
}
