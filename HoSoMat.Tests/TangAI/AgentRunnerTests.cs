using System.Net;
using HoSoMat.AI;
using HoSoMat.AI.Agents;
using HoSoMat.AI.Llm;
using HoSoMat.AI.Tools;
using HoSoMat.BLL.Exceptions;
using HoSoMat.DTO;
using HoSoMat.Tests.TangAI.HoTro;

namespace HoSoMat.Tests.TangAI;

public class AgentRunnerTests
{
    private readonly LlmClientGia _llm = new();
    private readonly NhatKyGia _nhatKy = new();
    private readonly FactoryGia _factory;
    private readonly AgentRunner _runner;

    public AgentRunnerTests()
    {
        _factory = new FactoryGia(_llm);
        _runner = new AgentRunner(_factory, _nhatKy);
    }

    private Task<AgentResult> Chay(AgentRequest? yeuCau = null, IProgress<string>? tienTrinh = null,
        CancellationToken ct = default, params ITool[] congCu) =>
        _runner.ChayAsync(yeuCau ?? Tien.YeuCau(), congCu, tienTrinh, ct);

    [Fact]
    public async Task TraLoiNgay_CatKhoangTrang_DemTokenVaGhiMotDongNhatKy()
    {
        _llm.TraLoi("  Tôi ở bếp.  ", vao: 100, ra: 20);

        var kq = await Chay();

        Assert.Equal("Tôi ở bếp.", kq.NoiDung);
        Assert.Equal((1, 0, 100, 20), (kq.SoLuotGoiMoHinh, kq.SoLuotGoiTool, kq.TongTokenVao, kq.TongTokenRa));
        var dong = Assert.Single(_nhatKy.Dong);
        Assert.Null(dong.TenTool);
        Assert.False(dong.CoLoi);
        Assert.Equal((LoaiAgent.NPC, 7, (int?)11, "qwen3:8b"), (dong.LoaiAgent, dong.MaTaiKhoan, dong.MaLuotChoi, dong.Model));
        Assert.Equal("Ông ở đâu lúc 21h?", dong.DauVao);
        Assert.Equal("Tôi ở bếp.", dong.KetQua);
        Assert.Equal((100, 20), (dong.TokenVao, dong.TokenRa));
        Assert.NotNull(dong.ThoiGianMs);
    }

    [Fact]
    public async Task YeuCauGuiMoHinh_DungCauHinhVaCongCu()
    {
        _llm.TraLoi("ok");
        var yeuCau = Tien.YeuCau();
        yeuCau.JsonSchemaDauRa = Tien.Obj("""{"type":"object"}""");

        await Chay(yeuCau, congCu: new CongCuGia("tra_cuu"));

        var gui = Assert.Single(_llm.DaNhan);
        Assert.Equal(("qwen3:8b", "Bạn là quản gia.", 700, LoaiAgent.NPC), (gui.Model, gui.SystemPrompt, gui.MaxTokens, gui.LoaiAgent));
        Assert.Equal("tra_cuu", Assert.Single(gui.Tools).Ten);
        Assert.NotSame(yeuCau.JsonSchemaDauRa, gui.JsonSchemaDauRa);
        Assert.Equal("object", (string?)gui.JsonSchemaDauRa!["type"]);
        Assert.Equal(NhaCungCapAI.Ollama, Assert.Single(_factory.DaYeuCau));
    }

