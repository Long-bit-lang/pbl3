using System.Net;
using System.Text.Json.Nodes;
using HoSoMat.AI.Llm;
using HoSoMat.DTO;
using HoSoMat.Tests.TangAI.HoTro;

namespace HoSoMat.Tests.TangAI;

/// <summary>ClaudeLlmClient qua HttpClient giả – không gọi API thật, khóa là khóa giả.</summary>
public class ClaudeLlmClientTests
{
    private const string KhoaGia = "sk-ant-khoa-gia-chi-de-kiem-thu";
    private readonly HttpGia _http = new();
    private readonly ClaudeLlmClient _client;

    public ClaudeLlmClientTests()
    {
        // Chỉ xóa biến trong tiến trình kiểm thử để SDK không lấy khóa/địa chỉ thật của máy
        foreach (var bien in new[] { "ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN", "ANTHROPIC_BASE_URL" })
            Environment.SetEnvironmentVariable(bien, null);
        _client = new ClaudeLlmClient(new CauHinhKetNoiAI { AnthropicApiKey = KhoaGia }, new HttpClient(_http));
    }

    private static LlmRequest YeuCau(string model = "claude-opus-5-5", string loai = LoaiAgent.NPC, int maxTokens = 1024) => new()
    {
        Model = model, LoaiAgent = loai, MaxTokens = maxTokens, SystemPrompt = "Bạn là quản gia.",
        Messages = new[] { LlmMessage.CuaNguoiDung("Chào ông") },
    };

    private static string Phan(string content, string stopReason, string usage = """{"input_tokens":10,"output_tokens":20}""") =>
        $$"""
        {"id":"msg_1","type":"message","role":"assistant","model":"claude-opus-5-5","content":{{content}},
         "stop_reason":"{{stopReason}}","stop_sequence":null,"usage":{{usage}}}
        """;

    private const string VanBan = """[{"type":"text","text":"Thưa ngài."}]""";
    private const string CoToolUse =
        """[{"type":"thinking","thinking":"","signature":"chu-ky-1"},{"type":"text","text":"Để tôi nhớ."},{"type":"tool_use","id":"toolu_1","name":"tra_cuu","input":{"chu_de":"tối"}}]""";

    private async Task<(JsonNode Than, YeuCauDaNhan Gui)> ThanGui(LlmRequest yeuCau)
    {
        _http.XuLy = _ => HttpGia.Json(Phan(VanBan, "end_turn"));
        await _client.GuiAsync(yeuCau);
        var gui = _http.DaNhan[^1];
        return (JsonNode.Parse(gui.Than!)!, gui);
    }

    // ------------------------------------------------------------------ tham số gửi đi

    [Theory]
    [InlineData("claude-fable-5-2", true)]
    [InlineData("claude-fable-5-1", true)]
    [InlineData("claude-opus-5-5", true)]
    [InlineData("claude-opus-5", true)]
    [InlineData("claude-sonnet-5-5", true)]
    [InlineData("claude-haiku-5-5", false)]
    [InlineData("claude-sonnet-4-6", false)]
    [InlineData("claude-opus-4-8", false)]
    public async Task FallbacksVaHeaderBeta_ChiChoModelTrongDanhSach(string model, bool coFallback)
    {
        var (than, gui) = await ThanGui(YeuCau(model));

        Assert.Equal("/v1/messages", gui.DiaChi.AbsolutePath);
        Assert.Equal(coFallback, than.AsObject().ContainsKey("fallbacks"));
        var beta = gui.Header.GetValueOrDefault("anthropic-beta", "");
        Assert.Equal(coFallback, beta.Contains("server-side-fallback-2026-07-01"));
        if (coFallback) Assert.Equal("default", (string?)than["fallbacks"]);
    }

    [Theory]
    [InlineData("claude-opus-5-5", LoaiAgent.NPC, "low")]
    [InlineData("claude-haiku-5-5", LoaiAgent.TroLy, "low")]
    [InlineData("claude-opus-5-5", LoaiAgent.ThamPhan, "medium")]
    [InlineData("claude-sonnet-5-5", LoaiAgent.BienKich, "high")]
    [InlineData("claude-haiku-4-5", LoaiAgent.NPC, null)]
    public async Task Effort_TheoModelVaLoaiAgent(string model, string loai, string? effort)
    {
        var (than, _) = await ThanGui(YeuCau(model, loai));

        Assert.Equal(effort, (string?)than["output_config"]?["effort"]);
    }

