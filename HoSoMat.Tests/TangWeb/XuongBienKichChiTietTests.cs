using System.Text.Json;
using HoSoMat.DTO;
using HoSoMat.Web.Components.Pages.BienKich;

namespace HoSoMat.Tests.TangWeb;

/// <summary>Xưởng biên kịch: đọc bản nháp (JSON do AI sinh hay sửa tay) thành nội dung hiển thị, và dòng "Đã chờ".</summary>
public class XuongBienKichChiTietTests
{
    private const string Cham = "  •  ";

    private static VuAnNhapDTO TaoVuAn() => new()
    {
        TenVuAn = "Án mạng thư phòng",
        TomTat = "Chủ nhà chết trong thư phòng.",
        BoiCanh = "Một đêm mưa.",
        DoKho = 4,
        DongCo = "Tranh chấp thừa kế",
        NhanVat =
        [
            new() { MaTam = "NV1", HoTen = "Ông Bảo", Tuoi = 60, NgheNghiep = "Chủ nhà", LaNanNhan = true },
            new()
            {
                MaTam = "NV2", HoTen = "Bà Lan", Tuoi = 0, QuanHeNanNhan = "Vợ", TinhCach = "Lạnh lùng",
                CachNoiChuyen = "Chậm rãi", LaHungThu = true,
                BiMat = [new() { NoiDung = "Nợ nần", MucDo = 3, ManhMoiMoKhoa = "mm1" }],
                KyUc =
                [
                    new() { ChuDe = "Tối hôm đó", NoiDung = "Ngủ sớm lúc 21h", LaSuThat = false, ManhMoiDieuKien = "MM2" },
                    new() { ChuDe = "Tuổi thơ", NoiDung = "Lớn lên ở Huế" },
                ],
            },
        ],
        DiaDiem = [new() { MaTam = "DD1", TenDiaDiem = "Thư phòng", MoTa = "Đầy sách" }],
        ManhMoi =
        [
            new() { MaTam = "MM1", TenManhMoi = "Con dao", MoTa = "Dính máu", Loai = LoaiManhMoi.VatChung, DiaDiem = "dd1", LaBatBuoc = true },
            new() { MaTam = "MM2", TenManhMoi = "Lời kể", Loai = LoaiManhMoi.LoiKhai, NhanVatNguon = "NV2" },
            new() { MaTam = "MM3", TenManhMoi = "Thư", Loai = "LoaiLa", DiaDiem = "DD9" },
        ],
    };

    private static BanNhapVuAnDTO TaoBanNhap(string noiDungJson, string? yeuCauDauVao = null,
        string trangThai = TrangThaiBanNhap.ChoDuyet, KetQuaKiemTraDTO? kiemTra = null) => new()
    {
        MaBanNhap = 7,
        NoiDungJson = noiDungJson,
        YeuCauDauVao = yeuCauDauVao ?? JsonSerializer.Serialize(new YeuCauSinhVuAnDTO
        {
            BoiCanh = "Biệt thự ngoại ô", ThoiDai = "Hiện đại", SoNghiPham = 4, DoKho = 3, GhiChuThem = "Có mưa",
        }, JsonVuAnNhap.TuyChon),
        TrangThai = trangThai,
        TenVuAn = JsonVuAnNhap.ThuDoc(noiDungJson, out var vuAn, out _) ? vuAn!.TenVuAn : "",
        KiemTra = kiemTra ?? new KetQuaKiemTraDTO(),
    };

    [Fact]
    public void JsonHopLe_DocDuThongTinChung_VaDoiMaTamThanhTen()
    {
        var kiemTra = new KetQuaKiemTraDTO { Loi = ["a", "b"], CanhBao = ["c"] };
        var ct = XuongBienKichChiTiet.Tu(TaoBanNhap(JsonVuAnNhap.GhiJson(TaoVuAn()), kiemTra: kiemTra));

        Assert.Null(ct.LoiDocJson);
        Assert.Equal("Án mạng thư phòng", ct.TenVuAn);
        Assert.True(ct.ChoDuyet);
        Assert.False(ct.ChiDoc);
        Assert.Equal("Kiểm tra (2 lỗi, 1 cảnh báo)", ct.NhanTabKiemTra);
        Assert.Equal("Chủ nhà chết trong thư phòng.", ct.TomTat);
        Assert.Equal("Một đêm mưa.", ct.BoiCanh);
        Assert.Equal("Tranh chấp thừa kế", ct.DongCo);
        Assert.Equal(4, ct.DoKho);
        Assert.Equal("Bà Lan", ct.HungThu);
        Assert.Equal("Ông Bảo", ct.NanNhan);
        Assert.Equal($"Bối cảnh: Biệt thự ngoại ô\nThời đại: Hiện đại{Cham}4 nghi phạm{Cham}độ khó 3\nGhi chú: Có mưa",
            ct.YeuCau);
    }

