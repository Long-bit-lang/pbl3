using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using HoSoMat.AI.Llm;
using HoSoMat.Tests.TangAI.HoTro;

namespace HoSoMat.Tests.TangAI;

public class OllamaLlmClientTests
{
    private readonly HttpGia _http = new();
    private const string Xong = """{"message":{"content":""},"done":true,"done_reason":"stop"}""";

    private OllamaLlmClient Client(string url = "http://may-chu:11434/") =>
        new(new HttpClient(_http),
            new CauHinhKetNoiAI { OllamaUrl = url, OllamaKeepAlivePhut = 15, OllamaNumCtx = 12288 });

    private static LlmRequest YeuCau(string model = "qwen3:8b") => new()
    {
        Model = model, SystemPrompt = "Bạn là quản gia.", Messages = new[] { LlmMessage.CuaNguoiDung("Chào ông") },
    };

    private static string Manh(string noiDung) =>
        new JsonObject { ["message"] = new JsonObject { ["content"] = noiDung }, ["done"] = false }.ToJsonString();

    private Task<LlmResponse> Gui(string[] cacDong, List<string>? delta = null)
    {
        _http.XuLy = _ => HttpGia.Ndjson(cacDong);
        return Client().GuiAsync(YeuCau(), delta is null ? null : delta.Add);
    }

    private async Task<LlmException> GuiLoi(Func<HttpResponseMessage> phanHoi, string model = "qwen3:8b")
    {
        _http.XuLy = _ => phanHoi();
        return await Assert.ThrowsAsync<LlmException>(() => Client().GuiAsync(YeuCau(model)));
    }

    // ------------------------------------------------------------------ JSON gửi đi

    [Fact]
    public async Task GuiAsync_PostApiChat_JsonDungVaGiuTiengViet()
    {
        _http.XuLy = _ => HttpGia.Ndjson(Manh("ok"), Xong);

        await Client().GuiAsync(YeuCau());

        var gui = Assert.Single(_http.DaNhan);
        Assert.Equal(HttpMethod.Post, gui.PhuongThuc);
        Assert.Equal("http://may-chu:11434/api/chat", gui.DiaChi.ToString());
        Assert.Contains("Bạn là quản gia.", gui.Than);
        var j = JsonNode.Parse(gui.Than!)!;
        Assert.Equal("qwen3:8b", (string?)j["model"]);
        Assert.True((bool)j["stream"]!);
        Assert.Equal("15m", (string?)j["keep_alive"]);
        Assert.Equal(1024, (int)j["options"]!["num_predict"]!);
        Assert.Equal(12288, (int)j["options"]!["num_ctx"]!);
        Assert.Equal(new[] { "system", "user" }, j["messages"]!.AsArray().Select(m => (string)m!["role"]!));
        Assert.Null(j["tools"]);
        Assert.Null(j["format"]);
    }

    [Theory]
    [InlineData("qwen3:8b", true)]
    [InlineData("Qwen3:14b", true)]
    [InlineData("deepseek-r1:7b", true)]
    [InlineData("llama3.1:8b", false)]
    [InlineData("qwen2.5:7b", false)]
    public void TaoYeuCau_ThinkFalseChiChoModelCoCheDoSuyNghi(string model, bool coThink)
    {
        var j = OllamaLlmClient.TaoYeuCau(YeuCau(model), new CauHinhKetNoiAI());

        if (coThink) Assert.False((bool)j["think"]!);
        else Assert.False(j.ContainsKey("think"));
    }

    private static LlmRequest YeuCauMaxTokens(int maxTokens) => new()
    {
        Model = "m", SystemPrompt = "", Messages = new[] { LlmMessage.CuaNguoiDung("a") }, MaxTokens = maxTokens,
    };