    [Fact]
    public async Task MotVongCongCu_GuiLaiKetQuaKemDuLieuGoc()
    {
        var duLieuGoc = new object();
        var congCu = new CongCuGia("tra_cuu", (_, _) => Task.FromResult("{\"ky_uc\":\"bếp\"}"));
        _llm.TraVe(new LlmResponse
        {
            ToolCalls = new[] { Tien.Goi("tra_cuu", """{"chu_de":"tối qua"}""", "id1") },
            LyDoDung = LyDoDung.GoiTool, TokenVao = 10, TokenRa = 1, DuLieuGoc = duLieuGoc,
        }).TraLoi("Xong.", vao: 30, ra: 2);
        var yeuCau = Tien.YeuCau();

        var kq = await Chay(yeuCau, congCu: congCu);

        Assert.Equal((2, 1, 40, 3), (kq.SoLuotGoiMoHinh, kq.SoLuotGoiTool, kq.TongTokenVao, kq.TongTokenRa));
        Assert.Equal("""{"chu_de":"tối qua"}""", Assert.Single(congCu.DauVaoDaNhan));
        var lan2 = _llm.DaNhan[1].Messages;
        Assert.Equal(3, lan2.Count);
        Assert.Equal(VaiTroLlm.MoHinh, lan2[1].VaiTro);
        Assert.Same(duLieuGoc, lan2[1].DuLieuGoc);
        Assert.Equal("id1", Assert.Single(lan2[1].ToolCalls).Id);
        var ketQua = Assert.Single(lan2[2].ToolResults);
        Assert.Equal(("id1", "tra_cuu", "{\"ky_uc\":\"bếp\"}", false), (ketQua.ToolCallId, ketQua.TenTool, ketQua.NoiDung, ketQua.LaLoi));
        Assert.Null(lan2[2].NoiDung);
        Assert.Single(yeuCau.TinNhans); // không sửa danh sách của người gọi

        Assert.Equal(new string?[] { null, "tra_cuu", null }, _nhatKy.Dong.Select(d => d.TenTool));
        Assert.Contains("tối qua", _nhatKy.Dong[0].KetQua); // nhật ký đọc được tiếng Việt
        Assert.Contains("tra_cuu", _nhatKy.Dong[2].DauVao);
    }

    [Fact]
    public async Task NhieuLoiGoiMotLuot_GopVaoMotTinNguoiDung()
    {
        _llm.GoiCongCu(Tien.Goi("a", id: "1"), Tien.Goi("b", id: "2")).TraLoi("Xong.");

        var kq = await Chay(congCu: new ITool[] { new CongCuGia("a"), new CongCuGia("b") });

        Assert.Equal(2, kq.SoLuotGoiTool);
        Assert.Equal(new[] { "1", "2" }, _llm.DaNhan[1].Messages[^1].ToolResults.Select(r => r.ToolCallId));
    }

    [Theory]
    [InlineData(true, "Chỉ dùng: tra_cuu")]
    [InlineData(false, "Hãy trả lời trực tiếp")]
    public async Task CongCuKhongTonTai_BaoLoiChoMoHinhTuSua(bool coCongCu, string mongDoi)
    {
        _llm.GoiCongCu(Tien.Goi("bia_ra")).TraLoi("Xong.");

        await Chay(congCu: coCongCu ? new ITool[] { new CongCuGia("tra_cuu") } : Array.Empty<ITool>());

        var ketQua = Assert.Single(_llm.DaNhan[1].Messages[^1].ToolResults);
        Assert.True(ketQua.LaLoi);
        Assert.Contains(mongDoi, ketQua.NoiDung);
        Assert.True(Assert.Single(_nhatKy.LuotCongCu).CoLoi);
    }

    public static TheoryData<Exception> LoiGuiLaiMoHinh => new()
    {
        new ToolInputException("Tham số sai."),
        new NghiepVuException("Vi phạm luật."),
        new KhongDuQuyenException("Không đủ quyền."),
    };

    [Theory]
    [MemberData(nameof(LoiGuiLaiMoHinh))]
    public async Task LoiThamSoHoacNghiepVu_TraKetQuaLoi_VongLapTiepTuc(Exception loi)
    {
        _llm.GoiCongCu(Tien.Goi("a")).TraLoi("Đã sửa.");

        var kq = await Chay(congCu: new CongCuGia("a", (_, _) => Task.FromException<string>(loi)));

        Assert.Equal("Đã sửa.", kq.NoiDung);
        var ketQua = Assert.Single(_llm.DaNhan[1].Messages[^1].ToolResults);
        Assert.True(ketQua.LaLoi);
        Assert.Equal(loi.Message, ketQua.NoiDung);
    }