    [Fact]
    public void NhanVat_GioiThieuVaiTroBiMatKyUc_GopPhanKhongTrong()
    {
        var ct = XuongBienKichChiTiet.Tu(TaoBanNhap(JsonVuAnNhap.GhiJson(TaoVuAn())));

        var nanNhan = ct.NhanVats[0];
        Assert.Equal($"60 tuổi{Cham}Chủ nhà", nanNhan.GioiThieu);
        Assert.Equal("NẠN NHÂN", nanNhan.VaiTro);
        Assert.Empty(nanNhan.BiMats);

        var hungThu = ct.NhanVats[1];
        Assert.Equal("Vợ", hungThu.GioiThieu); // tuổi 0 bị bỏ
        Assert.Equal("HUNG THỦ", hungThu.VaiTro);
        Assert.Equal(("Lạnh lùng", "Chậm rãi"), (hungThu.TinhCach, hungThu.CachNoiChuyen));
        // ma_tam so khớp không phân biệt hoa thường ("mm1" là manh mối MM1).
        Assert.Equal(new XuongBienKichDong("Mức 3", "Nợ nần", "Mở khóa bằng: Con dao"), hungThu.BiMats.Single());
        Assert.Equal(new XuongBienKichDong("Tối hôm đó", "Ngủ sớm lúc 21h", $"LỜI KHAI GIẢ{Cham}Cần manh mối: Lời kể"),
            hungThu.KyUcs[0]);
        Assert.Equal(new XuongBienKichDong("Tuổi thơ", "Lớn lên ở Huế", ""), hungThu.KyUcs[1]);
    }

    [Fact]
    public void DiaDiemVaManhMoi_ThongTinGomLoaiNoiThayNguonBatBuoc_MaKhongCoThiGiuMa()
    {
        var ct = XuongBienKichChiTiet.Tu(TaoBanNhap(JsonVuAnNhap.GhiJson(TaoVuAn())));

        Assert.Equal(new XuongBienKichMuc("Thư phòng", "Đầy sách", ""), ct.DiaDiems.Single());
        Assert.Equal(
        [
            new XuongBienKichMuc("Con dao", "Dính máu", $"Vật chứng{Cham}tại Thư phòng{Cham}BẮT BUỘC"),
            new XuongBienKichMuc("Lời kể", "", $"Lời khai{Cham}do Bà Lan cung cấp"),
            // Loại lạ giữ nguyên mã; địa điểm không tồn tại giữ mã để biên kịch biết chỗ sửa.
            new XuongBienKichMuc("Thư", "", $"LoaiLa{Cham}tại DD9 (không tồn tại)"),
        ], ct.ManhMois);
    }

    [Fact]
    public void DongThoiGian_SapTheoGio_ThoiDiemSaiDinhDangXepCuoi()
    {
        var vuAn = TaoVuAn();
        vuAn.DongThoiGian =
        [
            new() { ThoiDiem = "21:30", MoTa = "Tiếng hét", DiaDiem = "DD1" },
            new() { ThoiDiem = "khuya", MoTa = "Mất điện" },
            new() { ThoiDiem = "08:05", MoTa = "Bà Lan ra chợ", NhanVat = "NV2", DiaDiem = "DD1", LaSuThat = false },
            new() { ThoiDiem = "21:00", MoTa = "Khách đến", NhanVat = "NV7" },
        ];

        var ct = XuongBienKichChiTiet.Tu(TaoBanNhap(JsonVuAnNhap.GhiJson(vuAn)));

        Assert.Equal(["08:05", "21:00", "21:30", "khuya"], ct.SuKiens.Select(s => s.Nhan));
        Assert.Equal($"Bà Lan{Cham}Thư phòng{Cham}theo lời khai", ct.SuKiens[0].GhiChu);
        Assert.Equal("NV7 (không tồn tại)", ct.SuKiens[1].GhiChu);
        Assert.Equal("", ct.SuKiens[3].GhiChu);
    }

    [Fact]
    public void JsonHong_BaoLoiDoc_PhanConLaiGiuMacDinh()
    {
        var ct = XuongBienKichChiTiet.Tu(TaoBanNhap("{ \"ten_vu_an\": "));

        Assert.StartsWith("JSON không hợp lệ", ct.LoiDocJson);
        Assert.Equal("(Chưa đặt tên)", ct.TenVuAn);
        Assert.Equal(("", "", ""), (ct.TomTat, ct.BoiCanh, ct.DongCo));
        Assert.Equal(("(chưa có)", "(chưa có)"), (ct.HungThu, ct.NanNhan));
        Assert.Empty(ct.NhanVats);
        Assert.Empty(ct.ManhMois);
        Assert.Empty(ct.SuKiens);
        Assert.StartsWith("Bối cảnh: Biệt thự ngoại ô", ct.YeuCau); // yêu cầu vẫn đọc được
    }