    [Theory]
    [InlineData(100, 100)]
    [InlineData(16000, 16000)]
    [InlineData(0, 1024)]
    public void TaoYeuCau_NumCtxChungChoMoiAgent_KhongTheoMaxTokens(int maxTokens, int duDoan)
    {
        var j = OllamaLlmClient.TaoYeuCau(YeuCauMaxTokens(maxTokens), new CauHinhKetNoiAI());

        Assert.Equal(duDoan, (int)j["options"]!["num_predict"]!);
        Assert.Equal(8192, (int)j["options"]!["num_ctx"]!); // num_ctx khác nhau làm Ollama nạp lại model
        Assert.Single(j["messages"]!.AsArray()); // system trống thì không gửi
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void TaoYeuCau_NumCtxKhongDuong_KhongGuiDeMayChuTuChon(int numCtx)
    {
        var j = OllamaLlmClient.TaoYeuCau(YeuCauMaxTokens(500), new CauHinhKetNoiAI { OllamaNumCtx = numCtx });

        Assert.Equal(500, (int)j["options"]!["num_predict"]!);
        Assert.False(j["options"]!.AsObject().ContainsKey("num_ctx"));
    }

    [Fact]
    public void TaoYeuCau_CongCu_Schema_VaLichSuGoiCongCu()
    {
        var yeuCau = new LlmRequest
        {
            Model = "qwen3:8b", SystemPrompt = "s",
            Messages = new[]
            {
                LlmMessage.CuaNguoiDung("hỏi"),
                new LlmMessage { VaiTro = VaiTroLlm.MoHinh, ToolCalls = new[] { Tien.Goi("tra_cuu", """{"chu_de":"tối"}""") } },
                new LlmMessage
                {
                    VaiTro = VaiTroLlm.NguoiDung, NoiDung = "Trả lời ngay.",
                    ToolResults = new[]
                    {
                        new LlmToolResult { ToolCallId = "call_0", TenTool = "tra_cuu", NoiDung = "kết quả" },
                        new LlmToolResult { ToolCallId = "call_1", TenTool = "khac", NoiDung = "sai", LaLoi = true },
                    },
                },
            },
            Tools = new[] { new LlmToolDefinition { Ten = "tra_cuu", MoTa = "Tra cứu", InputSchema = Tien.Obj("""{"type":"object"}""") } },
            JsonSchemaDauRa = Tien.Obj("""{"type":"object","properties":{}}"""),
        };

        var j = OllamaLlmClient.TaoYeuCau(yeuCau, new CauHinhKetNoiAI());
        var tin = j["messages"]!.AsArray();

        Assert.Equal(new[] { "system", "user", "assistant", "tool", "tool", "user" }, tin.Select(m => (string)m!["role"]!));
        Assert.Equal("tối", (string?)tin[2]!["tool_calls"]![0]!["function"]!["arguments"]!["chu_de"]);
        Assert.Equal("tra_cuu", (string?)tin[3]!["tool_name"]);
        Assert.Equal("kết quả", (string?)tin[3]!["content"]);
        Assert.Equal("LỖI: sai", (string?)tin[4]!["content"]);
        Assert.Equal("Trả lời ngay.", (string?)tin[5]!["content"]);
        Assert.Equal("function", (string?)j["tools"]![0]!["type"]);
        Assert.Equal("Tra cứu", (string?)j["tools"]![0]!["function"]!["description"]);
        Assert.Equal("object", (string?)j["tools"]![0]!["function"]!["parameters"]!["type"]);
        Assert.Equal("object", (string?)j["format"]!["type"]);
    }

    // ------------------------------------------------------------------ đọc NDJSON

    [Fact]
    public async Task Stream_CongDonNoiDung_BaoTungDelta_DocToken()
    {
        var delta = new List<string>();

        var kq = await Gui(new[]
        {
            Manh("Thưa "), "", Manh("ngài."),
            """{"done":true,"done_reason":"stop","prompt_eval_count":120,"eval_count":33}""",
            Manh("THỪA SAU DONE"),
        }, delta);

        Assert.Equal("Thưa ngài.", kq.NoiDung);
        Assert.Equal(new[] { "Thưa ", "ngài." }, delta);
        Assert.Equal((LyDoDung.KetThuc, 120, 33), (kq.LyDoDung, kq.TokenVao, kq.TokenRa));
    }

    [Fact]
    public async Task Stream_LocThinkBiCatGiuaCacManh_VaBoTruongThinking()
    {
        var delta = new List<string>();

        var kq = await Gui(new[]
        {
            Manh("<thi"), Manh("nk>bí mật</th"), Manh("ink>\n\nTôi "),
            """{"message":{"content":"ở bếp <","thinking":"BI_MAT"},"done":false}""",
            Manh("b> a <"), Xong,
        }, delta);

        Assert.Equal("Tôi ở bếp <b> a <", kq.NoiDung);
        Assert.Equal(kq.NoiDung, string.Concat(delta));
    }

    [Fact]
    public async Task Stream_ThinkKhongDong_BoHet()
    {
        var kq = await Gui(new[] { Manh("<think>dở dang </thi"), """{"done":true,"done_reason":"length"}""" });

        Assert.Equal("", kq.NoiDung);
        Assert.Equal(LyDoDung.HetToken, kq.LyDoDung);
    }

    [Fact]
    public async Task Stream_ToolCalls_TuSinhId_VaDocArgumentsDangChuoi()
    {
        var kq = await Gui(new[]
        {
            """{"message":{"content":"","tool_calls":[{"function":{"name":"a","arguments":{"chu_de":"tối"}}},{"id":"abc","function":{"name":"b","arguments":"{\"x\":1}"}}]},"done":false}""",
            """{"message":{"tool_calls":[{"function":{"name":"c"}},{"function":{"name":"d","arguments":""}},{"function":{"name":"e","arguments":"hỏng{"}}]},"done":false}""",
            Xong,
        });

        Assert.Equal(LyDoDung.GoiTool, kq.LyDoDung);
        Assert.Equal(new[] { "call_0", "abc", "call_2", "call_3", "call_4" }, kq.ToolCalls.Select(t => t.Id));
        Assert.Equal("tối", kq.ToolCalls[0].DauVao.GetProperty("chu_de").GetString());
        Assert.Equal(1, kq.ToolCalls[1].DauVao.GetProperty("x").GetInt32());
        Assert.Equal("{}", kq.ToolCalls[2].DauVao.GetRawText());
        Assert.Equal("{}", kq.ToolCalls[3].DauVao.GetRawText());
        Assert.Equal("hỏng{", kq.ToolCalls[4].DauVao.GetString()); // để công cụ báo lỗi tham số
    }

    [Theory]
    [InlineData("{\"error\":\"model crashed\"}", "model crashed")]
    [InlineData("<html>Proxy</html>", "sai định dạng")]
    [InlineData("{\"message\":{\"content\":\"dở\"},\"done\":false}", "bị ngắt")]
    public async Task Stream_DuLieuLoi_NemLlmException(string dong, string mongDoi)
    {
        var ex = await GuiLoi(() => HttpGia.Ndjson(dong));

        Assert.Contains(mongDoi, ex.Message);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("42")]
    public async Task Stream_DongJsonKhongPhaiDoiTuong_PhaiNemLlmException(string dong)
    {
        await GuiLoi(() => HttpGia.Ndjson(dong));
    }

    [Fact]
    public async Task Stream_PhanTuToolCallKhongPhaiDoiTuong_BiBoQua()
    {
        var kq = await Gui(new[] { """{"message":{"content":"ok","tool_calls":[null,"x"]},"done":false}""", Xong });

        Assert.Equal("ok", kq.NoiDung);
        Assert.Empty(kq.ToolCalls);
    }

    // ------------------------------------------------------------------ lỗi HTTP / kết nối

    [Fact]
    public async Task Loi404Model_GoiYOllamaPull()
    {
        var ex = await GuiLoi(() => HttpGia.Json("""{"error":"model \"qwen3:8b\" not found, try pulling it first"}""", HttpStatusCode.NotFound));

        Assert.Equal("Máy chưa có model 'qwen3:8b'. Chạy: ollama pull qwen3:8b", ex.Message);
    }

    [Theory]
    [InlineData(404, "404 page not found", "HTTP 404): 404 page not found")]
    [InlineData(500, "{\"error\":\"out of memory\"}", "HTTP 500): out of memory")]
    [InlineData(400, "{\"error\":\"gemma3:1b does not support tools\"}", "không hỗ trợ gọi công cụ")]
    [InlineData(502, "", "HTTP 502): Bad Gateway")]
    public async Task LoiHttpKhac_ThongDiepTiengViet(int ma, string than, string mongDoi)
    {
        var ex = await GuiLoi(() => HttpGia.Json(than, (HttpStatusCode)ma));

        Assert.Contains(mongDoi, ex.Message);
    }

    [Fact]
    public async Task MatKetNoi_NemLlmExceptionTiengViet()
    {
        var ex = await GuiLoi(() => throw new HttpRequestException("Connection refused"));

        Assert.Equal("Không kết nối được tới Ollama tại http://may-chu:11434/. Hãy cài Ollama và chạy 'ollama serve'.", ex.Message);
        Assert.IsType<HttpRequestException>(ex.InnerException);
    }

    [Fact]
    public async Task HetGioKhongDoNguoiDungHuy_NemLlmException()
    {
        var ex = await GuiLoi(() => throw new TaskCanceledException());

        Assert.Contains("Hết thời gian chờ", ex.Message);
    }

    private sealed class LuongDut : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new IOException("reset");
    }