    [Theory]
    [InlineData(700, 4096)]
    [InlineData(16000, 16000)]
    public async Task MaxTokens_ToiThieuChoClaude(int maxTokens, int mongDoi)
    {
        var (than, gui) = await ThanGui(YeuCau(maxTokens: maxTokens));

        Assert.Equal(mongDoi, (int)than["max_tokens"]!);
        Assert.Equal("Bạn là quản gia.", (string?)than["system"]);
        Assert.Equal("ephemeral", (string?)than["cache_control"]!["type"]);
        Assert.Equal("Bearer " + KhoaGia, gui.Header["Authorization"]); // SDK 13.x gửi API key dạng Bearer
        foreach (var truong in new[] { "tools", "thinking", "temperature", "tool_choice", "stream" })
            Assert.False(than.AsObject().ContainsKey(truong), truong);
    }

    [Fact]
    public async Task CongCuVaStructuredOutput_SchemaDuocLamSach_Strict()
    {
        const string schema = """{"type":"object","properties":{"x":{"type":"integer","minimum":-10,"maximum":10}},"required":["x"]}""";
        var yeuCau = new LlmRequest
        {
            Model = "claude-haiku-4-5", SystemPrompt = "", Messages = new[] { LlmMessage.CuaNguoiDung("a") },
            Tools = new[] { new LlmToolDefinition { Ten = "t", MoTa = "m", InputSchema = Tien.Obj(schema) } },
            JsonSchemaDauRa = Tien.Obj(schema),
        };

        var (than, _) = await ThanGui(yeuCau);
        var congCu = than["tools"]![0]!;

        Assert.False(than.AsObject().ContainsKey("system"));
        Assert.True((bool)congCu["strict"]!);
        foreach (var s in new[] { congCu["input_schema"]!, than["output_config"]!["format"]!["schema"]! })
        {
            Assert.False((bool)s["additionalProperties"]!);
            Assert.Null(s["properties"]!["x"]!["minimum"]);
            Assert.Contains("minimum = -10", (string?)s["properties"]!["x"]!["description"]);
        }
        Assert.Equal("json_schema", (string?)than["output_config"]!["format"]!["type"]);
    }

    [Fact]
    public void LamSachSchema_DeQuy_GiuEnum_KhongSuaBanGoc()
    {
        var goc = Tien.Obj("""
            {"type":"object","additionalProperties":true,
             "properties":{"minimum":{"type":"string","enum":["a"],"maxLength":3,"description":"Mô tả"},
                           "ds":{"type":"array","minItems":1,"items":{"type":"object","properties":{}}},
                           "chon":{"anyOf":[{"type":"string","minLength":1},{"type":"null"}]}}}
            """);
        var banDau = goc.ToJsonString();

        var sach = ClaudeLlmClient.LamSachSchema(goc);
        var p = sach["properties"]!;

        Assert.Equal(banDau, goc.ToJsonString());
        Assert.True((bool)sach["additionalProperties"]!); // đã khai thì giữ
        Assert.Equal("a", (string?)p["minimum"]!["enum"]![0]); // tên tham số trùng từ khóa không bị xóa
        Assert.Equal("Mô tả (Ràng buộc: maxLength = 3)", (string?)p["minimum"]!["description"]);
        Assert.Null(p["ds"]!["minItems"]);
        Assert.False((bool)p["ds"]!["items"]!["additionalProperties"]!);
        Assert.Null(p["chon"]!["anyOf"]![0]!["minLength"]);
    }