    [Fact]
    public void JsonCoNull_KhongNem_BoQuaPhanTuNull()
    {
        const string json = """
            { "ten_vu_an": "Thiếu sót", "nhan_vat": [null, { "ho_ten": null, "bi_mat": null, "ky_uc": [null] }],
              "dia_diem": null, "manh_moi": [{ "ten_manh_moi": null, "loai": null }], "dong_thoi_gian": [null] }
            """;

        var ct = XuongBienKichChiTiet.Tu(TaoBanNhap(json));

        Assert.Null(ct.LoiDocJson);
        var nhanVat = Assert.Single(ct.NhanVats);
        Assert.Equal(("", "", ""), (nhanVat.HoTen, nhanVat.GioiThieu, nhanVat.VaiTro));
        Assert.Empty(nhanVat.BiMats);
        Assert.Empty(nhanVat.KyUcs);
        Assert.Empty(ct.DiaDiems);
        Assert.Equal(new XuongBienKichMuc("", "", ""), Assert.Single(ct.ManhMois));
        Assert.Empty(ct.SuKiens);
        Assert.Equal(("(chưa có)", "(chưa có)"), (ct.HungThu, ct.NanNhan));
    }

    [Fact]
    public void YeuCau_KhongCoGhiChu_KhongCoDongGhiChu_YeuCauHongThiRong()
    {
        var json = JsonVuAnNhap.GhiJson(TaoVuAn());
        var khongGhiChu = JsonSerializer.Serialize(
            new YeuCauSinhVuAnDTO { BoiCanh = "Phố cổ", ThoiDai = "", SoNghiPham = 3, DoKho = 1, GhiChuThem = "  " });

        Assert.Equal($"Bối cảnh: Phố cổ\nThời đại: {Cham}3 nghi phạm{Cham}độ khó 1",
            XuongBienKichChiTiet.Tu(TaoBanNhap(json, khongGhiChu)).YeuCau);
        Assert.Equal("", XuongBienKichChiTiet.Tu(TaoBanNhap(json, "không phải JSON")).YeuCau);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{ hỏng")]
    [InlineData("[1, 2]")]
    public void DocYeuCau_ChuoiHong_TraNull(string json) => Assert.Null(XuongBienKichChiTiet.DocYeuCau(json));

    [Fact]
    public void DocYeuCau_ChuoiDaLuu_DocLaiDuTruong()
    {
        var yeuCau = XuongBienKichChiTiet.DocYeuCau(
            """{"BoiCanh":"Phố cổ","ThoiDai":null,"SoNghiPham":"5","DoKho":2,"GhiChuThem":null}""");

        Assert.NotNull(yeuCau);
        Assert.Equal(("Phố cổ", 5, 2), (yeuCau.BoiCanh, yeuCau.SoNghiPham, yeuCau.DoKho));
        Assert.Null(yeuCau.ThoiDai);
        Assert.Null(yeuCau.GhiChuThem);
    }

    [Theory]
    [InlineData(TrangThaiBanNhap.DaDuyet)]
    [InlineData(TrangThaiBanNhap.TuChoi)]
    public void BanNhapDaXuLy_ChiDoc(string trangThai)
    {
        var ct = XuongBienKichChiTiet.Tu(TaoBanNhap(JsonVuAnNhap.GhiJson(TaoVuAn()), trangThai: trangThai));

        Assert.False(ct.ChoDuyet);
        Assert.True(ct.ChiDoc);
    }

    [Theory]
    [InlineData(null, "(Chưa đặt tên)")]
    [InlineData("  ", "(Chưa đặt tên)")]
    [InlineData("Án mạng", "Án mạng")]
    public void TenHoacMacDinh_TenTrong_ThanhChuaDatTen(string? ten, string mongDoi)
        => Assert.Equal(mongDoi, XuongBienKichChiTiet.TenHoacMacDinh(ten));

    [Theory]
    [InlineData(0, "Đã chờ 00:00")]
    [InlineData(65, "Đã chờ 01:05")]
    [InlineData(599, "Đã chờ 09:59")]
    [InlineData(3725, "Đã chờ 62:05")]
    public void ChuDaCho_PhutGiayHaiChuSo_PhutKhongQuayVong(int giay, string mongDoi)
        => Assert.Equal(mongDoi, XuongBienKichDongHo.ChuDaCho(TimeSpan.FromSeconds(giay)));
}
