using HoSoMat.AI;
using HoSoMat.AI.Agents;
using HoSoMat.AI.Llm;
using HoSoMat.BLL.Abstractions;
using HoSoMat.DTO;
using HoSoMat.Tests.TangAI.HoTro;
using Moq;

namespace HoSoMat.Tests.TangAI;

public class NpcAgentTests
{
    private readonly LlmClientGia _llm = new();
    private readonly NhatKyGia _nhatKy = new();
    private readonly Mock<IDieuTraService> _dieuTra = new();
    private readonly NpcAgent _agent;
    private readonly HoSoNpcDTO _hoSo = new() { HoTen = "Phạm Văn Lộc", DoTinTuong = 55, DoCangThang = 25 };
    private static readonly YeuCauNpc CauHoi = new(7, 11, 3, 5, "Ông ở đâu lúc 21h?", null);

    public NpcAgentTests()
    {
        _dieuTra.Setup(s => s.LayHoSoNpcAsync(It.IsAny<NguCanhCongCu>(), It.IsAny<CancellationToken>())).ReturnsAsync(_hoSo);
        _agent = new NpcAgent(new AgentRunner(new FactoryGia(_llm), _nhatKy), _nhatKy, _dieuTra.Object, new PromptBuilder());
    }

    private static TinNhanDTO Tin(long ma, string nguoiGui, string noiDung, int? maManhMoi = null, string? ten = null) => new()
    {
        MaTinNhan = ma, NguoiGui = nguoiGui, NoiDung = noiDung, MaManhMoiDinhKem = maManhMoi, TenManhMoiDinhKem = ten,
        ThoiGian = new DateTime(2026, 1, 1).AddMinutes(ma),
    };

    // ------------------------------------------------------------------ làm sạch câu trả lời

    [Theory]
    [InlineData("Phạm Văn Lộc: Thưa ngài.", "Thưa ngài.")]
    [InlineData("**Lộc**: Thưa ngài.", "Thưa ngài.")]
    [InlineData("**Phạm Văn Lộc:** Thưa ngài.", "Thưa ngài.")]
    [InlineData("Quản gia Lộc: Thưa ngài.", "Thưa ngài.")]
    [InlineData("Lộc (quản gia): Thưa ngài.", "Thưa ngài.")]
    [InlineData("\"Thưa ngài.\"", "Thưa ngài.")]
    [InlineData("“Thưa ngài.”", "Thưa ngài.")]
    [InlineData("<think>Tôi là hung thủ</think>\n\nThưa ngài.", "Thưa ngài.")]
    [InlineData("<THINK>x</THINK> Thưa ngài. <tool_call>{\"a\":1}</tool_call>", "Thưa ngài.")]
    [InlineData("Thưa ngài. <think>còn đang nghĩ", "Thưa ngài.")]
    [InlineData("suy nghĩ ẩn</think>Thưa ngài.", "Thưa ngài.")]
    [InlineData("Phạm Văn Lộc: \"Thưa ngài.\"", "Thưa ngài.")]
    public void LamSach_BoPhanThua(string vao, string ra) =>
        Assert.Equal(ra, NpcAgent.LamSachCauTraLoi(vao, "Phạm Văn Lộc"));

    [Theory]
    [InlineData("Tôi là Lộc: quản gia ở đây.")]
    [InlineData("Lúc 21:00 tôi ở bếp.")]
    [InlineData("Thưa ngài, có một điều: tôi không biết.")]
    [InlineData("Cậu Quân nói: \"Đừng hỏi nữa\".")]
    [InlineData("\"Không\" là câu trả lời của tôi, thưa \"ngài\"")]
    public void LamSach_KhongCatNhamLoiThoai(string cau) =>
        Assert.Equal(cau, NpcAgent.LamSachCauTraLoi(cau, "Phạm Văn Lộc"));

    [Fact]
    public void LamSach_Null_TraRong() => Assert.Equal("", NpcAgent.LamSachCauTraLoi(null, null));

    // ------------------------------------------------------------------ lịch sử → tin nhắn

