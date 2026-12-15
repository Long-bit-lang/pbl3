using HoSoMat.BLL.Exceptions;
using HoSoMat.DAL.Entities;
using HoSoMat.DAL.Seed;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;

namespace HoSoMat.Tests.TangNghiepVu;

public sealed class CaseServiceTests : IDisposable
{
    private readonly MoiTruongKiemThu _mt = new();
    private MaMau Ma => _mt.Ma;

    public CaseServiceTests() => _mt.LaBienKich();

    public void Dispose() => _mt.Dispose();

    private static VuAnDTO VuAnMoi(string ten = "Vụ án thử") => new()
    {
        TenVuAn = ten,
        TomTat = "Tóm tắt.",
        BoiCanh = "Bối cảnh.",
        DoKho = 2,
        DongCo = "Ghen tuông."
    };

    private static NhanVatDTO NhanVatMoi(int maVuAn, string hoTen, bool nanNhan = false) => new()
    {
        MaVuAn = maVuAn,
        HoTen = hoTen,
        TinhCach = "Ít nói",
        CachNoiChuyen = "Chậm",
        LaNanNhan = nanNhan
    };

    [Theory]
    [InlineData(null)]
    [InlineData("nguoichoi")]
    [InlineData("quantri")]
    public async Task PhanQuyen_ChiBienKich(string? tenDangNhap)
    {
        _mt.Phien.DangXuat();
        if (tenDangNhap is not null) _mt.DangNhapLam(tenDangNhap);
        var sv = _mt.VuAn;
        var cacThaoTac = new Func<Task>[]
        {
            () => sv.LayVuAnCuaToiAsync(),
            () => sv.LayChiTietAsync(Ma.VuAn),
            () => sv.TaoVuAnAsync(VuAnMoi()),
            () => sv.CapNhatVuAnAsync(VuAnMoi()),
            () => sv.XoaVuAnAsync(Ma.VuAn),
            () => sv.KiemTraAsync(Ma.VuAn),
            () => sv.DoiTrangThaiAsync(Ma.VuAn, TrangThaiVuAn.An),
            () => sv.ThemNhanVatAsync(new NhanVatDTO()),
            () => sv.XoaManhMoiAsync(Ma.M5),
            () => sv.XoaDiaDiemAsync(Ma.NhaBep),
            () => sv.XoaSuKienAsync(1),
            () => sv.XoaBiMatAsync(1),
            () => sv.XoaKyUcAsync(1)
        };

        foreach (var thaoTac in cacThaoTac)
            await Assert.ThrowsAsync<KhongDuQuyenException>(thaoTac);
    }