    [Fact]
    public async Task LoiHeThongTrongCongCu_GhiNhatKyRoiNemTiep()
    {
        _llm.GoiCongCu(Tien.Goi("a"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Chay(congCu: new CongCuGia("a", (_, _) => throw new InvalidOperationException("mất CSDL"))));

        var dong = Assert.Single(_nhatKy.LuotCongCu);
        Assert.True(dong.CoLoi);
        Assert.Contains("mất CSDL", dong.KetQua);
    }

    [Fact]
    public async Task SauSauVongCongCu_NhacHetLuot_VaNhanCauTraLoiCuoi()
    {
        for (var i = 0; i < 6; i++) _llm.GoiCongCu(Tien.Goi("a"));
        _llm.TraLoi("Trả lời.");
        var congCu = new CongCuGia("a");

        var kq = await Chay(congCu: congCu);

        Assert.Equal((7, 6), (kq.SoLuotGoiMoHinh, kq.SoLuotGoiTool));
        for (var lan = 1; lan <= 5; lan++)
            Assert.Null(_llm.DaNhan[lan].Messages[^1].NoiDung);
        Assert.Equal(AgentRunner.NhacHetLuotGoiCongCu, _llm.DaNhan[6].Messages[^1].NoiDung);
    }

    [Fact]
    public async Task VuotQuaSauVong_NemAgentException_KhongChayCongCuLanBay()
    {
        for (var i = 0; i < 7; i++) _llm.GoiCongCu(Tien.Goi("a"));
        var congCu = new CongCuGia("a");

        var ex = await Assert.ThrowsAsync<AgentException>(() => Chay(congCu: congCu));

        Assert.Contains("6", ex.Message);
        Assert.Equal(7, _llm.DaNhan.Count);
        Assert.Equal(6, congCu.DauVaoDaNhan.Count);
        Assert.Equal(7, _nhatKy.LuotMoHinh.Count); // mỗi lượt gọi mô hình một dòng (tính hạn mức)
        Assert.True(_nhatKy.LuotMoHinh[^1].CoLoi);
    }

    [Theory]
    [InlineData("", LyDoDung.KetThuc, "rỗng")]
    [InlineData("   \n ", LyDoDung.KetThuc, "rỗng")]
    [InlineData("", LyDoDung.HetToken, "MaxTokens")]
    public async Task PhanHoiRong_NemAgentException_VaGhiLoi(string noiDung, LyDoDung lyDo, string mongDoi)
    {
        _llm.TraLoi(noiDung, lyDo: lyDo);

        var ex = await Assert.ThrowsAsync<AgentException>(() => Chay());

        Assert.Contains(mongDoi, ex.Message);
        Assert.True(Assert.Single(_nhatKy.Dong).CoLoi);
    }

    [Fact]
    public async Task MoHinhTuChoi_NemLlmException_VaGhiLoi()
    {
        _llm.TraLoi("Tôi không thể.", lyDo: LyDoDung.TuChoi);

        await Assert.ThrowsAsync<LlmException>(() => Chay());

        Assert.True(Assert.Single(_nhatKy.Dong).CoLoi);
    }

    [Fact]
    public async Task ClientNemLoi_GhiNhatKyCoLoiRoiNemTiep()
    {
        _llm.Nem(new LlmException("Không kết nối được."));

        var ex = await Assert.ThrowsAsync<LlmException>(() => Chay());

        Assert.Equal("Không kết nối được.", ex.Message);
        var dong = Assert.Single(_nhatKy.Dong);
        Assert.True(dong.CoLoi);
        Assert.Contains("Không kết nối được.", dong.KetQua);
    }

    [Fact]
    public async Task ClientTraNull_NemLlmException()
    {
        _llm.TraVe(null!);

        await Assert.ThrowsAsync<LlmException>(() => Chay());

        Assert.True(Assert.Single(_nhatKy.Dong).CoLoi);
    }

    [Fact]
    public async Task TC12_MatMangVoiOllama_NemLlmException_GhiAgentLogCoLoi()
    {
        var http = new HttpGia { XuLy = _ => throw new HttpRequestException("Connection refused") };
        var runner = new AgentRunner(new FactoryGia(new OllamaLlmClient(new HttpClient(http), new CauHinhKetNoiAI())), _nhatKy);

        var ex = await Assert.ThrowsAsync<LlmException>(() => runner.ChayAsync(Tien.YeuCau(), Array.Empty<ITool>(), null, default));

        Assert.Contains("ollama serve", ex.Message);
        Assert.True(Assert.Single(_nhatKy.Dong).CoLoi);
    }

    [Fact]
    public async Task DaHuyTuTruoc_KhongGoiMoHinh_VanGhiNhatKy()
    {
        using var huy = new CancellationTokenSource();
        huy.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Chay(ct: huy.Token));

        Assert.Empty(_llm.DaNhan);
        Assert.True(Assert.Single(_nhatKy.Dong).CoLoi);
    }

