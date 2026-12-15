using System.Text.Json.Nodes;
using HoSoMat.AI.Tools;
using HoSoMat.BLL.Abstractions;
using HoSoMat.BLL.Exceptions;
using HoSoMat.DTO;
using HoSoMat.Tests.TangAI.HoTro;
using Moq;

namespace HoSoMat.Tests.TangAI;

/// <summary>8 công cụ của agent với IDieuTraService giả.</summary>
public class CongCuTests
{
    private static readonly NguCanhCongCu NguCanh = new(7, 11, 3, 5, 2);
    private readonly Mock<IDieuTraService> _dieuTra = new(MockBehavior.Strict);

    private static readonly Dictionary<string, Func<IDieuTraService, NguCanhCongCu, ITool>> TaoCongCu = new()
    {
        ["tra_cuu_ky_uc"] = (s, n) => new TraCuuKyUcTool(s, n),
        ["xem_bang_chung"] = (s, n) => new XemBangChungTool(s, n),
        ["tiet_lo_manh_moi"] = (s, n) => new TietLoManhMoiTool(s, n),
        ["cap_nhat_thai_do"] = (s, n) => new CapNhatThaiDoTool(s, n),
        ["xem_so_tay"] = (s, n) => new XemSoTayTool(s, n),
        ["xem_manh_moi_con_thieu"] = (s, n) => new XemManhMoiConThieuTool(s, n),
        ["doc_ho_so_ket_luan"] = (s, n) => new DocHoSoKetLuanTool(s, n),
        ["luu_danh_gia"] = (s, n) => new LuuDanhGiaTool(s, n),
    };

    public static TheoryData<string> TenCacCongCu => new()
    {
        "tra_cuu_ky_uc", "xem_bang_chung", "tiet_lo_manh_moi", "cap_nhat_thai_do",
        "xem_so_tay", "xem_manh_moi_con_thieu", "doc_ho_so_ket_luan", "luu_danh_gia",
    };

    private static async Task<JsonNode> Chay(ITool congCu, string thamSo = "{}") =>
        JsonNode.Parse(await congCu.ThucThiAsync(Tien.Js(thamSo)))!;

    private Task<ToolInputException> BiTuChoi(ITool congCu, string thamSo) =>
        Assert.ThrowsAsync<ToolInputException>(() => congCu.ThucThiAsync(Tien.Js(thamSo)));

    [Theory]
    [MemberData(nameof(TenCacCongCu))]
    public void CongCu_TenVaSchemaDungChuan(string ten)
    {
        var congCu = TaoCongCu[ten](_dieuTra.Object, NguCanh);
        var schema = congCu.InputSchema;

        Assert.Equal(ten, congCu.Ten);
        Assert.False(string.IsNullOrWhiteSpace(congCu.MoTa));
        Assert.Equal("object", (string?)schema["type"]);
        Assert.False((bool)schema["additionalProperties"]!);
        Assert.Equal(schema["properties"]!.AsObject().Select(p => p.Key),
            schema["required"]!.AsArray().Select(n => (string)n!));
        Assert.NotSame(schema, congCu.InputSchema); // mỗi lần đọc một cây JSON mới
    }

    [Theory]
    [MemberData(nameof(TenCacCongCu))]
    public async Task CongCu_ThamSoLa_BiTuChoiVaKhongGoiService(string ten)
    {
        var congCu = TaoCongCu[ten](_dieuTra.Object, NguCanh);

        var ex = await BiTuChoi(congCu, """{"tham_so_la":1}""");

        Assert.Contains(ten, ex.Message);
        _dieuTra.VerifyNoOtherCalls();
    }

    // ------------------------------------------------------------------ tra_cuu_ky_uc