    [Fact]
    public void TinNhan_SapXepGopVaiVaBoCauTraLoiDauTien()
    {
        var lichSu = new List<TinNhanDTO>
        {
            Tin(4, NguoiGuiTinNhan.NPC, "Trả lời 2"),
            Tin(1, NguoiGuiTinNhan.NPC, "Trả lời cũ"),
            Tin(2, NguoiGuiTinNhan.NguoiChoi, "Hỏi 1"),
            Tin(3, NguoiGuiTinNhan.NguoiChoi, "Hỏi 1b"),
            Tin(5, NguoiGuiTinNhan.NguoiChoi, CauHoi.CauHoi),
        };

        var tin = NpcAgent.TaoDanhSachTinNhan(lichSu, CauHoi);

        Assert.Equal(new[] { VaiTroLlm.NguoiDung, VaiTroLlm.MoHinh, VaiTroLlm.NguoiDung }, tin.Select(t => t.VaiTro));
        Assert.Equal(new[] { "Hỏi 1\n\nHỏi 1b", "Trả lời 2", CauHoi.CauHoi }, tin.Select(t => t.NoiDung));
    }

    [Fact]
    public void TinNhan_BangChungGhiThanhDongRieng_KhongLapCauHoi()
    {
        var lichSu = new List<TinNhanDTO> { Tin(1, NguoiGuiTinNhan.NguoiChoi, "Giải thích đi", 2, "Biên nhận") };
        var yeuCau = CauHoi with { CauHoi = "Giải thích đi", MaManhMoiDinhKem = 2 };

        var tin = Assert.Single(NpcAgent.TaoDanhSachTinNhan(lichSu, yeuCau));

        Assert.Equal("Giải thích đi\n[Thám tử đưa ra bằng chứng: Biên nhận]", tin.NoiDung);
    }

    [Fact]
    public void TinNhan_CauHoiChuaCoTrongLichSu_DuocThemCuoi()
    {
        var yeuCau = CauHoi with { MaManhMoiDinhKem = 2 };

        var tin = Assert.Single(NpcAgent.TaoDanhSachTinNhan(new List<TinNhanDTO>(), yeuCau));

        Assert.Equal(CauHoi.CauHoi + "\n[Thám tử đưa ra một bằng chứng]", tin.NoiDung);
    }

    [Fact]
    public void TinNhan_CauHoiTrong_NemAgentException() =>
        Assert.Throws<AgentException>(() => NpcAgent.TaoDanhSachTinNhan(new List<TinNhanDTO>(), CauHoi with { CauHoi = "  " }));

    // ------------------------------------------------------------------ TraLoiAsync

