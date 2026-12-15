using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using HoSoMat.DTO;

namespace HoSoMat.AI.Llm;

/// <summary>
/// Adapter cho Claude API (tùy chọn, tính phí theo token) dùng SDK chính thức <c>Anthropic</c>.
/// Mỗi lượt gọi KHÔNG streaming để nhận trọn các khối (thinking, tool_use...) và gửi lại nguyên vẹn ở lượt sau
/// qua <see cref="LlmResponse.DuLieuGoc"/>; xong mới báo toàn bộ văn bản cho <c>khiCoChu</c> một lần.
/// Mọi model đều đi qua endpoint beta của Messages API (<c>client.Beta.Messages</c>) để chỉ có một bộ kiểu dữ liệu;
/// chỉ model hỗ trợ fallback phía máy chủ mới bật header beta và <c>fallbacks: "default"</c>,
/// model khác không gửi header beta nào nên tương đương endpoint thường.
/// </summary>
public sealed class ClaudeLlmClient : ILlmClient
{
    private const string BetaFallbackMayChu = "server-side-fallback-2026-07-01";

    /// <summary>Model hỗ trợ tham số effort (so khớp theo tiền tố tên).</summary>
    private static readonly string[] ModelHoTroEffort =
    {
        "claude-fable-", "claude-mythos-", "claude-opus-5", "claude-opus-4-8", "claude-opus-4-7", "claude-opus-4-6",
        "claude-sonnet-5", "claude-sonnet-4-6", "claude-haiku-5-5",
    };

    /// <summary>Model hỗ trợ fallback phía máy chủ khi bị bộ lọc an toàn từ chối (so khớp đúng tên).</summary>
    private static readonly string[] ModelHoTroFallback =
    {
        "claude-fable-5-2", "claude-fable-5-1", "claude-opus-5-5", "claude-opus-5", "claude-sonnet-5-5",
    };

    /// <summary>
    /// Từ khóa JSON Schema mà structured outputs / strict tool use KHÔNG hỗ trợ: bỏ khỏi schema gửi đi và ghi vào
    /// mô tả để mô hình vẫn biết ràng buộc (công cụ vẫn tự kiểm tra lại đầu vào theo schema gốc).
    /// </summary>
    private static readonly HashSet<string> TuKhoaSchemaKhongHoTro = new(StringComparer.Ordinal)
    {
        "minimum", "maximum", "exclusiveMinimum", "exclusiveMaximum", "multipleOf",
        "minLength", "maxLength", "minItems", "maxItems", "uniqueItems",
    };

    private static readonly TimeSpan ThoiGianChoKiemTra = TimeSpan.FromSeconds(20);

    private readonly CauHinhKetNoiAI _cauHinh;
    private readonly HttpClient? _httpRieng;
    private readonly object _khoa = new();
    private AnthropicClient? _client;

    public ClaudeLlmClient(CauHinhKetNoiAI cauHinh) : this(cauHinh, null)
    {
    }

    /// <summary>Dành cho kiểm thử: dùng HttpClient riêng (vd giả lập máy chủ, không gọi API thật).</summary>
    internal ClaudeLlmClient(CauHinhKetNoiAI cauHinh, HttpClient? httpRieng)
    {
        _cauHinh = cauHinh ?? throw new ArgumentNullException(nameof(cauHinh));
        _httpRieng = httpRieng;
    }

    public string NhaCungCap => NhaCungCapAI.Claude;

    public async Task<LlmResponse> GuiAsync(LlmRequest yeuCau, Action<string>? khiCoChu = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(yeuCau);
        ct.ThrowIfCancellationRequested();

        AnthropicClient client = LayClient();
        MessageCreateParams thamSo = TaoThamSo(yeuCau);

        LlmResponse ketQua;
        try
        {
            // Đọc trường của phản hồi cũng nằm trong try: SDK chỉ báo lỗi thiếu/sai trường khi truy cập trường đó
            ketQua = ChuyenPhanHoi(await client.Beta.Messages.Create(thamSo, ct));
        }
        catch (Exception ex) when (LaLoiGoiApi(ex, ct))
        {
            throw new LlmException(MoTaLoi(ex, yeuCau.Model.Trim()), ex);
        }

        // Không streaming: báo toàn bộ văn bản một lần (bị từ chối thì không hiển thị phần dở dang)
        if (ketQua.LyDoDung != LyDoDung.TuChoi && ketQua.NoiDung.Length > 0)
            khiCoChu?.Invoke(ketQua.NoiDung);
        return ketQua;
    }