    [Fact]
    public async Task LichSu_GuiLaiKhoiGocVaKetQuaCongCu()
    {
        _http.XuLy = _ => HttpGia.Json(Phan(CoToolUse, "tool_use"));
        var r1 = await _client.GuiAsync(YeuCau());

        var (than, _) = await ThanGui(new LlmRequest
        {
            Model = "claude-opus-5-5", SystemPrompt = "s",
            Messages = new[]
            {
                LlmMessage.CuaNguoiDung("hỏi"),
                new LlmMessage { VaiTro = VaiTroLlm.MoHinh, NoiDung = r1.NoiDung, ToolCalls = r1.ToolCalls, DuLieuGoc = r1.DuLieuGoc },
                new LlmMessage
                {
                    VaiTro = VaiTroLlm.NguoiDung, NoiDung = "Trả lời ngay.",
                    ToolResults = new[] { new LlmToolResult { ToolCallId = "toolu_1", TenTool = "tra_cuu", NoiDung = "", LaLoi = true } },
                },
                // Lượt không có dữ liệu gốc (dựng lại từ CSDL hoặc từ nhà cung cấp khác)
                new LlmMessage { VaiTro = VaiTroLlm.MoHinh, ToolCalls = new[] { Tien.Goi("t", """{"a":1}""", "id9") } },
                LlmMessage.CuaNguoiDung(" "),
            },
        });
        var tin = than["messages"]!.AsArray();

        Assert.Equal("chu-ky-1", (string?)tin[1]!["content"]![0]!["signature"]);
        Assert.Equal(new[] { "thinking", "text", "tool_use" }, tin[1]!["content"]!.AsArray().Select(k => (string)k!["type"]!));
        var ketQua = tin[2]!["content"]![0]!;
        Assert.Equal("tool_result", (string?)ketQua["type"]);
        Assert.Equal("toolu_1", (string?)ketQua["tool_use_id"]);
        Assert.True((bool)ketQua["is_error"]!);
        Assert.Equal("...", (string?)ketQua["content"]); // API không nhận chuỗi rỗng
        Assert.Equal("Trả lời ngay.", (string?)tin[2]!["content"]![1]!["text"]);
        Assert.Equal("id9", (string?)tin[3]!["content"]![0]!["id"]);
        Assert.Equal(1, (int)tin[3]!["content"]![0]!["input"]!["a"]!);
        Assert.Equal("...", (string?)tin[4]!["content"]);
    }

    // ------------------------------------------------------------------ đọc phản hồi

    [Fact]
    public async Task PhanHoi_ToolUse_GoiTool_CongTokenCache()
    {
        _http.XuLy = _ => HttpGia.Json(Phan(CoToolUse, "tool_use",
            """{"input_tokens":10,"output_tokens":20,"cache_creation_input_tokens":100,"cache_read_input_tokens":5}"""));
        var chu = new List<string>();

        var kq = await _client.GuiAsync(YeuCau(), chu.Add);

        Assert.Equal(LyDoDung.GoiTool, kq.LyDoDung);
        var goi = Assert.Single(kq.ToolCalls);
        Assert.Equal(("toolu_1", "tra_cuu"), (goi.Id, goi.Ten));
        Assert.Equal("tối", goi.DauVao.GetProperty("chu_de").GetString());
        Assert.Equal("Để tôi nhớ.", kq.NoiDung);
        Assert.Equal("Để tôi nhớ.", Assert.Single(chu));
        Assert.Equal((115, 20), (kq.TokenVao, kq.TokenRa));
        Assert.NotNull(kq.DuLieuGoc);
    }

    [Theory]
    [InlineData("end_turn", LyDoDung.KetThuc)]
    [InlineData("stop_sequence", LyDoDung.KetThuc)]
    [InlineData("max_tokens", LyDoDung.HetToken)]
    [InlineData("model_context_window_exceeded", LyDoDung.HetToken)]
    [InlineData("refusal", LyDoDung.TuChoi)]
    [InlineData("pause_turn", LyDoDung.Khac)]
    public async Task PhanHoi_LyDoDung_ChiThucThiCongCuKhiDungDeGoiCongCu(string stopReason, LyDoDung mongDoi)
    {
        _http.XuLy = _ => HttpGia.Json(Phan(CoToolUse, stopReason));
        var chu = new List<string>();

        var kq = await _client.GuiAsync(YeuCau(), chu.Add);

        Assert.Equal(mongDoi, kq.LyDoDung);
        Assert.Empty(kq.ToolCalls);
        Assert.Equal(mongDoi == LyDoDung.TuChoi ? 0 : 1, chu.Count); // bị từ chối thì không hiển thị chữ
    }

    // ------------------------------------------------------------------ lỗi

    private async Task<LlmException> GuiLoi(int ma, string kieu)
    {
        _http.XuLy = _ => HttpGia.Json(
            $$"""{"type":"error","error":{"type":"{{kieu}}","message":"thông điệp gốc"},"request_id":"req_1"}""",
            (HttpStatusCode)ma);
        return await Assert.ThrowsAsync<LlmException>(() => _client.GuiAsync(YeuCau()));
    }

    [Theory]
    [InlineData(401, "authentication_error", "không hợp lệ hoặc đã bị thu hồi")]
    [InlineData(403, "permission_error", "lỗi 403")]
    [InlineData(404, "not_found_error", "không có model 'claude-opus-5-5'")]
    [InlineData(400, "invalid_request_error", "(lỗi 400): thông điệp gốc")]
    [InlineData(429, "rate_limit_error", "giới hạn tốc độ")]
    [InlineData(500, "api_error", "lỗi phía máy chủ")]
    [InlineData(529, "overloaded_error", "quá tải")]
    public async Task LoiHttp_ThongDiepTiengViet_KhongLoKhoa(int ma, string kieu, string mongDoi)
    {
        var ex = await GuiLoi(ma, kieu);

        Assert.Contains(mongDoi, ex.Message);
        Assert.DoesNotContain(KhoaGia, ex.Message);
    }