    [Fact]
    public async Task DutKetNoiKhiDangNhan_NemLlmException()
    {
        var ex = await GuiLoi(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new LuongDut()) });

        Assert.Contains("Mất kết nối", ex.Message);
    }

    [Fact]
    public async Task NguoiDungHuy_NemOperationCanceled_KhongBocThanhLlmException()
    {
        using var huy = new CancellationTokenSource();
        huy.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Client().GuiAsync(YeuCau(), null, huy.Token));

        Assert.Empty(_http.DaNhan);
    }

    [Theory]
    [InlineData("localhost:11434")]
    [InlineData("khong-phai-url")]
    [InlineData("ftp://may-chu")]
    public async Task DiaChiSai_NemLlmException_KhongGuiGi(string url)
    {
        var ex = await Assert.ThrowsAsync<LlmException>(() => Client(url).GuiAsync(YeuCau()));

        Assert.Contains("không hợp lệ", ex.Message);
        Assert.Empty(_http.DaNhan);
    }

    // ------------------------------------------------------------------ kiểm tra kết nối

    private const string DsModel = """{"models":[{"name":"qwen3:8b"},{"model":"llama3.2:latest"},{"x":1},5]}""";

    [Theory]
    [InlineData("qwen3:8b", true)]
    [InlineData("llama3.2", true)]
    [InlineData("QWEN3:8B", true)]
    [InlineData("qwen3", false)]
    [InlineData("mistral", false)]
    public async Task KiemTra_CoHoacThieuModel(string model, bool coModel)
    {
        _http.XuLy = _ => HttpGia.Json(DsModel);

        var kq = await Client().KiemTraKetNoiAsync(model);

        Assert.Equal(coModel, kq.ThanhCong);
        Assert.Equal(new[] { "qwen3:8b", "llama3.2:latest" }, kq.DanhSachModel);
        if (!coModel) Assert.Contains($"ollama pull {model}", kq.ThongDiep);
        Assert.Equal("http://may-chu:11434/api/tags", Assert.Single(_http.DaNhan).DiaChi.ToString());
    }

    [Fact]
    public async Task KiemTra_ModelTrong_ChiLietKe()
    {
        _http.XuLy = _ => HttpGia.Json(DsModel);

        var kq = await Client().KiemTraKetNoiAsync("  ");

        Assert.True(kq.ThanhCong);
        Assert.Contains("2 model", kq.ThongDiep);
    }

    [Theory]
    [InlineData("ket_noi", "ollama serve")]
    [InlineData("het_gio", "Hết thời gian chờ")]
    [InlineData("http_500", "HTTP 500")]
    [InlineData("khong_json", "không trả về dữ liệu của Ollama")]
    public async Task KiemTra_Loi_TraThatBaiKhongNem(string tinhHuong, string mongDoi)
    {
        _http.XuLy = _ => tinhHuong switch
        {
            "ket_noi" => throw new HttpRequestException("refused"),
            "het_gio" => throw new TaskCanceledException(),
            "http_500" => HttpGia.Json("", HttpStatusCode.InternalServerError),
            _ => HttpGia.Json("<html></html>"),
        };

        var kq = await Client().KiemTraKetNoiAsync("qwen3:8b");

        Assert.False(kq.ThanhCong);
        Assert.Contains(mongDoi, kq.ThongDiep);
    }

    [Fact]
    public async Task KiemTra_NguoiDungHuy_NemOperationCanceled()
    {
        using var huy = new CancellationTokenSource();
        huy.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Client().KiemTraKetNoiAsync("qwen3:8b", huy.Token));
    }
}