    [Fact]
    public async Task TraLoi_DungBonCongCu_NguCanhVaCauHinhNPC()
    {
        _llm.TraLoi("Lộc: Thưa ngài, tôi ở bếp.");

        var kq = await _agent.TraLoiAsync(CauHoi);

        Assert.Equal("Thưa ngài, tôi ở bếp.", kq.NoiDung);
        Assert.Equal((55, 25, false), (kq.DoTinTuong, kq.DoCangThang, kq.LaDuPhong));
        var gui = Assert.Single(_llm.DaNhan);
        Assert.Equal(new[] { "tra_cuu_ky_uc", "xem_bang_chung", "tiet_lo_manh_moi", "cap_nhat_thai_do" }, gui.Tools.Select(t => t.Ten));
        Assert.Contains("BẠN LÀ Phạm Văn Lộc", gui.SystemPrompt);
        Assert.Equal(CauHoi.CauHoi, gui.Messages[^1].NoiDung);
        Assert.Equal(LoaiAgent.NPC, Assert.Single(_nhatKy.LoaiDaHoi));
        Assert.Equal(11, Assert.Single(_nhatKy.Dong).MaLuotChoi);
        _dieuTra.Verify(s => s.LayHoSoNpcAsync(new NguCanhCongCu(7, 11, 3, 5, null), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TraLoi_MoHinhGoiCongCu_ChayQuaService()
    {
        _dieuTra.Setup(s => s.TietLoManhMoiAsync(It.IsAny<NguCanhCongCu>(), 4, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new KetQuaTietLoDTO { ThanhCong = false, ThongDiep = "Chưa đủ điều kiện." });
        _llm.GoiCongCu(Tien.Goi("tiet_lo_manh_moi", """{"ma_manh_moi":4}""")).TraLoi("Tôi không biết gì thêm.");

        var kq = await _agent.TraLoiAsync(CauHoi);

        Assert.Equal("Tôi không biết gì thêm.", kq.NoiDung);
        Assert.Empty(kq.ManhMoiMoi);
        Assert.Contains("Chưa đủ điều kiện.", Assert.Single(_llm.DaNhan[1].Messages[^1].ToolResults).NoiDung);
    }

    [Fact]
    public async Task TraLoi_NoiCungLucGoiCongCu_LuotSauRong_GiuLoiThoai()
    {
        _dieuTra.Setup(s => s.CapNhatThaiDoAsync(It.IsAny<NguCanhCongCu>(), 0, 5, It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ThaiDoDTO { DoTinTuong = 55, DoCangThang = 30 });
        _llm.TraVe(new LlmResponse
        {
            NoiDung = "Lộc: Tôi đã nói rồi, tối đó tôi ở dưới bếp.",
            ToolCalls = new[] { Tien.Goi("cap_nhat_thai_do", """{"tin_tuong":0,"cang_thang":5,"ly_do":"bị dồn ép"}""") },
            LyDoDung = LyDoDung.GoiTool,
        }).TraLoi("");

        var kq = await _agent.TraLoiAsync(CauHoi);

        Assert.Equal("Tôi đã nói rồi, tối đó tôi ở dưới bếp.", kq.NoiDung);
        Assert.False(kq.LaDuPhong);
        Assert.False(Assert.Single(_llm.DaNhan[1].Messages[^1].ToolResults).LaLoi);
    }

    [Fact]
    public async Task TraLoi_TienTrinhDuocLamSachTrongLucStream()
    {
        _llm.Buoc((chu, _) =>
        {
            chu!("Lộc: ");
            chu("Thưa ngài.");
            return Task.FromResult(new LlmResponse { NoiDung = "Lộc: Thưa ngài." });
        });
        var tienTrinh = new TienTrinhGhiLai();

        await _agent.TraLoiAsync(CauHoi, tienTrinh);

        Assert.Equal(new[] { "", "", "Thưa ngài." }, tienTrinh.DaNhan);
    }

    [Fact]
    public async Task TraLoi_ChiCoPhanSuyNghi_NemAgentException()
    {
        _llm.TraLoi("<think>nghĩ mãi</think>");

        await Assert.ThrowsAsync<AgentException>(() => _agent.TraLoiAsync(CauHoi));
    }

    [Fact]
    public async Task TC20_AiTat_NemAgentException_KhongGoiMoHinh()
    {
        _nhatKy.CauHinh = new CauHinhAIDTO { BatAI = false };

        var ex = await Assert.ThrowsAsync<AgentException>(() => _agent.TraLoiAsync(CauHoi));

        Assert.Contains("đang tắt", ex.Message);
        Assert.Empty(_llm.DaNhan);
        Assert.Empty(_nhatKy.Dong);
    }

    [Fact]
    public async Task TraLoi_QuaThoiGianCho_NemAgentException()
    {
        _nhatKy.CauHinh = new CauHinhAIDTO { ThoiGianChoGiay = 1 };
        _llm.Treo();

        var ex = await Assert.ThrowsAsync<AgentException>(() => _agent.TraLoiAsync(CauHoi));

        Assert.Contains("1 giây", ex.Message);
        Assert.True(Assert.Single(_nhatKy.Dong).CoLoi);
    }

    [Fact]
    public async Task TraLoi_NguoiChoiHuy_NemOperationCanceled()
    {
        _llm.Treo();
        using var huy = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _agent.TraLoiAsync(CauHoi, null, huy.Token));
    }
}