    private async Task GuiNhanThanSaiDinhDang(string than)
    {
        _http.XuLy = _ => HttpGia.Json(than);

        var ex = await Assert.ThrowsAsync<LlmException>(() => _client.GuiAsync(YeuCau()));

        Assert.Contains("sai định dạng", ex.Message);
    }

    [Fact]
    public Task PhanHoi200KhongPhaiJson_NemLlmException() => GuiNhanThanSaiDinhDang("<html>Trang đăng nhập Wi-Fi</html>");

    [Fact]
    public Task PhanHoi200ThieuTruong_NemLlmException() => GuiNhanThanSaiDinhDang("{}");

    [Fact]
    public async Task MatMang_BaoKiemTraInternet()
    {
        _http.XuLy = _ => throw new HttpRequestException("Name or service not known");

        var ex = await Assert.ThrowsAsync<LlmException>(() => _client.GuiAsync(YeuCau()));

        Assert.Contains("Không kết nối được tới Claude API", ex.Message);
    }

    [Fact]
    public async Task NguoiDungHuy_NemOperationCanceled()
    {
        using var huy = new CancellationTokenSource();
        huy.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _client.GuiAsync(YeuCau(), null, huy.Token));

        Assert.Empty(_http.DaNhan);
    }

    [Theory]
    [InlineData(typeof(HttpRequestException), "Không kết nối được")]
    [InlineData(typeof(IOException), "Không kết nối được")]
    [InlineData(typeof(TaskCanceledException), "Hết thời gian chờ")]
    [InlineData(typeof(System.Text.Json.JsonException), "sai định dạng")]
    [InlineData(typeof(InvalidOperationException), "InvalidOperationException")]
    public void MoTaLoi_TheoLoaiNgoaiLe(Type kieu, string mongDoi) =>
        Assert.Contains(mongDoi, ClaudeLlmClient.MoTaLoi((Exception)Activator.CreateInstance(kieu)!, "m"));

    // ------------------------------------------------------------------ khóa và kiểm tra kết nối

    [Fact]
    public async Task KhongCoKhoa_BaoLoiTiengViet_KhongGuiGi()
    {
        var client = new ClaudeLlmClient(new CauHinhKetNoiAI(), new HttpClient(_http));

        var ex = await Assert.ThrowsAsync<LlmException>(() => client.GuiAsync(YeuCau()));
        var kq = await client.KiemTraKetNoiAsync("claude-haiku-5-5");

        Assert.Contains("ANTHROPIC_API_KEY", ex.Message);
        Assert.False(kq.ThanhCong);
        Assert.Contains("ANTHROPIC_API_KEY", kq.ThongDiep);
        Assert.Empty(_http.DaNhan);
    }

    [Fact]
    public async Task KiemTra_ModelTrong_YeuCauNhapTen()
    {
        var kq = await _client.KiemTraKetNoiAsync("  ");

        Assert.False(kq.ThanhCong);
        Assert.Contains("claude-haiku-5-5", kq.ThongDiep);
        Assert.Empty(_http.DaNhan);
    }

    [Fact]
    public async Task KiemTra_ThanhCong()
    {
        _http.XuLy = _ => HttpGia.Json(
            """{"type":"model","id":"claude-haiku-5-5","display_name":"Haiku","created_at":"2026-01-01T00:00:00Z"}""");

        var kq = await _client.KiemTraKetNoiAsync("claude-haiku-5-5");

        Assert.True(kq.ThanhCong, kq.ThongDiep);
        Assert.Equal(new[] { "claude-haiku-5-5" }, kq.DanhSachModel);
        Assert.EndsWith("/v1/models/claude-haiku-5-5", Assert.Single(_http.DaNhan).DiaChi.AbsolutePath);
    }

    [Fact]
    public async Task KiemTra_SaiTenModel_TraThatBai()
    {
        _http.XuLy = _ => HttpGia.Json("""{"type":"error","error":{"type":"not_found_error","message":"x"}}""", HttpStatusCode.NotFound);

        var kq = await _client.KiemTraKetNoiAsync("claude-bia");

        Assert.False(kq.ThanhCong);
        Assert.Contains("'claude-bia'", kq.ThongDiep);
    }
}