    [Fact]
    public async Task TraCuuKyUc_AnhXaKetQua_VaGiuTiengViet()
    {
        _dieuTra.Setup(s => s.TraCuuKyUcAsync(NguCanh, "tối qua", It.IsAny<CancellationToken>())).ReturnsAsync(new List<KyUcTruyCapDTO>
        {
            new() { ChuDe = "tối qua", NoiDung = "Tôi ở bếp.", LaSuThat = false },
            new() { ChuDe = "tối qua", NoiDung = "Tôi lên thư phòng.", LaSuThat = true, LaKyUcMoKhoa = true },
        });
        _dieuTra.Setup(s => s.LayManhMoiCoTheKhaiAsync(NguCanh, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ManhMoiCoTheKhaiDTO> { new() { MaManhMoi = 9, TenManhMoi = "Khay trà", MoTa = "MO_TA_AN" } });

        var chuoi = await new TraCuuKyUcTool(_dieuTra.Object, NguCanh).ThucThiAsync(Tien.Js("""{"chu_de":"  tối qua  "}"""));
        var kq = JsonNode.Parse(chuoi)!;

        Assert.Equal("lời khai", (string?)kq["ky_uc"]![0]!["loai"]);
        Assert.Null(kq["ky_uc"]![0]!["da_bi_lo"]);
        Assert.Equal("sự thật", (string?)kq["ky_uc"]![1]!["loai"]);
        Assert.True((bool)kq["ky_uc"]![1]!["da_bi_lo"]!);
        Assert.Equal(9, (int)kq["manh_moi_co_the_khai"]![0]!["ma_manh_moi"]!);
        Assert.Equal("Khay trà", (string?)kq["manh_moi_co_the_khai"]![0]!["ten"]);
        Assert.DoesNotContain("MO_TA_AN", chuoi);
        Assert.Null(kq["ghi_chu"]);
        Assert.Contains("Tôi ở bếp.", chuoi); // không \uXXXX
    }

    [Fact]
    public async Task TraCuuKyUc_KhongCoKyUc_NhacNhanVatKhongNho()
    {
        _dieuTra.Setup(s => s.TraCuuKyUcAsync(NguCanh, "két", It.IsAny<CancellationToken>())).ReturnsAsync(new List<KyUcTruyCapDTO>());
        _dieuTra.Setup(s => s.LayManhMoiCoTheKhaiAsync(NguCanh, It.IsAny<CancellationToken>())).ReturnsAsync(new List<ManhMoiCoTheKhaiDTO>());

        // Một số mô hình gửi arguments dưới dạng chuỗi JSON
        var kq = await Chay(new TraCuuKyUcTool(_dieuTra.Object, NguCanh), "\"{\\\"chu_de\\\":\\\"két\\\"}\"");

        Assert.Empty(kq["ky_uc"]!.AsArray());
        Assert.Contains("không nhớ", (string?)kq["ghi_chu"]);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("\"khong phai json\"")]
    [InlineData("{\"chu_de\":5}")]
    public async Task TraCuuKyUc_ThamSoSai_BiTuChoi(string thamSo)
    {
        await BiTuChoi(new TraCuuKyUcTool(_dieuTra.Object, NguCanh), thamSo);
        _dieuTra.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task TraCuuKyUc_ChuDeQuaDai_BiTuChoi() =>
        await BiTuChoi(new TraCuuKyUcTool(_dieuTra.Object, NguCanh), $"{{\"chu_de\":\"{new string('a', 201)}\"}}");

    // ------------------------------------------------------------------ xem_bang_chung

    private static BangChungDTO BangChung(bool lienQuan, bool coKyUc) => new()
    {
        MaManhMoi = 2,
        TenManhMoi = "Biên nhận",
        MoTa = "Biên nhận 500 triệu",
        Loai = LoaiManhMoi.TaiLieu,
        LienQuanDenNhanVat = lienQuan,
        BiMatBiLo = new() { "BI_MAT_TOI_LA_HUNG_THU" },
        KyUcMoKhoa = coKyUc ? new() { new() { ChuDe = "tiền", NoiDung = "Tôi có nhận tiền." } } : new(),
        ManhMoiCoTheKhai = new() { new() { MaManhMoi = 4, TenManhMoi = "Lời khai phụ" } },
    };

    private async Task<(string Chuoi, JsonNode Json)> XemBangChung(BangChungDTO? bangChung)
    {
        _dieuTra.Setup(s => s.XemBangChungAsync(NguCanh, It.IsAny<CancellationToken>())).ReturnsAsync(bangChung);
        var chuoi = await new XemBangChungTool(_dieuTra.Object, NguCanh).ThucThiAsync(Tien.Js("{}"));
        return (chuoi, JsonNode.Parse(chuoi)!);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task XemBangChung_KhongBaoGioLoBiMatBiLo(bool lienQuan, bool coKyUc)
    {
        var (chuoi, kq) = await XemBangChung(BangChung(lienQuan, coKyUc));

        Assert.DoesNotContain("BI_MAT_TOI_LA_HUNG_THU", chuoi);
        Assert.Null(kq["bi_mat_bi_lo"]);
    }

    [Fact]
    public async Task XemBangChung_LienQuan_TraKyUcMoKhoaVaManhMoiCoTheKhai()
    {
        var (_, kq) = await XemBangChung(BangChung(lienQuan: true, coKyUc: true));

        Assert.True((bool)kq["co_bang_chung"]!);
        Assert.Equal("Biên nhận", (string?)kq["ten"]);
        Assert.Equal("tài liệu", (string?)kq["loai"]);
        Assert.True((bool)kq["lien_quan_den_ban"]!);
        Assert.Equal("Tôi có nhận tiền.", (string?)kq["ky_uc_mo_khoa"]![0]!["noi_dung"]);
        Assert.Equal(4, (int)kq["manh_moi_co_the_khai"]![0]!["ma_manh_moi"]!);
        Assert.Contains("ky_uc_mo_khoa", (string?)kq["huong_dan"]);
    }

    [Fact]
    public async Task XemBangChung_KhongLienQuan_KhongTraKyUcVaManhMoi()
    {
        var (chuoi, kq) = await XemBangChung(BangChung(lienQuan: false, coKyUc: true));

        Assert.False((bool)kq["lien_quan_den_ban"]!);
        Assert.Null(kq["ky_uc_mo_khoa"]);
        Assert.Null(kq["manh_moi_co_the_khai"]);
        Assert.DoesNotContain("Tôi có nhận tiền.", chuoi);
        Assert.Contains("không liên quan", (string?)kq["huong_dan"]);
    }

    [Fact]
    public async Task XemBangChung_KhongDinhKem_BaoKhongCoBangChung()
    {
        var (_, kq) = await XemBangChung(null);
        Assert.False((bool)kq["co_bang_chung"]!);
    }

    // ------------------------------------------------------------------ tiet_lo_manh_moi (TC10)

    [Fact]
    public async Task TC10_TietLoManhMoi_BllTuChoi_TraThanhCongFalse()
    {
        _dieuTra.Setup(s => s.TietLoManhMoiAsync(NguCanh, 3, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new KetQuaTietLoDTO { ThanhCong = false, ThongDiep = "Chưa đủ điều kiện." });

        var kq = await Chay(new TietLoManhMoiTool(_dieuTra.Object, NguCanh), """{"ma_manh_moi":3}""");

        Assert.False((bool)kq["thanh_cong"]!);
        Assert.Equal("Chưa đủ điều kiện.", (string?)kq["thong_diep"]);
        Assert.Null(kq["ten_manh_moi"]);
        Assert.Null(kq["huong_dan"]);
    }

    [Fact]
    public async Task TietLoManhMoi_ThanhCong_AnhXaTenManhMoi_ChapNhanSoDang3Cham0()
    {
        _dieuTra.Setup(s => s.TietLoManhMoiAsync(NguCanh, 3, It.IsAny<CancellationToken>())).ReturnsAsync(
            new KetQuaTietLoDTO { ThanhCong = true, ThongDiep = "OK", ManhMoi = new() { MaManhMoi = 3, TenManhMoi = "Khay trà" } });

        var kq = await Chay(new TietLoManhMoiTool(_dieuTra.Object, NguCanh), """{"ma_manh_moi":3.0}""");

        Assert.Equal("Khay trà", (string?)kq["ten_manh_moi"]);
        Assert.NotNull(kq["huong_dan"]);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"ma_manh_moi\":0}")]
    [InlineData("{\"ma_manh_moi\":-1}")]
    [InlineData("{\"ma_manh_moi\":\"3\"}")]
    [InlineData("{\"ma_manh_moi\":2.5}")]
    [InlineData("{\"ma_manh_moi\":3000000000}")]
    public async Task TietLoManhMoi_MaSai_BiTuChoi(string thamSo)
    {
        await BiTuChoi(new TietLoManhMoiTool(_dieuTra.Object, NguCanh), thamSo);
        _dieuTra.VerifyNoOtherCalls();
    }

    // ------------------------------------------------------------------ cap_nhat_thai_do

    private const string ThaiDoHopLe = """{"tin_tuong":-3,"cang_thang":10,"ly_do":" bị dồn ép "}""";

    private void SetupThaiDo() =>
        _dieuTra.Setup(s => s.CapNhatThaiDoAsync(NguCanh, -3, 10, "bị dồn ép", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ThaiDoDTO { DoTinTuong = 47, DoCangThang = 30 });

    [Fact]
    public async Task CapNhatThaiDo_ChiDuocMotLanMoiLuot()
    {
        SetupThaiDo();
        var congCu = new CapNhatThaiDoTool(_dieuTra.Object, NguCanh);

        var kq = await Chay(congCu, ThaiDoHopLe);
        var ex = await BiTuChoi(congCu, ThaiDoHopLe);

        Assert.Equal(47, (int)kq["do_tin_tuong"]!);
        Assert.Equal(30, (int)kq["do_cang_thang"]!);
        Assert.Contains("một lần", ex.Message);
        _dieuTra.Verify(s => s.CapNhatThaiDoAsync(NguCanh, -3, 10, "bị dồn ép", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("{\"tin_tuong\":11,\"cang_thang\":0,\"ly_do\":\"x\"}")]
    [InlineData("{\"tin_tuong\":0,\"cang_thang\":-11,\"ly_do\":\"x\"}")]
    [InlineData("{\"tin_tuong\":0,\"cang_thang\":0}")]
    public async Task CapNhatThaiDo_GoiSaiThamSo_KhongMatLuot(string sai)
    {
        SetupThaiDo();
        var congCu = new CapNhatThaiDoTool(_dieuTra.Object, NguCanh);

        await BiTuChoi(congCu, sai);
        await Chay(congCu, ThaiDoHopLe);

        _dieuTra.Verify(s => s.CapNhatThaiDoAsync(NguCanh, -3, 10, "bị dồn ép", It.IsAny<CancellationToken>()), Times.Once);
    }

    // ------------------------------------------------------------------ công cụ của trợ lý

    [Fact]
    public async Task XemSoTay_TachNanNhan_BoNguonRong()
    {
        _dieuTra.Setup(s => s.XemSoTayAsync(NguCanh, It.IsAny<CancellationToken>())).ReturnsAsync(new SoTayDTO
        {
            ManhMois = new()
            {
                new() { TenManhMoi = "Tách trà", Loai = LoaiManhMoi.VatChung, MoTa = "Cặn trắng", TenNguon = "Thư phòng" },
                new() { TenManhMoi = "Khác", Loai = LoaiManhMoi.LoiKhai, TenNguon = "" },
            },
            NhanVats = new()
            {
                new() { HoTen = "Trần Đình Khải", LaNanNhan = true },
                new() { HoTen = "Phạm Văn Lộc", QuanHeNanNhan = "Quản gia", DaThamVan = true, DoTinTuong = 55, DoCangThang = 25 },
            },
            SoCauHoiDaHoi = 4,
            SoGoiYDaDung = 1,
            SoGoiYConLai = 2,
        });

        var kq = await Chay(new XemSoTayTool(_dieuTra.Object, NguCanh));

        Assert.Equal("vật chứng", (string?)kq["manh_moi_da_thu"]![0]!["loai"]);
        Assert.Equal("Thư phòng", (string?)kq["manh_moi_da_thu"]![0]!["nguon"]);
        Assert.Null(kq["manh_moi_da_thu"]![1]!["nguon"]);
        Assert.Equal("Trần Đình Khải", (string?)Assert.Single(kq["nan_nhan"]!.AsArray()));
        var nv = Assert.Single(kq["nhan_vat"]!.AsArray())!;
        Assert.Equal("Phạm Văn Lộc", (string?)nv["ho_ten"]);
        Assert.True((bool)nv["da_tham_van"]!);
        Assert.Equal(4, (int)kq["so_cau_hoi_da_hoi"]!);
        Assert.Equal(2, (int)kq["so_goi_y_con_lai"]!);
    }

    [Fact]
    public async Task XemManhMoiConThieu_ChiTraSoLuongVaLoai()
    {
        _dieuTra.Setup(s => s.XemManhMoiConThieuAsync(NguCanh, It.IsAny<CancellationToken>())).ReturnsAsync(new ManhMoiConThieuDTO
        {
            SoLuongConThieu = 2,
            TheoLoai = new() { [LoaiManhMoi.VatChung] = 1, [LoaiManhMoi.LoiKhai] = 1, [LoaiManhMoi.TaiLieu] = 0 },
        });

        var kq = await Chay(new XemManhMoiConThieuTool(_dieuTra.Object, NguCanh));

        Assert.Equal(2, (int)kq["so_luong_con_thieu"]!);
        Assert.Equal(new[] { "vật chứng", "lời khai" }, kq["theo_loai"]!.AsObject().Select(p => p.Key));
        Assert.Null(kq["ghi_chu"]);
    }

    [Fact]
    public async Task XemManhMoiConThieu_DaDu_NhacSapXepDeKetLuan()
    {
        _dieuTra.Setup(s => s.XemManhMoiConThieuAsync(NguCanh, It.IsAny<CancellationToken>())).ReturnsAsync(new ManhMoiConThieuDTO());

        var kq = await Chay(new XemManhMoiConThieuTool(_dieuTra.Object, NguCanh));

        Assert.Contains("kết luận", (string?)kq["ghi_chu"]);
    }

    // ------------------------------------------------------------------ công cụ của thẩm phán

    [Fact]
    public async Task DocHoSoKetLuan_AnhXaDayDu_LapLuanDatCuoi()
    {
        _dieuTra.Setup(s => s.DocHoSoKetLuanAsync(NguCanh, It.IsAny<CancellationToken>())).ReturnsAsync(new HoSoKetLuanDTO
        {
            TenVuAn = "Đêm mưa",
            TenNghiPhamBiBuocToi = "Trần Minh Quân",
            TenHungThu = "Phạm Văn Lộc",
            DungHungThu = false,
            LapLuan = "Quân cần tiền.",
            DongThoiGianThat = new() { new() { ThoiDiem = new TimeOnly(9, 5), MoTa = "Bưng trà", TenNhanVat = "Lộc" } },
            ManhMoiDaThu = new() { new() { TenManhMoi = "Két sắt", MoTa = "Khép hờ" } },
            ManhMoiBatBuoc = new() { "Tách trà" },
        });

        var kq = (await Chay(new DocHoSoKetLuanTool(_dieuTra.Object, NguCanh))).AsObject();

        Assert.False((bool)kq["buoc_toi_dung_hung_thu"]!);
        Assert.Equal("Phạm Văn Lộc", (string?)kq["hung_thu_that"]);
        Assert.Equal("Trần Minh Quân", (string?)kq["nghi_pham_bi_buoc_toi"]);
        Assert.Equal("09:05", (string?)kq["dong_thoi_gian_that"]![0]!["thoi_diem"]);
        Assert.Equal("Két sắt", (string?)kq["manh_moi_nguoi_choi_da_thu"]![0]!["ten"]);
        Assert.Equal("Tách trà", (string?)kq["manh_moi_quan_trong"]![0]);
        Assert.False(kq.ContainsKey("dong_co")); // null thì bỏ
        Assert.Equal("lap_luan_cua_nguoi_choi", kq.Last().Key);
    }

    [Fact]
    public async Task LuuDanhGia_LuuThanhCong_GhiNhoGiaTri()
    {
        _dieuTra.Setup(s => s.LuuDanhGiaAsync(NguCanh, 80, "Bạn làm tốt.", It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var congCu = new LuuDanhGiaTool(_dieuTra.Object, NguCanh);

        var kq = await Chay(congCu, """{"diem":80,"nhan_xet":"  Bạn làm tốt.  "}""");

        Assert.True((bool)kq["da_luu"]!);
        Assert.True(congCu.DaLuu);
        Assert.Equal(80, congCu.DiemDaLuu);
        Assert.Equal("Bạn làm tốt.", congCu.NhanXetDaLuu);
    }

    [Theory]
    [InlineData("{\"diem\":101,\"nhan_xet\":\"ok\"}")]
    [InlineData("{\"diem\":-1,\"nhan_xet\":\"ok\"}")]
    [InlineData("{\"diem\":\"80\",\"nhan_xet\":\"ok\"}")]
    [InlineData("{\"diem\":80,\"nhan_xet\":\"   \"}")]
    [InlineData("{\"diem\":80}")]
    public async Task LuuDanhGia_ThamSoSai_KhongLuu(string thamSo)
    {
        var congCu = new LuuDanhGiaTool(_dieuTra.Object, NguCanh);

        await BiTuChoi(congCu, thamSo);

        Assert.False(congCu.DaLuu);
        _dieuTra.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task LuuDanhGia_BllNemLoi_KhongCoiLaDaLuu()
    {
        _dieuTra.Setup(s => s.LuuDanhGiaAsync(NguCanh, 50, "ok", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new NghiepVuException("Chưa có kết luận."));
        var congCu = new LuuDanhGiaTool(_dieuTra.Object, NguCanh);

        await Assert.ThrowsAsync<NghiepVuException>(() => congCu.ThucThiAsync(Tien.Js("""{"diem":50,"nhan_xet":"ok"}""")));

        Assert.False(congCu.DaLuu);
        Assert.Null(congCu.NhanXetDaLuu);
    }
}