    [Fact]
    public async Task HuyKhiDangGoiMoHinh_GhiNhatKyLoi()
    {
        _llm.Treo();
        using var huy = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Chay(ct: huy.Token));

        var dong = Assert.Single(_nhatKy.Dong);
        Assert.True(dong.CoLoi);
        Assert.Contains("hủy", dong.KetQua);
    }

    [Fact]
    public async Task HuyKhiDangChayCongCu_NemOperationCanceled()
    {
        using var huy = new CancellationTokenSource();
        _llm.GoiCongCu(Tien.Goi("a"));
        var congCu = new CongCuGia("a", (_, ct) =>
        {
            huy.Cancel();
            ct.ThrowIfCancellationRequested();
            return Task.FromResult("");
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Chay(ct: huy.Token, congCu: congCu));

        Assert.True(_nhatKy.Dong[^1].CoLoi);
        Assert.Single(_llm.DaNhan);
    }

    [Fact]
    public async Task KhongCoTinNhan_NemAgentException()
    {
        var yeuCau = Tien.YeuCau();
        yeuCau.TinNhans.Clear();

        await Assert.ThrowsAsync<AgentException>(() => Chay(yeuCau));
        Assert.Empty(_llm.DaNhan);
    }

    [Fact]
    public async Task ThieuCauHinh_NemArgumentException()
    {
        var yeuCau = Tien.YeuCau();
        yeuCau.CauHinh = null!;

        await Assert.ThrowsAsync<ArgumentException>(() => Chay(yeuCau));
    }

    [Fact]
    public async Task TienTrinh_BaoVanBanTichLuy_VaXoaGiuaCacLuot()
    {
        _llm.Buoc((chu, _) =>
            {
                chu!("Để ");
                chu("tôi nhớ.");
                return Task.FromResult(new LlmResponse
                {
                    NoiDung = "Để tôi nhớ.", ToolCalls = new[] { Tien.Goi("a") }, LyDoDung = LyDoDung.GoiTool,
                });
            })
            .Buoc((chu, _) =>
            {
                chu!("Ở ");
                chu("");
                chu("bếp.");
                return Task.FromResult(new LlmResponse { NoiDung = "Ở bếp." });
            });
        var tienTrinh = new TienTrinhGhiLai();

        await Chay(tienTrinh: tienTrinh, congCu: new CongCuGia("a"));

        Assert.Equal(new[] { "", "Để ", "Để tôi nhớ.", "", "Ở ", "Ở bếp." }, tienTrinh.DaNhan);
    }

    [Fact]
    public async Task ChuDaPhatQuaCallback_KhongThayTheNoiDungRong()
    {
        // NoiDung rỗng nghĩa là client đã loại hết (vd phần suy nghĩ): không được lấy lại chữ đã phát.
        _llm.Buoc((chu, _) =>
        {
            chu!("phần đã bị client loại");
            return Task.FromResult(new LlmResponse());
        });

        await Assert.ThrowsAsync<AgentException>(() => Chay());
    }

    // ---------- Lời thoại viết cùng lúc gọi công cụ, lượt cuối rỗng ----------

    private static LlmResponse ThoaiKemCongCu(string noiDung) => new()
    {
        NoiDung = noiDung, ToolCalls = new[] { Tien.Goi("a") }, LyDoDung = LyDoDung.GoiTool,
    };

    [Fact]
    public async Task ThoaiKemCongCu_LuotCuoiRong_DungLoiThoaiTruoc_KhongTinhLoi()
    {
        _llm.TraVe(ThoaiKemCongCu("<think>x</think> Tôi ở bếp."))
            .TraVe(ThoaiKemCongCu("Tôi ở bếp."))
            .TraVe(ThoaiKemCongCu("Rồi tôi đi ngủ."))
            .TraLoi("<think>đã nói xong</think>");

        var kq = await Chay(congCu: new CongCuGia("a"));

        Assert.Equal("Tôi ở bếp.\nRồi tôi đi ngủ.", kq.NoiDung);
        Assert.DoesNotContain(_nhatKy.Dong, d => d.CoLoi);
    }

    [Fact]
    public async Task ThoaiKemCongCu_LuotCuoiCoChu_ChiLayLuotCuoi()
    {
        _llm.TraVe(ThoaiKemCongCu("Để tôi nhớ lại.")).TraLoi("Tôi ở bếp.");

        var kq = await Chay(congCu: new CongCuGia("a"));

        Assert.Equal("Tôi ở bếp.", kq.NoiDung);
    }

    [Fact]
    public async Task LuotGoiCongCuChiStreamChu_LuotCuoiRong_VanNemAgentException()
    {
        // Chữ đã stream (có thể là phần suy nghĩ client đã loại) không được dùng lại, kể cả ở lượt gọi công cụ.
        _llm.Buoc((chu, _) =>
        {
            chu!("SUY_NGHI_AN");
            return Task.FromResult(ThoaiKemCongCu(""));
        }).TraLoi("");

        await Assert.ThrowsAsync<AgentException>(() => Chay(congCu: new CongCuGia("a")));
        Assert.True(_nhatKy.LuotMoHinh[^1].CoLoi);
    }

    [Fact]
    public async Task TatDungLoiThoaiKemCongCu_LuotCuoiRong_NemAgentException()
    {
        _llm.TraVe(ThoaiKemCongCu("Để tôi xem sổ tay.")).TraLoi("");
        var yeuCau = Tien.YeuCau();
        yeuCau.DungLoiThoaiKemCongCu = false;

        await Assert.ThrowsAsync<AgentException>(() => Chay(yeuCau, congCu: new CongCuGia("a")));
    }

    [Fact]
    public async Task GhiNhatKyLoi_KhongLamHongLuotChoi()
    {
        _nhatKy.NemKhiGhi = true;
        _llm.GoiCongCu(Tien.Goi("a")).TraLoi("Xong.");

        var kq = await Chay(congCu: new CongCuGia("a"));

        Assert.Equal("Xong.", kq.NoiDung);
    }

    [Fact]
    public async Task TenCongCuBiaQuaDai_CatConNamMuoiKyTuKhiGhiNhatKy()
    {
        _llm.GoiCongCu(Tien.Goi(new string('x', 80))).TraLoi("Xong.");

        await Chay();

        Assert.Equal(50, Assert.Single(_nhatKy.LuotCongCu).TenTool!.Length);
    }

    // Luồng Ollama chỉ có phần suy nghĩ + thẻ đóng </think> (không có câu trả lời). OllamaBoLocThink đã xóa phần
    // suy nghĩ khỏi NoiDung, nhưng AgentRunner thấy NoiDung rỗng nên lấy lại các delta đã phát trước đó.
    private Task<AgentResult> ChayVoiLuongChiCoSuyNghi()
    {
        var http = new HttpGia(() => HttpGia.Ndjson(
            """{"message":{"content":"SUY_NGHI_AN: hung thủ là tôi."},"done":false}""",
            """{"message":{"content":"</think>"},"done":false}""",
            """{"message":{"content":""},"done":true,"done_reason":"stop"}"""));
        var runner = new AgentRunner(new FactoryGia(new OllamaLlmClient(new HttpClient(http), new CauHinhKetNoiAI())), _nhatKy);
        return runner.ChayAsync(Tien.YeuCau(), Array.Empty<ITool>(), null, default);
    }

    [Fact]
    public async Task ChiCoSuyNghiVaTheDong_KhongDuocTraPhanSuyNghiLamCauTraLoi()
    {
        var noiDung = "";
        try
        {
            noiDung = (await ChayVoiLuongChiCoSuyNghi()).NoiDung;
        }
        catch (AgentException)
        {
            // Đúng: không có câu trả lời thì báo lỗi để BLL dùng câu dự phòng
        }

        Assert.DoesNotContain("SUY_NGHI_AN", noiDung);
    }
}