    [Fact]
    public async Task BienKichKhac_KhongDuocDungVaoVuAnKhongPhaiCuaMinh()
    {
        _mt.Csdl.ThemTaiKhoan("bk2", VaiTroTen.BienKich);
        _mt.DangNhapLam("bk2");

        Assert.Empty(await _mt.VuAn.LayVuAnCuaToiAsync());
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.VuAn.LayChiTietAsync(Ma.VuAn));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.VuAn.XoaVuAnAsync(Ma.VuAn));
        await Assert.ThrowsAsync<KhongDuQuyenException>(
            () => _mt.VuAn.DoiTrangThaiAsync(Ma.VuAn, TrangThaiVuAn.An));
        await Assert.ThrowsAsync<KhongDuQuyenException>(
            () => _mt.VuAn.ThemNhanVatAsync(NhanVatMoi(Ma.VuAn, "X")));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.VuAn.XoaManhMoiAsync(Ma.M5));
    }

    [Fact]
    public async Task LayChiTiet_CoDayDuNoiDungKeCaDapAn()
    {
        var vuAn = await _mt.VuAn.LayChiTietAsync(Ma.VuAn);

        Assert.Equal((5, 5, 5, 13), (vuAn.DiaDiems.Count, vuAn.NhanVats.Count, vuAn.ManhMois.Count,
            vuAn.DongThoiGians.Count));
        Assert.Equal(Ma.Loc, vuAn.MaHungThu);
        Assert.Equal(7, vuAn.NhanVats.Single(n => n.MaNhanVat == Ma.Quan).KyUcs.Count);
        Assert.Equal("Nguyễn Thu Trang", vuAn.ManhMois.Single(m => m.MaManhMoi == Ma.M3).TenNhanVatNguon);
    }

    [Theory]
    [InlineData("TenRong")]
    [InlineData("TenDai")]
    [InlineData("DoKho6")]
    public async Task TaoVuAn_DuLieuSai_BaoLoi(string truongHop)
    {
        var dto = VuAnMoi();
        if (truongHop == "TenRong") dto.TenVuAn = "  ";
        if (truongHop == "TenDai") dto.TenVuAn = new string('a', 151);
        if (truongHop == "DoKho6") dto.DoKho = 6;

        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.TaoVuAnAsync(dto));

        Assert.Equal(1, _mt.Csdl.Doc(db => db.VuAns.Count()));
    }

    [Fact]
    public async Task SoanVuAnMoi_TuDauDenXuatBan_RoiChoiDuoc()
    {
        var sv = _mt.VuAn;
        var vuAn = await sv.TaoVuAnAsync(VuAnMoi());
        Assert.Equal((TrangThaiVuAn.Nhap, Ma.BienKich), (vuAn.TrangThai, vuAn.MaNguoiTao));
        var thieu = await Assert.ThrowsAsync<NghiepVuException>(
            () => sv.DoiTrangThaiAsync(vuAn.MaVuAn, TrangThaiVuAn.XuatBan));
        Assert.Contains("hung thủ", thieu.Message);

        var phong = await sv.ThemDiaDiemAsync(new DiaDiemDTO { MaVuAn = vuAn.MaVuAn, TenDiaDiem = "Phòng" });
        await sv.ThemNhanVatAsync(NhanVatMoi(vuAn.MaVuAn, "Nạn nhân", nanNhan: true));
        var hungThu = await sv.ThemNhanVatAsync(NhanVatMoi(vuAn.MaVuAn, "Hung thủ"));
        var chung = await sv.ThemNhanVatAsync(NhanVatMoi(vuAn.MaVuAn, "Nhân chứng"));
        ManhMoiDTO Mm(string ten) => new()
        {
            MaVuAn = vuAn.MaVuAn,
            TenManhMoi = ten,
            MoTa = "Mô tả",
            MaDiaDiem = phong.MaDiaDiem,
            LaBatBuoc = true
        };
        var mm1 = await sv.ThemManhMoiAsync(Mm("Dao"));
        await sv.ThemManhMoiAsync(Mm("Thư"));
        await sv.ThemBiMatAsync(new BiMatDTO
        {
            MaNhanVat = hungThu.MaNhanVat,
            NoiDung = "Là hung thủ.",
            MucDo = 3,
            MaManhMoiMoKhoa = mm1.MaManhMoi
        });
        await sv.ThemKyUcAsync(new KyUcDTO
        {
            MaNhanVat = hungThu.MaNhanVat,
            ChuDe = "ở đâu",
            NoiDung = "Lúc 21h tôi ngủ.",
            LaSuThat = false
        });
        var suKien = await sv.ThemSuKienAsync(new SuKienDTO
        {
            MaVuAn = vuAn.MaVuAn,
            ThoiDiem = new TimeOnly(21, 0),
            MoTa = "Gây án",
            MaNhanVat = hungThu.MaNhanVat,
            MaDiaDiem = phong.MaDiaDiem
        });
        vuAn.MaHungThu = hungThu.MaNhanVat;
        await sv.CapNhatVuAnAsync(vuAn);
        await sv.DoiTrangThaiAsync(vuAn.MaVuAn, TrangThaiVuAn.XuatBan);

        Assert.Equal("Phòng", suKien.TenDiaDiem);
        Assert.Equal("Phòng", mm1.TenDiaDiem);
        Assert.NotEqual(0, chung.MaNhanVat);
        _mt.LaNguoiChoi();
        Assert.Contains(await _mt.Game.LayDanhSachVuAnAsync(), v => v.MaVuAn == vuAn.MaVuAn && v.SoNghiPham == 2);
    }

    [Fact]
    public async Task DoiTrangThai_GiaTriLaBaoLoi_AnKhongCanKiemTra()
    {
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.DoiTrangThaiAsync(Ma.VuAn, "Khac"));

        await _mt.VuAn.DoiTrangThaiAsync(Ma.VuAn, TrangThaiVuAn.An);

        Assert.Equal(TrangThaiVuAn.An, _mt.Csdl.Doc(db => db.VuAns.Single()).TrangThai);
        Assert.True((await _mt.VuAn.KiemTraAsync(Ma.VuAn)).HopLe);
        await _mt.VuAn.DoiTrangThaiAsync(Ma.VuAn, TrangThaiVuAn.XuatBan);
    }

    [Fact]
    public async Task CapNhatVuAn_HungThuPhaiLaNghiPham_DangXuatBanKhongDuocBoHungThu()
    {
        var vuAn = await _mt.VuAn.LayChiTietAsync(Ma.VuAn);

        foreach (var sai in new int?[] { Ma.Khai, 999, null })
        {
            vuAn.MaHungThu = sai;
            await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.CapNhatVuAnAsync(vuAn));
        }
        vuAn.MaHungThu = Ma.Quan;
        await _mt.VuAn.CapNhatVuAnAsync(vuAn);
        Assert.Equal(Ma.Quan, _mt.Csdl.Doc(db => db.VuAns.Single()).MaHungThu);

        await _mt.VuAn.DoiTrangThaiAsync(Ma.VuAn, TrangThaiVuAn.Nhap);
        vuAn.MaHungThu = null;
        await _mt.VuAn.CapNhatVuAnAsync(vuAn);
        Assert.Null(_mt.Csdl.Doc(db => db.VuAns.Single()).MaHungThu);
    }

    [Fact]
    public async Task XoaVuAn_DaCoNguoiChoi_TuChoi_GiuNguyen()
    {
        _mt.Csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn);

        var loi = await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.XoaVuAnAsync(Ma.VuAn));

        Assert.Contains("Ẩn", loi.Message);
        Assert.Equal(Ma.Loc, _mt.Csdl.Doc(db => db.VuAns.Single()).MaHungThu);
    }

    [Fact]
    public async Task XoaVuAn_ChuaCoNguoiChoi_XoaToanBo()
    {
        await _mt.VuAn.XoaVuAnAsync(Ma.VuAn);

        Assert.Empty(await _mt.VuAn.LayVuAnCuaToiAsync());
        Assert.Equal(0, _mt.Csdl.Doc(db => db.NhanVats.Count() + db.ManhMois.Count() + db.KyUcs.Count()));
        await Assert.ThrowsAsync<KhongTimThayException>(() => _mt.VuAn.XoaVuAnAsync(Ma.VuAn));
    }

    // ---------- Lượt chơi thử của chính tác giả ----------

    /// <summary>
    /// Một lượt chơi thử của biên kịch trên vụ án mẫu, đủ mọi loại bản ghi con (phiên + tin nhắn đính kèm bằng chứng,
    /// manh mối đã thu, thái độ, kết luận, gợi ý đã nhận) và một dòng nhật ký agent gắn với lượt.
    /// </summary>
    private void ChoiThuDayDu()
    {
        var luot = _mt.Csdl.ThemLuotChoi(Ma.BienKich, Ma.VuAn, TrangThaiLuotChoi.Thang, 900);
        _mt.Csdl.ThemManhMoiDaThu(luot, Ma.M1);
        _mt.Csdl.ThemAgentLog(Ma.BienKich, LoaiAgent.NPC);
        _mt.Csdl.Sua(db =>
        {
            db.AgentLogs.Single().MaLuotChoi = luot;
            db.PhienThamVans.Add(new PhienThamVan
            {
                MaLuotChoi = luot,
                MaNhanVat = Ma.Hanh,
                TinNhans = { new TinNhan { NoiDung = "Bà thấy gì?", MaManhMoiDinhKem = Ma.M1 } },
            });
            db.ThaiDoNPCs.Add(new ThaiDoNPC { MaLuotChoi = luot, MaNhanVat = Ma.Hanh });
            db.KetLuans.Add(new KetLuan { MaLuotChoi = luot, MaNhanVatBiBuocToi = Ma.Hanh, LapLuan = "Thử." });
            db.GoiYDaNhans.Add(new GoiYDaNhan { MaLuotChoi = luot, CapDo = 1, NoiDung = "Gợi ý thử." });
        });
    }

    private int DemDuLieuChoi() => _mt.Csdl.Doc(db => db.LuotChois.Count() + db.PhienThamVans.Count() +
        db.TinNhans.Count() + db.ManhMoiDaThus.Count() + db.ThaiDoNPCs.Count() + db.KetLuans.Count() +
        db.GoiYDaNhans.Count());

    [Fact]
    public async Task XoaVuAn_ChiCoLuotChoiThuCuaTacGia_XoaCaLuotChoi_GiuNhatKy()
    {
        ChoiThuDayDu();
        Assert.Equal(7, DemDuLieuChoi());

        await _mt.VuAn.XoaVuAnAsync(Ma.VuAn);

        Assert.Equal(0, DemDuLieuChoi());
        Assert.Equal(0, _mt.Csdl.Doc(db => db.VuAns.Count() + db.NhanVats.Count() + db.ManhMois.Count()));
        Assert.Null(_mt.Csdl.Doc(db => db.AgentLogs.Single()).MaLuotChoi);
    }

    [Fact]
    public async Task XoaNhanVat_ChiCoLuotChoiThuCuaTacGia_XoaLuotChoiRoiXoaNhanVat()
    {
        ChoiThuDayDu();
        _mt.Csdl.ChayLenh($"DELETE FROM DongThoiGian WHERE MaNhanVat = {Ma.Hanh}");

        await _mt.VuAn.XoaNhanVatAsync(Ma.Hanh);

        Assert.Equal(0, DemDuLieuChoi());
        Assert.Equal(4, _mt.Csdl.Doc(db => db.NhanVats.Count()));
        Assert.Null(_mt.Csdl.Doc(db => db.AgentLogs.Single()).MaLuotChoi);
    }

    [Fact]
    public async Task XoaNhanVat_LamVuAnXuatBanKhongHopLe_HoanTacCaLuotChoiThu()
    {
        ChoiThuDayDu();
        _mt.Csdl.ChayLenh($"DELETE FROM DongThoiGian WHERE MaNhanVat = {Ma.Khai}");

        var loi = await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.XoaNhanVatAsync(Ma.Khai));

        Assert.Contains("đúng một nạn nhân", loi.Message);
        Assert.Equal(7, DemDuLieuChoi());
        Assert.Equal(5, _mt.Csdl.Doc(db => db.NhanVats.Count()));
        Assert.NotNull(_mt.Csdl.Doc(db => db.AgentLogs.Single()).MaLuotChoi);
    }

    [Fact]
    public async Task XoaVuAnHoacNhanVat_CoNguoiChoiKhac_TuChoi_GiuCaLuotChoiThu()
    {
        ChoiThuDayDu();
        _mt.Csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn, TrangThaiLuotChoi.Bo);
        _mt.Csdl.ChayLenh($"DELETE FROM DongThoiGian WHERE MaNhanVat = {Ma.Hanh}");

        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.XoaVuAnAsync(Ma.VuAn));
        var loi = await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.XoaNhanVatAsync(Ma.Hanh));

        Assert.Contains("người chơi", loi.Message);
        Assert.Equal(8, DemDuLieuChoi());
        Assert.Equal(5, _mt.Csdl.Doc(db => db.NhanVats.Count()));
    }

    // ---------- Sửa vụ án đang xuất bản ----------

    [Fact]
    public async Task SuaVuAnDangXuatBan_LamKhongHopLe_TuChoiVaHoanTac()
    {
        var vuAn = await _mt.VuAn.LayChiTietAsync(Ma.VuAn);
        var quan = vuAn.NhanVats.Single(n => n.MaNhanVat == Ma.Quan);
        quan.LaNanNhan = true;
        var biMat = new BiMatDTO { MaNhanVat = Ma.Loc, NoiDung = "Bí mật chưa có khóa.", MucDo = 3 };
        vuAn.TenVuAn = "Tên mới";
        vuAn.MaHungThu = Ma.Hanh; // lời khai giả của bà Hạnh không nhắc giờ giấc
        var cacThaoTac = new (Func<Task> ThaoTac, string Loi)[]
        {
            (() => _mt.VuAn.CapNhatVuAnAsync(vuAn), "lời khai giả"),
            (() => _mt.VuAn.ThemNhanVatAsync(NhanVatMoi(Ma.VuAn, "Người thứ sáu", nanNhan: true)), "đúng một nạn nhân"),
            (() => _mt.VuAn.CapNhatNhanVatAsync(quan), "đúng một nạn nhân"),
            (() => _mt.VuAn.ThemBiMatAsync(biMat), "manh mối mở khóa"),
        };

        foreach (var (thaoTac, mongDoi) in cacThaoTac)
        {
            var loi = await Assert.ThrowsAsync<NghiepVuException>(thaoTac);
            Assert.StartsWith("Vụ án đang xuất bản: thay đổi này làm vụ án không hợp lệ (", loi.Message);
            Assert.Contains(mongDoi, loi.Message);
            Assert.EndsWith("Hãy chuyển về Nháp trước khi sửa.", loi.Message);
        }

        var sau = await _mt.VuAn.LayChiTietAsync(Ma.VuAn);
        Assert.Equal((DuLieuMau.TenVuAnMau, (int?)Ma.Loc), (sau.TenVuAn, sau.MaHungThu));
        Assert.Equal((5, 1), (sau.NhanVats.Count, sau.NhanVats.Count(n => n.LaNanNhan)));
        Assert.Equal(5, _mt.Csdl.Doc(db => db.BiMats.Count()));

        // Chuyển về Nháp thì sửa dở dang được.
        await _mt.VuAn.DoiTrangThaiAsync(Ma.VuAn, TrangThaiVuAn.Nhap);
        await _mt.VuAn.ThemBiMatAsync(biMat);
        Assert.Equal(6, _mt.Csdl.Doc(db => db.BiMats.Count()));
    }

    [Fact]
    public async Task SuaVuAnDangXuatBan_ChiSinhCanhBao_ChoQua()
    {
        var vuAn = await _mt.VuAn.LayChiTietAsync(Ma.VuAn);
        vuAn.DongCo = null;

        await _mt.VuAn.CapNhatVuAnAsync(vuAn);

        Assert.Null(_mt.Csdl.Doc(db => db.VuAns.Single()).DongCo);
        Assert.NotEmpty((await _mt.VuAn.KiemTraAsync(Ma.VuAn)).CanhBao);
    }

    [Fact]
    public async Task ManhMoi_KhongCoDiaDiem_NguonLaNanNhan_TuChoi()
    {
        var manhMoi = new ManhMoiDTO
        {
            MaVuAn = Ma.VuAn, TenManhMoi = "Lời trăng trối", MoTa = "Không ai nghe được.", Loai = LoaiManhMoi.LoiKhai,
            MaNhanVatNguon = Ma.Khai,
        };

        var loi = await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.ThemManhMoiAsync(manhMoi));
        Assert.Contains("nạn nhân", loi.Message);

        manhMoi.MaDiaDiem = Ma.ThuPhong;
        manhMoi.MaManhMoi = (await _mt.VuAn.ThemManhMoiAsync(manhMoi)).MaManhMoi;
        manhMoi.MaDiaDiem = null;
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.CapNhatManhMoiAsync(manhMoi));
    }

    [Fact]
    public async Task XoaNhanVat_DangDuocThamChieu_TuChoi()
    {
        var hungThu = await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.XoaNhanVatAsync(Ma.Loc));
        var nguon = await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.XoaNhanVatAsync(Ma.Trang));
        var suKien = await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.XoaNhanVatAsync(Ma.Hanh));

        Assert.Contains("hung thủ", hungThu.Message);
        Assert.Contains("cung cấp các manh mối", nguon.Message);
        Assert.Contains("dòng thời gian", suKien.Message);
        Assert.Equal(5, _mt.Csdl.Doc(db => db.NhanVats.Count()));
    }

    [Fact]
    public async Task XoaNhanVat_XoaLuonBiMatKyUcCauDuPhongRieng()
    {
        _mt.Csdl.ChayLenh($"DELETE FROM DongThoiGian WHERE MaNhanVat = {_mt.Ma.Hanh}");

        await _mt.VuAn.XoaNhanVatAsync(Ma.Hanh);

        Assert.Equal((4, 3, 19, 10), _mt.Csdl.Doc(db => (db.NhanVats.Count(), db.BiMats.Count(), db.KyUcs.Count(),
            db.CauTraLoiDuPhongs.Count())));
    }

    [Fact]
    public async Task CapNhatNhanVat_HungThuKhongTheLaNanNhan_TuoiHopLe()
    {
        var vuAn = await _mt.VuAn.LayChiTietAsync(Ma.VuAn);
        var loc = vuAn.NhanVats.Single(n => n.MaNhanVat == Ma.Loc);
        loc.LaNanNhan = true;
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.CapNhatNhanVatAsync(loc));
        loc.LaNanNhan = false;
        loc.Tuoi = 151;
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.CapNhatNhanVatAsync(loc));

        loc.Tuoi = 0;
        await _mt.VuAn.CapNhatNhanVatAsync(loc);

        Assert.Null(_mt.Csdl.Doc(db => db.NhanVats.Single(n => n.MaNhanVat == Ma.Loc)).Tuoi);
    }

    [Fact]
    public async Task XoaDiaDiem_ConManhMoiHoacSuKien_TuChoi_TrongThiXoaDuoc()
    {
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.XoaDiaDiemAsync(Ma.ThuPhong));
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.XoaDiaDiemAsync(Ma.NhaBep));
        var moi = await _mt.VuAn.ThemDiaDiemAsync(new DiaDiemDTO { MaVuAn = Ma.VuAn, TenDiaDiem = " Gác xép " });

        Assert.Equal("Gác xép", moi.TenDiaDiem);
        await _mt.VuAn.XoaDiaDiemAsync(moi.MaDiaDiem);
        Assert.Equal(5, _mt.Csdl.Doc(db => db.DiaDiems.Count()));
    }

    [Fact]
    public async Task XoaManhMoi_DangMoKhoaBiMat_TuChoi_KhongDungThiXoaDuoc()
    {
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.XoaManhMoiAsync(Ma.M1));

        await _mt.VuAn.XoaManhMoiAsync(Ma.M5);

        Assert.Equal(4, _mt.Csdl.Doc(db => db.ManhMois.Count()));
    }

    [Fact]
    public async Task XoaManhMoi_ChiLuotChoiThuCuaTacGiaDaDung_GoKhoiLuotChoiRoiXoa()
    {
        var luot = _mt.Csdl.ThemLuotChoi(Ma.BienKich, Ma.VuAn);
        _mt.Csdl.ThemManhMoiDaThu(luot, Ma.M5);
        _mt.Csdl.Sua(db => db.PhienThamVans.Add(new PhienThamVan
        {
            MaLuotChoi = luot,
            MaNhanVat = Ma.Hanh,
            TinNhans = { new TinNhan { NoiDung = "Bà thấy gì?", MaManhMoiDinhKem = Ma.M5 } },
        }));

        await _mt.VuAn.XoaManhMoiAsync(Ma.M5);

        Assert.Equal(4, _mt.Csdl.Doc(db => db.ManhMois.Count()));
        Assert.Equal(0, _mt.Csdl.Doc(db => db.ManhMoiDaThus.Count()));
        Assert.Null(_mt.Csdl.Doc(db => db.TinNhans.Single()).MaManhMoiDinhKem);
        Assert.Equal(1, _mt.Csdl.Doc(db => db.LuotChois.Count())); // lượt chơi thử được giữ lại
    }

    [Fact]
    public async Task XoaManhMoi_NguoiChoiKhacDaThuThap_TuChoi_GiuNguyenLuotChoiThu()
    {
        _mt.Csdl.ThemManhMoiDaThu(_mt.Csdl.ThemLuotChoi(Ma.BienKich, Ma.VuAn), Ma.M5);
        _mt.Csdl.ThemManhMoiDaThu(_mt.Csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn), Ma.M5);

        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.XoaManhMoiAsync(Ma.M5));

        Assert.Equal(2, _mt.Csdl.Doc(db => db.ManhMoiDaThus.Count()));
        Assert.Equal(5, _mt.Csdl.Doc(db => db.ManhMois.Count()));
    }

    [Fact]
    public async Task CapNhatManhMoi_DoiNguonTuDiaDiemSangNhanVat_VaNguocLai()
    {
        var m5 = (await _mt.VuAn.LayChiTietAsync(Ma.VuAn)).ManhMois.Single(m => m.MaManhMoi == Ma.M5);
        DAL.Entities.ManhMoi Doc() => _mt.Csdl.Doc(db => db.ManhMois.Single(m => m.MaManhMoi == Ma.M5));

        m5.MaDiaDiem = null;
        m5.MaNhanVatNguon = Ma.Quan;
        m5.Loai = LoaiManhMoi.LoiKhai;
        await _mt.VuAn.CapNhatManhMoiAsync(m5);
        Assert.Equal(((int?)null, (int?)Ma.Quan), (Doc().MaDiaDiem, Doc().MaNhanVatNguon));

        m5.MaDiaDiem = Ma.NhaBep;
        m5.MaNhanVatNguon = null;
        await _mt.VuAn.CapNhatManhMoiAsync(m5);
        Assert.Equal(((int?)Ma.NhaBep, (int?)null), (Doc().MaDiaDiem, Doc().MaNhanVatNguon));
    }

    [Fact]
    public async Task NoiDungCon_ThamChieuNgoaiVuAnHoacThieuNguon_BaoLoi()
    {
        var khac = await _mt.VuAn.TaoVuAnAsync(VuAnMoi());
        var dto = new ManhMoiDTO { MaVuAn = khac.MaVuAn, TenManhMoi = "X", MoTa = "Y" };

        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.ThemManhMoiAsync(dto));   // không nguồn
        dto.MaDiaDiem = Ma.ThuPhong;
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.ThemManhMoiAsync(dto));   // địa điểm vụ khác
        dto.MaDiaDiem = null;
        dto.MaNhanVatNguon = Ma.Quan;
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.ThemManhMoiAsync(dto));   // nhân vật vụ khác
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.ThemSuKienAsync(
            new SuKienDTO { MaVuAn = khac.MaVuAn, MoTa = "a", MaNhanVat = Ma.Quan }));
        var nhanVat = await _mt.VuAn.ThemNhanVatAsync(NhanVatMoi(khac.MaVuAn, "A"));
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.ThemBiMatAsync(
            new BiMatDTO { MaNhanVat = nhanVat.MaNhanVat, NoiDung = "b", MucDo = 1, MaManhMoiMoKhoa = Ma.M1 }));
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.ThemBiMatAsync(
            new BiMatDTO { MaNhanVat = nhanVat.MaNhanVat, NoiDung = "b", MucDo = 4 }));
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.VuAn.ThemKyUcAsync(
            new KyUcDTO { MaNhanVat = nhanVat.MaNhanVat, ChuDe = "c", NoiDung = "d", MaManhMoiDieuKien = Ma.M1 }));
        Assert.Equal(5, _mt.Csdl.Doc(db => db.ManhMois.Count()));
    }

    [Fact]
    public async Task SuaVaXoaBiMatKyUcSuKienDiaDiem()
    {
        var vuAn = await _mt.VuAn.LayChiTietAsync(Ma.VuAn);
        var quan = vuAn.NhanVats.Single(n => n.MaNhanVat == Ma.Quan);
        var biMat = quan.BiMats[0];
        var kyUc = quan.KyUcs[0];
        var suKien = vuAn.DongThoiGians[0];
        var diaDiem = vuAn.DiaDiems[0];
        biMat.MaManhMoiMoKhoa = null;
        biMat.MucDo = 1;
        kyUc.NoiDung = "Nội dung mới";
        suKien.MoTa = "Sự kiện mới";
        suKien.MaNhanVat = null;
        suKien.MaDiaDiem = null;
        diaDiem.TenDiaDiem = "Tên mới";

        await _mt.VuAn.CapNhatBiMatAsync(biMat);
        await _mt.VuAn.CapNhatKyUcAsync(kyUc);
        await _mt.VuAn.CapNhatSuKienAsync(suKien);
        await _mt.VuAn.CapNhatDiaDiemAsync(diaDiem);
        var sau = await _mt.VuAn.LayChiTietAsync(Ma.VuAn);

        var quanSau = sau.NhanVats.Single(n => n.MaNhanVat == Ma.Quan);
        Assert.Equal((1, (int?)null), (quanSau.BiMats[0].MucDo, quanSau.BiMats[0].MaManhMoiMoKhoa));
        Assert.Equal("Nội dung mới", quanSau.KyUcs[0].NoiDung);
        var sk = sau.DongThoiGians.Single(s => s.MaSuKien == suKien.MaSuKien);
        Assert.Equal(("Sự kiện mới", (int?)null, (int?)null), (sk.MoTa, sk.MaNhanVat, sk.MaDiaDiem));
        Assert.Equal("Tên mới", sau.DiaDiems[0].TenDiaDiem);

        await _mt.VuAn.XoaBiMatAsync(biMat.MaBiMat);
        await _mt.VuAn.XoaKyUcAsync(kyUc.MaKyUc);
        await _mt.VuAn.XoaSuKienAsync(suKien.MaSuKien);
        Assert.Equal((4, 23, 12),
            _mt.Csdl.Doc(db => (db.BiMats.Count(), db.KyUcs.Count(), db.DongThoiGians.Count())));
    }
}