    public async Task<KetQuaKetNoiAIDTO> KiemTraKetNoiAsync(string model, CancellationToken ct = default)
    {
        string tenModel = (model ?? "").Trim();
        if (LayKhoaApi() is null)
        {
            return ThatBai("Chưa cấu hình khóa Claude API. Hãy tạo khóa tại https://platform.claude.com, đặt vào biến môi trường "
                + $"{MacDinhAI.BienMoiTruongKhoaClaude} rồi khởi động lại ứng dụng.");
        }
        if (tenModel.Length == 0)
            return ThatBai($"Hãy nhập tên model Claude, ví dụ {MacDinhAI.ModelClaudeGoiNhieu}.");

        using var hetGio = CancellationTokenSource.CreateLinkedTokenSource(ct);
        hetGio.CancelAfter(ThoiGianChoKiemTra);
        try
        {
            var thongTin = await LayClient().Models.Retrieve(tenModel, cancellationToken: hetGio.Token);
            return new KetQuaKetNoiAIDTO
            {
                ThanhCong = true,
                ThongDiep = $"Kết nối Claude API thành công. Model '{thongTin.ID}' sẵn sàng (tính phí theo token).",
                DanhSachModel = new List<string> { thongTin.ID },
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // người dùng chủ động hủy
        }
        catch (LlmException ex)
        {
            return ThatBai(ex.Message);
        }
        catch (Exception ex) when (LaLoiGoiApi(ex, ct))
        {
            return ThatBai(MoTaLoi(ex, tenModel));
        }
    }

    // ===================== Khởi tạo client =====================

    /// <summary>Tạo AnthropicClient ở lần gọi đầu (lười) – máy không dùng Claude thì không cần khóa.</summary>
    private AnthropicClient LayClient()
    {
        lock (_khoa)
        {
            if (_client is not null)
                return _client;

            string khoa = LayKhoaApi()
                ?? throw new LlmException($"Chưa cấu hình khóa Claude API (biến môi trường {MacDinhAI.BienMoiTruongKhoaClaude}).");
            _client = _httpRieng is null
                ? new AnthropicClient { ApiKey = khoa }
                : new AnthropicClient { ApiKey = khoa, HttpClient = _httpRieng };
            return _client;
        }
    }

    /// <summary>Khóa trong cấu hình, nếu không có thì đọc biến môi trường ANTHROPIC_API_KEY (không lưu khóa trong mã nguồn).</summary>
    private string? LayKhoaApi()
    {
        string? khoa = _cauHinh.AnthropicApiKey;
        if (string.IsNullOrWhiteSpace(khoa))
            khoa = Environment.GetEnvironmentVariable(MacDinhAI.BienMoiTruongKhoaClaude);
        return string.IsNullOrWhiteSpace(khoa) ? null : khoa.Trim();
    }

    // ===================== Tạo yêu cầu (hàm thuần, kiểm thử được) =====================

    /// <summary>Chuyển yêu cầu trung lập thành tham số của SDK. Trường không dùng thì không gán (không gửi đi).</summary>
    internal static MessageCreateParams TaoThamSo(LlmRequest yeuCau)
    {
        string model = yeuCau.Model.Trim();
        var tinNhans = new List<BetaMessageParam>();
        foreach (var tin in yeuCau.Messages)
            tinNhans.Add(tin.VaiTro == VaiTroLlm.NguoiDung ? TaoTinNguoiDung(tin) : TaoTinMoHinh(tin));

        var thamSo = new MessageCreateParams
        {
            Model = model,
            // Claude tính cả phần suy nghĩ vào max_tokens nên cần mức tối thiểu
            MaxTokens = Math.Max(yeuCau.MaxTokens, MacDinhAI.SoTokenToiThieuClaude),
            Messages = tinNhans,
            // Prompt caching tự động: máy chủ tự đặt điểm cache ở cuối phần có thể dùng lại
            CacheControl = new BetaCacheControlEphemeral(),
        };

        if (!string.IsNullOrWhiteSpace(yeuCau.SystemPrompt))
            thamSo = thamSo with { System = yeuCau.SystemPrompt };

        if (yeuCau.Tools.Count > 0)
            thamSo = thamSo with { Tools = yeuCau.Tools.Select(TaoCongCu).ToList() };

        BetaOutputConfig? cauHinhDauRa = TaoCauHinhDauRa(yeuCau, model);
        if (cauHinhDauRa is not null)
            thamSo = thamSo with { OutputConfig = cauHinhDauRa };

        // Bị bộ lọc an toàn từ chối thì máy chủ tự chạy lại bằng model thay thế mặc định trong cùng lượt gọi
        if (ModelHoTroFallback.Contains(model, StringComparer.OrdinalIgnoreCase))
            thamSo = thamSo with { Betas = [BetaFallbackMayChu], Fallbacks = new Default() };

        return thamSo;
    }

    private static BetaMessageParam TaoTinNguoiDung(LlmMessage tin)
    {
        if (tin.ToolResults.Count == 0)
            return new BetaUserMessageParam { Content = KhongRong(tin.NoiDung) };

        // Kết quả công cụ đi trước, văn bản kèm theo (nếu có) đi sau
        var cacKhoi = new List<BetaContentBlockParam>();
        foreach (var kq in tin.ToolResults)
        {
            cacKhoi.Add(new BetaToolResultBlockParam
            {
                ToolUseID = kq.ToolCallId,
                Content = KhongRong(kq.NoiDung),
                IsError = kq.LaLoi,
            });
        }
        if (!string.IsNullOrWhiteSpace(tin.NoiDung))
            cacKhoi.Add(new BetaTextBlockParam { Text = tin.NoiDung });
        return new BetaUserMessageParam { Content = cacKhoi };
    }

    private static BetaMessageParam TaoTinMoHinh(LlmMessage tin)
    {
        // Dữ liệu gốc do chính client này tạo: gửi lại nguyên vẹn mọi khối (thinking, tool_use, fallback...)
        if (tin.DuLieuGoc is DuLieuGocClaude goc && goc.CacKhoi.Count > 0)
            return new BetaAssistantMessageParam { Content = goc.CacKhoi.Select(khoi => new BetaContentBlockParam(khoi)).ToList() };

        // Lịch sử đọc từ CSDL (không có dữ liệu gốc): dựng lại khối văn bản (+ tool_use nếu có)
        var cacKhoi = new List<BetaContentBlockParam>();
        if (!string.IsNullOrWhiteSpace(tin.NoiDung))
            cacKhoi.Add(new BetaTextBlockParam { Text = tin.NoiDung });
        foreach (var goi in tin.ToolCalls)
            cacKhoi.Add(new BetaContentBlockParam(TaoKhoiToolUse(goi)));
        if (cacKhoi.Count == 0)
            cacKhoi.Add(new BetaTextBlockParam { Text = KhongRong(null) });
        return new BetaAssistantMessageParam { Content = cacKhoi };
    }

    private static JsonElement TaoKhoiToolUse(LlmToolCall goi)
    {
        var khoi = new JsonObject
        {
            ["type"] = "tool_use",
            ["id"] = goi.Id,
            ["name"] = goi.Ten,
            ["input"] = goi.DauVao.ValueKind == JsonValueKind.Object ? JsonNode.Parse(goi.DauVao.GetRawText()) : new JsonObject(),
        };
        return JsonSerializer.SerializeToElement(khoi);
    }

    /// <summary>API không nhận khối văn bản rỗng.</summary>
    private static string KhongRong(string? vanBan) => string.IsNullOrWhiteSpace(vanBan) ? "..." : vanBan;

    private static BetaToolUnion TaoCongCu(LlmToolDefinition congCu) => new BetaTool
    {
        Name = congCu.Ten,
        Description = congCu.MoTa,
        InputSchema = InputSchema.FromRawUnchecked(ChuyenThanhTuDien(LamSachSchema(congCu.InputSchema))),
        // strict: máy chủ bảo đảm tham số đúng schema (công cụ vẫn kiểm tra lại)
        Strict = true,
    };

    /// <summary>output_config: mức effort theo loại agent (nếu model hỗ trợ) và/hoặc JSON Schema của câu trả lời.</summary>
    private static BetaOutputConfig? TaoCauHinhDauRa(LlmRequest yeuCau, string model)
    {
        Effort? mucEffort = ModelHoTroEffort.Any(tienTo => model.StartsWith(tienTo, StringComparison.OrdinalIgnoreCase))
            ? ChonEffort(yeuCau.LoaiAgent)
            : null;
        BetaJsonOutputFormat? dinhDang = yeuCau.JsonSchemaDauRa is null
            ? null
            : new BetaJsonOutputFormat { Schema = ChuyenThanhTuDien(LamSachSchema(yeuCau.JsonSchemaDauRa)) };

        if (mucEffort is Effort effort)
            return dinhDang is null ? new BetaOutputConfig { Effort = effort } : new BetaOutputConfig { Effort = effort, Format = dinhDang };
        return dinhDang is null ? null : new BetaOutputConfig { Format = dinhDang };
    }

    /// <summary>NPC/Trợ lý được gọi nhiều → effort thấp (nhanh, rẻ); Thẩm phán vừa; Biên kịch cần suy luận nhiều → cao.</summary>
    private static Effort? ChonEffort(string loaiAgent) => loaiAgent switch
    {
        LoaiAgent.NPC or LoaiAgent.TroLy => Effort.Low,
        LoaiAgent.ThamPhan => Effort.Medium,
        LoaiAgent.BienKich => Effort.High,
        _ => null,
    };

    /// <summary>
    /// Sao chép schema, bỏ các từ khóa structured outputs không hỗ trợ (ghi lại vào "description")
    /// và bảo đảm mọi object có <c>additionalProperties: false</c> như strict mode yêu cầu.
    /// </summary>
    internal static JsonObject LamSachSchema(JsonObject schema)
    {
        var ketQua = new JsonObject();
        var rangBuoc = new List<string>();
        foreach (var (ten, giaTri) in schema)
        {
            if (TuKhoaSchemaKhongHoTro.Contains(ten))
            {
                rangBuoc.Add($"{ten} = {giaTri?.ToJsonString()}");
                continue;
            }
            ketQua[ten] = ten switch
            {
                "properties" or "$defs" or "definitions" when giaTri is JsonObject tapCon => LamSachTapSchema(tapCon),
                "items" when giaTri is JsonObject con => LamSachSchema(con),
                "anyOf" or "allOf" or "oneOf" when giaTri is JsonArray mang =>
                    new JsonArray(mang.Select(phanTu => phanTu is JsonObject o ? LamSachSchema(o) : phanTu?.DeepClone()).ToArray()),
                _ => giaTri?.DeepClone(),
            };
        }

        if (rangBuoc.Count > 0)
        {
            string moTa = ketQua["description"] is JsonValue giaTriMoTa && giaTriMoTa.TryGetValue(out string? s) ? s : "";
            ketQua["description"] = (moTa.Length > 0 ? moTa + " " : "") + "(Ràng buộc: " + string.Join(", ", rangBuoc) + ")";
        }

        bool laObject = ketQua["type"] is JsonValue kieu && kieu.TryGetValue(out string? tenKieu) && tenKieu == "object";
        if (laObject && !ketQua.ContainsKey("additionalProperties"))
            ketQua["additionalProperties"] = false;
        return ketQua;
    }

    private static JsonObject LamSachTapSchema(JsonObject tap)
    {
        var ketQua = new JsonObject();
        foreach (var (ten, giaTri) in tap)
            ketQua[ten] = giaTri is JsonObject con ? LamSachSchema(con) : giaTri?.DeepClone();
        return ketQua;
    }

    private static Dictionary<string, JsonElement> ChuyenThanhTuDien(JsonObject doiTuong)
    {
        var ketQua = new Dictionary<string, JsonElement>();
        foreach (var (ten, giaTri) in doiTuong)
            ketQua[ten] = JsonSerializer.SerializeToElement(giaTri);
        return ketQua;
    }

    // ===================== Đọc phản hồi (hàm thuần, kiểm thử được) =====================

    /// <summary>Chuyển phản hồi của SDK thành LlmResponse trung lập.</summary>
    internal static LlmResponse ChuyenPhanHoi(BetaMessage phanHoi)
    {
        var vanBan = new StringBuilder();
        var toolCalls = new List<LlmToolCall>();
        foreach (BetaContentBlock khoi in phanHoi.Content)
        {
            if (khoi.TryPickText(out BetaTextBlock? text))
            {
                vanBan.Append(text.Text);
            }
            else if (khoi.TryPickToolUse(out BetaToolUseBlock? toolUse))
            {
                toolCalls.Add(new LlmToolCall
                {
                    Id = toolUse.ID,
                    Ten = toolUse.Name,
                    DauVao = JsonSerializer.SerializeToElement(toolUse.Input),
                });
            }
            // Khối khác (thinking, fallback...) không hiển thị nhưng vẫn nằm trong DuLieuGoc để gửi lại
        }

        LyDoDung lyDo = phanHoi.StopReason?.Raw() switch
        {
            "tool_use" => toolCalls.Count > 0 ? LyDoDung.GoiTool : LyDoDung.KetThuc,
            "max_tokens" or "model_context_window_exceeded" => LyDoDung.HetToken,
            "refusal" => LyDoDung.TuChoi,
            "end_turn" or "stop_sequence" or null => LyDoDung.KetThuc,
            _ => LyDoDung.Khac,
        };

        // Chỉ thực thi công cụ khi mô hình dừng để gọi công cụ: lời gọi bị cắt do hết token
        // vẫn có thể là JSON hợp lệ nhưng thiếu nội dung, không được chạy.
        if (lyDo != LyDoDung.GoiTool)
            toolCalls.Clear();

        // Với prompt caching, input_tokens chỉ là phần chưa cache: cộng thêm phần ghi/đọc cache để ra tổng token vào
        long tokenVao = phanHoi.Usage.InputTokens
            + (phanHoi.Usage.CacheCreationInputTokens ?? 0)
            + (phanHoi.Usage.CacheReadInputTokens ?? 0);

        return new LlmResponse
        {
            NoiDung = vanBan.ToString().Trim(),
            ToolCalls = toolCalls,
            LyDoDung = lyDo,
            TokenVao = (int)Math.Min(tokenVao, int.MaxValue),
            TokenRa = (int)Math.Min(phanHoi.Usage.OutputTokens, int.MaxValue),
            DuLieuGoc = new DuLieuGocClaude(phanHoi.Content.Select(khoi => khoi.Json.Clone()).ToList()),
        };
    }

    // ===================== Lỗi =====================

    /// <summary>Lỗi từ việc gọi API (SDK, mạng, hết thời gian chờ của SDK) – không gồm việc người dùng hủy.</summary>
    private static bool LaLoiGoiApi(Exception ex, CancellationToken ct) => ex switch
    {
        OperationCanceledException => !ct.IsCancellationRequested,
        AnthropicException or HttpRequestException or IOException or JsonException => true,
        _ => false,
    };

    /// <summary>Thông điệp tiếng Việt cho từng loại lỗi của SDK (lớp cụ thể đứng trước lớp cha).</summary>
    internal static string MoTaLoi(Exception ex, string model) => ex switch
    {
        AnthropicUnauthorizedException =>
            $"Khóa Claude API không hợp lệ hoặc đã bị thu hồi (lỗi 401). Hãy kiểm tra biến môi trường {MacDinhAI.BienMoiTruongKhoaClaude}.",
        AnthropicForbiddenException => "Khóa Claude API không có quyền dùng model hoặc tính năng này (lỗi 403).",
        AnthropicNotFoundException => $"Claude API không có model '{model}' (lỗi 404). Hãy kiểm tra lại tên model.",
        Anthropic.Models.AnthropicEnforcedSpendLimitReachedException =>
            "Tài khoản Claude API đã chạm hạn mức chi tiêu hằng tháng. Hãy nâng hạn mức hoặc chuyển agent sang Ollama.",
        AnthropicRateLimitException => "Đã vượt giới hạn tốc độ của Claude API (lỗi 429). Hãy chờ ít phút rồi thử lại.",
        AnthropicBadRequestException loi => $"Claude API từ chối yêu cầu (lỗi 400): {loi.ApiMessage ?? "yêu cầu không hợp lệ"}",
        AnthropicOverloadedException => "Dịch vụ Claude đang quá tải. Hãy thử lại sau ít phút.",
        Anthropic5xxException => "Dịch vụ Claude đang gặp lỗi phía máy chủ. Hãy thử lại sau ít phút.",
        AnthropicApiException loi => $"Claude API báo lỗi: {loi.ApiMessage ?? loi.GetType().Name}",
        AnthropicIOException or HttpRequestException or IOException =>
            "Không kết nối được tới Claude API. Hãy kiểm tra kết nối Internet.",
        OperationCanceledException => "Hết thời gian chờ Claude API phản hồi. Hãy thử lại sau.",
        AnthropicInvalidDataException or JsonException => "Phản hồi từ Claude API sai định dạng.",
        _ => $"Lỗi khi gọi Claude API ({ex.GetType().Name}).",
    };

    private static KetQuaKetNoiAIDTO ThatBai(string thongDiep) => new() { ThanhCong = false, ThongDiep = thongDiep };

    /// <summary>Các khối nội dung gốc (JSON) của một câu trả lời – chỉ ClaudeLlmClient đọc.</summary>
    private sealed record DuLieuGocClaude(IReadOnlyList<JsonElement> CacKhoi);
}
