using HoSoMat.AI;
using HoSoMat.AI.Agents;
using HoSoMat.AI.Llm;
using HoSoMat.BLL.Abstractions;
using HoSoMat.DTO;
using HoSoMat.Tests.TangAI.HoTro;
using Moq;

namespace HoSoMat.Tests.TangAI;

/// <summary>JudgeAgent, AssistantAgent, CaseWriterAgent với mô hình giả.</summary>
public class CacAgentKhacTests
{
    private readonly LlmClientGia _llm = new();
    private readonly NhatKyGia _nhatKy = new();
    private readonly Mock<IDieuTraService> _dieuTra = new();
    private readonly AgentRunner _runner;
    private readonly PromptBuilder _prompt = new();

    public CacAgentKhacTests()
    {
        _runner = new AgentRunner(new FactoryGia(_llm), _nhatKy);
        _dieuTra.Setup(s => s.LayHoSoTroLyAsync(It.IsAny<NguCanhCongCu>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HoSoTroLyDTO { TenVuAn = "Đêm mưa" });
    }

    private JudgeAgent ThamPhan => new(_runner, _nhatKy, _dieuTra.Object, _prompt);
    private AssistantAgent TroLy => new(_runner, _nhatKy, _dieuTra.Object, _prompt);
    private CaseWriterAgent BienKich => new(_runner, _nhatKy, _prompt);

    private static LlmToolCall Luu(int diem, string nhanXet = "Bạn lập luận tốt.") =>
        Tien.Goi("luu_danh_gia", $"{{\"diem\":{diem},\"nhan_xet\":\"{nhanXet}\"}}");

    // ------------------------------------------------------------------ thẩm phán

    [Fact]
    public async Task ThamPhan_LayDiemTuCongCu_KhongTinVanBan()
    {
        _llm.GoiCongCu(Luu(72)).TraLoi("Tôi chấm 100 điểm.");

        var kq = await ThamPhan.ChamLapLuanAsync(7, 11);

        Assert.Equal((72, "Bạn lập luận tốt.", false), (kq.DiemLapLuan, kq.NhanXet, kq.LaDuPhong));
        Assert.Equal(new[] { "doc_ho_so_ket_luan", "luu_danh_gia" }, _llm.DaNhan[0].Tools.Select(t => t.Ten));
        Assert.Equal(LoaiAgent.ThamPhan, Assert.Single(_nhatKy.LoaiDaHoi));
        _dieuTra.Verify(s => s.LuuDanhGiaAsync(new NguCanhCongCu(7, 11, null, null, null), 72, "Bạn lập luận tốt.",
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ThamPhan_DiemNgoaiKhoang_MoHinhGoiLai_LayDiemHopLe()
    {
        _llm.GoiCongCu(Luu(150)).GoiCongCu(Luu(90)).TraLoi("Đã chấm xong.");

        var kq = await ThamPhan.ChamLapLuanAsync(7, 11);

        Assert.Equal(90, kq.DiemLapLuan);
        Assert.True(Assert.Single(_llm.DaNhan[1].Messages[^1].ToolResults).LaLoi);
    }

    [Fact]
    public async Task ThamPhan_KhongGoiLuuDanhGia_NemAgentException()
    {
        _llm.TraLoi("Lập luận đáng 80 điểm.");

        var ex = await Assert.ThrowsAsync<AgentException>(() => ThamPhan.ChamLapLuanAsync(7, 11));

        Assert.Contains("luu_danh_gia", ex.Message);
    }

    [Theory]
    [InlineData("loi_ket_noi")]
    [InlineData("tra_loi_rong")]
    [InlineData("het_gio")]
    public async Task ThamPhan_DaLuuRoiMoiLoi_VanDungDiemDaLuu(string tinhHuong)
    {
        _nhatKy.CauHinh = new CauHinhAIDTO { ThoiGianChoGiay = tinhHuong == "het_gio" ? 2 : 30 };
        _llm.GoiCongCu(Luu(65));
        if (tinhHuong == "loi_ket_noi") _llm.Nem(new LlmException("mất kết nối"));
        else if (tinhHuong == "tra_loi_rong") _llm.TraLoi("");
        else _llm.Treo();

        var kq = await ThamPhan.ChamLapLuanAsync(7, 11);

        Assert.Equal(65, kq.DiemLapLuan);
    }

    [Fact]
    public async Task ThamPhan_ChuaLuuMaMatKetNoi_NemLlmException()
    {
        _llm.Nem(new LlmException("mất kết nối"));

        await Assert.ThrowsAsync<LlmException>(() => ThamPhan.ChamLapLuanAsync(7, 11));
    }

    // ------------------------------------------------------------------ trợ lý

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(2, 2)]
    [InlineData(5, 3)]
    public async Task TroLy_KepCapDo_DungHaiCongCu(int capDo, int mongDoi)
    {
        _llm.TraLoi("<think>x</think>\"Hãy xem lại phòng quản gia.\"");

        var goiY = await TroLy.GoiYAsync(7, 11, capDo);

        Assert.Equal("Hãy xem lại phòng quản gia.", goiY);
        var gui = Assert.Single(_llm.DaNhan);
        Assert.Equal(new[] { "xem_so_tay", "xem_manh_moi_con_thieu" }, gui.Tools.Select(t => t.Ten));
        Assert.Contains($"gợi ý cấp {mongDoi}/3", gui.SystemPrompt);
        Assert.Contains($"cấp {mongDoi}/3", gui.Messages[0].NoiDung);
        Assert.Equal(LoaiAgent.TroLy, Assert.Single(_nhatKy.LoaiDaHoi));
    }

    [Fact]
    public async Task TroLy_GoiYRongSauKhiLamSach_NemAgentException()
    {
        _llm.TraLoi("<think>chỉ nghĩ</think>");

        await Assert.ThrowsAsync<AgentException>(() => TroLy.GoiYAsync(7, 11, 1));
    }

    // ------------------------------------------------------------------ biên kịch

    private static readonly YeuCauSinhVuAnDTO YeuCau = new()
    {
        BoiCanh = " Du thuyền trên vịnh ", ThoiDai = "", SoNghiPham = 4, DoKho = 3, GhiChuThem = "Không có ma",
    };

    [Fact]
    public async Task TC17_BienKich_ParseJson_GuiSchemaVaKhongCongCu()
    {
        _llm.TraLoi("""
            {"ten_vu_an":"Án mạng trên vịnh","do_kho":3,"nhan_vat":[{"ma_tam":"NV1","ho_ten":"Lê A","tuoi":"40","la_hung_thu":true,
              "bi_mat":[{"noi_dung":"Nợ","muc_do":3,"manh_moi_mo_khoa":"MM1"}],"ky_uc":[{"chu_de":"tối","noi_dung":"Ngủ","la_su_that":false}]}],
             "manh_moi":[{"ma_tam":"MM1","loai":"TaiLieu","la_bat_buoc":true}],"dong_thoi_gian":[{"thoi_diem":"21:00"}]}
            """);

        var vuAn = await BienKich.SinhBanNhapAsync(7, YeuCau);

        Assert.Equal("Án mạng trên vịnh", vuAn.TenVuAn);
        var nv = Assert.Single(vuAn.NhanVat);
        Assert.Equal(40, nv.Tuoi);
        Assert.True(nv.LaHungThu);
        Assert.Equal("MM1", Assert.Single(nv.BiMat).ManhMoiMoKhoa);
        Assert.False(Assert.Single(nv.KyUc).LaSuThat);
        Assert.True(Assert.Single(vuAn.ManhMoi).LaBatBuoc);
        var gui = Assert.Single(_llm.DaNhan);
        Assert.Empty(gui.Tools);
        Assert.NotNull(gui.JsonSchemaDauRa!["properties"]!["ten_vu_an"]);
        var tin = gui.Messages[0].NoiDung!;
        Assert.Contains("Bối cảnh: Du thuyền trên vịnh", tin);
        Assert.Contains("Thời đại: Hiện đại", tin);
        Assert.Contains("(không tính nạn nhân): 4", tin);
        Assert.Contains("Độ khó: 3/5", tin);
        Assert.Contains("Không có ma", tin);
        Assert.Null(Assert.Single(_nhatKy.Dong).MaLuotChoi);
        Assert.Equal(LoaiAgent.BienKich, Assert.Single(_nhatKy.LoaiDaHoi));
    }

    [Theory]
    [InlineData("```json\n{\"ten_vu_an\":\"A\"}\n```")]
    [InlineData("<think>{ nháp }</think>\n{\"ten_vu_an\":\"A\",}")]
    [InlineData("Đây là vụ án: {\"ten_vu_an\":\"A\"} Chúc vui!")]
    public async Task BienKich_JsonBiBoc_VanDocDuoc(string traLoi)
    {
        _llm.TraLoi(traLoi);

        Assert.Equal("A", (await BienKich.SinhBanNhapAsync(7, YeuCau)).TenVuAn);
    }

    [Fact]
    public async Task BienKich_NullTrongJson_ThanhRong()
    {
        _llm.TraLoi("""
            {"ten_vu_an":"A","tom_tat":null,"boi_canh":null,"dong_co":null,"dia_diem":null,
             "nhan_vat":[null,{"ma_tam":null,"ho_ten":null,"nghe_nghiep":null,"quan_he_nan_nhan":null,"tinh_cach":null,
                        "cach_noi_chuyen":null,"bi_mat":null,"ky_uc":[null,{"chu_de":null,"noi_dung":null,"manh_moi_dieu_kien":null}]}],
             "manh_moi":[{"ma_tam":null,"ten_manh_moi":null,"mo_ta":null,"loai":null,"dia_diem":null,"nhan_vat_nguon":null}],
             "dong_thoi_gian":[{"thoi_diem":null,"mo_ta":null,"nhan_vat":null,"dia_diem":null}]}
            """);

        var v = await BienKich.SinhBanNhapAsync(7, YeuCau);

        Assert.Equal(("", "", ""), (v.TomTat, v.BoiCanh, v.DongCo));
        Assert.Empty(v.DiaDiem);
        var nv = Assert.Single(v.NhanVat);
        Assert.Equal(new[] { "", "", "", "", "", "" },
            new[] { nv.MaTam, nv.HoTen, nv.NgheNghiep, nv.QuanHeNanNhan, nv.TinhCach, nv.CachNoiChuyen });
        Assert.Empty(nv.BiMat);
        var ku = Assert.Single(nv.KyUc);
        Assert.Equal(("", "", ""), (ku.ChuDe, ku.NoiDung, ku.ManhMoiDieuKien));
        var mm = Assert.Single(v.ManhMoi);
        Assert.Equal(("", "", "", "", "", ""), (mm.MaTam, mm.TenManhMoi, mm.MoTa, mm.Loai, mm.DiaDiem, mm.NhanVatNguon));
        var sk = Assert.Single(v.DongThoiGian);
        Assert.Equal(("", "", "", ""), (sk.ThoiDiem, sk.MoTa, sk.NhanVat, sk.DiaDiem));
    }

    [Theory]
    [InlineData("Xin lỗi, tôi không viết được.")]
    [InlineData("{\"ten_vu_an\":\"A\",\"nhan_vat\":[{\"ho_ten\":\"B\"")]
    [InlineData("<think>chỉ nghĩ</think>")]
    [InlineData("{\"ten_vu_an\":\"A\",\"do_kho\":\"khó\"}")]
    public async Task BienKich_DuLieuSaiDinhDang_NemAgentException(string traLoi)
    {
        _llm.TraLoi(traLoi);

        var ex = await Assert.ThrowsAsync<AgentException>(() => BienKich.SinhBanNhapAsync(7, YeuCau));

        Assert.Contains("MaxTokens", ex.Message);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"nhan_vat\":[],\"ten_vu_an\":\"  \"}")]
    public async Task BienKich_JsonRong_NemAgentException(string traLoi)
    {
        _llm.TraLoi(traLoi);

        await Assert.ThrowsAsync<AgentException>(() => BienKich.SinhBanNhapAsync(7, YeuCau));
    }
}
