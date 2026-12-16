using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using HoSoMat.DTO;

namespace HoSoMat.AI.Llm;

/// <summary>
/// Adapter cho Ollama – nhà cung cấp mặc định (mô hình mở chạy cục bộ hoặc trong mạng LAN, miễn phí).
/// Dùng API gốc <c>POST /api/chat</c> với <c>stream: true</c>: Ollama trả về NDJSON, mỗi dòng là một mẩu câu trả lời.
/// </summary>
public sealed class OllamaLlmClient : ILlmClient
{
    /// <summary>Giữ nguyên chữ tiếng Việt trong JSON gửi đi (không đổi thành \uXXXX).</summary>
    private static readonly JsonSerializerOptions TuyChonJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Thời gian chờ tối đa khi kiểm tra kết nối (HttpClient của Ollama không đặt timeout).</summary>
    private static readonly TimeSpan ThoiGianChoKiemTra = TimeSpan.FromSeconds(10);

    private readonly HttpClient _http;
    private readonly CauHinhKetNoiAI _cauHinh;

    public OllamaLlmClient(HttpClient http, CauHinhKetNoiAI cauHinh)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _cauHinh = cauHinh ?? throw new ArgumentNullException(nameof(cauHinh));
    }

    public string NhaCungCap => NhaCungCapAI.Ollama;

    private string DiaChiOllama => string.IsNullOrWhiteSpace(_cauHinh.OllamaUrl) ? MacDinhAI.OllamaUrl : _cauHinh.OllamaUrl.Trim();

    private string ThongDiepKhongKetNoi =>
        $"Không kết nối được tới Ollama tại {DiaChiOllama}. Hãy cài Ollama và chạy 'ollama serve'.";

    public async Task<LlmResponse> GuiAsync(LlmRequest yeuCau, Action<string>? khiCoChu = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(yeuCau);
        ct.ThrowIfCancellationRequested();

        string json = TaoYeuCau(yeuCau, _cauHinh).ToJsonString(TuyChonJson);
        using var thongDiep = new HttpRequestMessage(HttpMethod.Post, TaoDiaChi("api/chat"))
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };

        HttpResponseMessage phanHoi;
        try
        {
            // ResponseHeadersRead: đọc từng dòng ngay khi Ollama gửi tới, không chờ hết câu trả lời
            phanHoi = await _http.SendAsync(thongDiep, HttpCompletionOption.ResponseHeadersRead, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new LlmException(ThongDiepKhongKetNoi, ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            // Hủy không do ct → timeout của HttpClient
            throw new LlmException($"Hết thời gian chờ Ollama tại {DiaChiOllama} phản hồi.", ex);
        }

        using (phanHoi)
        {
            if (!phanHoi.IsSuccessStatusCode)
                throw await TaoLoiHttpAsync(phanHoi, yeuCau.Model.Trim(), ct);

            try
            {
                await using var luong = await phanHoi.Content.ReadAsStreamAsync(ct);
                return await DocLuongAsync(luong, khiCoChu, ct);
            }
            catch (Exception ex) when ((ex is IOException or HttpRequestException) && !ct.IsCancellationRequested)
            {
                throw new LlmException("Mất kết nối tới Ollama khi đang nhận câu trả lời.", ex);
            }
            catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
            {
                throw new LlmException($"Hết thời gian chờ Ollama tại {DiaChiOllama} phản hồi.", ex);
            }
        }
    }

    public async Task<KetQuaKetNoiAIDTO> KiemTraKetNoiAsync(string model, CancellationToken ct = default)
    {
        string tenModel = (model ?? "").Trim();
        using var hetGio = CancellationTokenSource.CreateLinkedTokenSource(ct);
        hetGio.CancelAfter(ThoiGianChoKiemTra);
        try
        {
            using var phanHoi = await _http.GetAsync(TaoDiaChi("api/tags"), hetGio.Token);
            if (!phanHoi.IsSuccessStatusCode)
                return ThatBai($"Máy chủ tại {DiaChiOllama} trả về lỗi HTTP {(int)phanHoi.StatusCode}. Hãy kiểm tra lại địa chỉ Ollama.");

            List<string> danhSach = DocDanhSachModel(await phanHoi.Content.ReadAsStringAsync(hetGio.Token));
            if (tenModel.Length == 0)
            {
                return new KetQuaKetNoiAIDTO
                {
                    ThanhCong = true,
                    ThongDiep = $"Đã kết nối tới Ollama tại {DiaChiOllama}. Máy đang có {danhSach.Count} model.",
                    DanhSachModel = danhSach,
                };
            }

            bool coModel = CoModel(danhSach, tenModel);
            return new KetQuaKetNoiAIDTO
            {
                ThanhCong = coModel,
                ThongDiep = coModel
                    ? $"Đã kết nối tới Ollama tại {DiaChiOllama}. Model '{tenModel}' đã sẵn sàng."
                    : $"Đã kết nối tới Ollama tại {DiaChiOllama} nhưng máy chưa có model '{tenModel}'. Chạy: ollama pull {tenModel}",
                DanhSachModel = danhSach,
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // người dùng chủ động hủy
        }
        catch (OperationCanceledException)
        {
            return ThatBai($"Hết thời gian chờ Ollama tại {DiaChiOllama} phản hồi. Hãy kiểm tra 'ollama serve' và địa chỉ máy chủ.");
        }
        catch (HttpRequestException)
        {
            return ThatBai(ThongDiepKhongKetNoi);
        }
        catch (LlmException ex)
        {
            return ThatBai(ex.Message);
        }
        catch (JsonException)
        {
            return ThatBai($"Máy chủ tại {DiaChiOllama} không trả về dữ liệu của Ollama. Hãy kiểm tra lại địa chỉ.");
        }
    }

    // ===================== Tạo yêu cầu (hàm thuần, kiểm thử được) =====================

    /// <summary>Chuyển yêu cầu trung lập thành JSON cho <c>POST /api/chat</c> của Ollama.</summary>
    internal static JsonObject TaoYeuCau(LlmRequest yeuCau, CauHinhKetNoiAI cauHinh)
    {
        var tinNhans = new JsonArray();
        if (!string.IsNullOrWhiteSpace(yeuCau.SystemPrompt))
            tinNhans.Add(new JsonObject { ["role"] = "system", ["content"] = yeuCau.SystemPrompt });

        foreach (var tin in yeuCau.Messages)
        {
            if (tin.VaiTro == VaiTroLlm.NguoiDung)
                ThemTinNguoiDung(tinNhans, tin);
            else
                tinNhans.Add(TaoTinMoHinh(tin));
        }

        // num_ctx chung (AI:OllamaNumCtx), không theo MaxTokens: num_ctx khác lúc nạp buộc Ollama nạp lại model và giữ
        // hàng đợi.
        var tuyChon = new JsonObject { ["num_predict"] = yeuCau.MaxTokens > 0 ? yeuCau.MaxTokens : 1024 };
        if (cauHinh.OllamaNumCtx > 0)
            tuyChon["num_ctx"] = cauHinh.OllamaNumCtx;
        var ketQua = new JsonObject
        {
            ["model"] = yeuCau.Model.Trim(),
            ["messages"] = tinNhans,
            ["stream"] = true,
            ["keep_alive"] = $"{cauHinh.OllamaKeepAlivePhut}m",
            ["options"] = tuyChon,
        };

        if (yeuCau.Tools.Count > 0)
        {
            var dsCongCu = new JsonArray();
            foreach (var congCu in yeuCau.Tools)
            {
                dsCongCu.Add(new JsonObject
                {
                    ["type"] = "function",
                    ["function"] = new JsonObject
                    {
                        ["name"] = congCu.Ten,
                        ["description"] = congCu.MoTa,
                        ["parameters"] = congCu.InputSchema.DeepClone(),
                    },
                });
            }
            ketQua["tools"] = dsCongCu;
        }

        // Structured output: Ollama nhận thẳng JSON Schema ở trường "format"
        if (yeuCau.JsonSchemaDauRa is not null)
            ketQua["format"] = yeuCau.JsonSchemaDauRa.DeepClone();

        // Model có chế độ suy nghĩ (qwen3, deepseek-r1): tắt để trả lời nhanh và không lẫn khối <think>
        if (CoCheDoSuyNghi(yeuCau.Model))
            ketQua["think"] = false;

        return ketQua;
    }

    private static void ThemTinNguoiDung(JsonArray tinNhans, LlmMessage tin)
    {
        // Ollama không có id cho lời gọi công cụ: mỗi kết quả là một tin role "tool" kèm tên công cụ
        foreach (var kq in tin.ToolResults)
        {
            tinNhans.Add(new JsonObject
            {
                ["role"] = "tool",
                ["content"] = kq.LaLoi ? "LỖI: " + kq.NoiDung : kq.NoiDung,
                ["tool_name"] = kq.TenTool,
            });
        }

        // Văn bản kèm theo (vd lời nhắc hết lượt gọi công cụ) đi sau các kết quả
        if (!string.IsNullOrWhiteSpace(tin.NoiDung) || tin.ToolResults.Count == 0)
            tinNhans.Add(new JsonObject { ["role"] = "user", ["content"] = tin.NoiDung ?? "" });
    }

    private static JsonObject TaoTinMoHinh(LlmMessage tin)
    {
        var ketQua = new JsonObject { ["role"] = "assistant", ["content"] = tin.NoiDung ?? "" };
        if (tin.ToolCalls.Count > 0)
        {
            var dsGoi = new JsonArray();
            foreach (var goi in tin.ToolCalls)
            {
                dsGoi.Add(new JsonObject
                {
                    ["function"] = new JsonObject
                    {
                        ["name"] = goi.Ten,
                        // Ollama yêu cầu arguments là object
                        ["arguments"] = goi.DauVao.ValueKind == JsonValueKind.Object
                            ? JsonNode.Parse(goi.DauVao.GetRawText())
                            : new JsonObject(),
                    },
                });
            }
            ketQua["tool_calls"] = dsGoi;
        }
        return ketQua;
    }

    /// <summary>qwen3* và deepseek-r1* là model có chế độ suy nghĩ – chỉ những model này mới gửi <c>think: false</c>.</summary>
    private static bool CoCheDoSuyNghi(string model)
    {
        string ten = model.Trim();
        return ten.StartsWith("qwen3", StringComparison.OrdinalIgnoreCase)
            || ten.StartsWith("deepseek-r1", StringComparison.OrdinalIgnoreCase);
    }

    // ===================== Đọc luồng NDJSON (hàm thuần, kiểm thử được) =====================

    /// <summary>
    /// Đọc từng dòng NDJSON của Ollama: cộng dồn <c>message.content</c> (đã lọc khối &lt;think&gt;) và báo từng đoạn mới
    /// qua <paramref name="khiCoChu"/>; bỏ qua <c>message.thinking</c>; gom <c>message.tool_calls</c>; dòng <c>done: true</c>
    /// cho biết lý do dừng và số token. Dòng <c>{"error": ...}</c> → LlmException.
    /// </summary>
    internal static async Task<LlmResponse> DocLuongAsync(Stream luong, Action<string>? khiCoChu, CancellationToken ct)
    {
        using var docGia = new StreamReader(luong, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true);
        var boLoc = new OllamaBoLocThink();
        var toolCalls = new List<LlmToolCall>();
        string? lyDoKetThuc = null;
        int? tokenVao = null, tokenRa = null;
        bool daXong = false;

        string? dong;
        while (!daXong && (dong = await docGia.ReadLineAsync(ct)) is not null)
        {
            if (string.IsNullOrWhiteSpace(dong))
                continue;

            using var taiLieu = PhanTichDong(dong);
            JsonElement goc = taiLieu.RootElement;
            if (goc.ValueKind != JsonValueKind.Object)
                throw new LlmException("Phản hồi từ Ollama sai định dạng (không phải đối tượng JSON).");

            if (goc.TryGetProperty("error", out var loi))
                throw new LlmException("Ollama báo lỗi: " + (loi.ValueKind == JsonValueKind.String ? loi.GetString() : loi.GetRawText()));

            if (goc.TryGetProperty("message", out var tin) && tin.ValueKind == JsonValueKind.Object)
            {
                if (tin.TryGetProperty("content", out var noiDung) && noiDung.ValueKind == JsonValueKind.String)
                {
                    string doanMoi = boLoc.Loc(noiDung.GetString() ?? "");
                    if (doanMoi.Length > 0)
                        khiCoChu?.Invoke(doanMoi);
                }

                // "thinking" (nếu có) bị bỏ qua: người chơi chỉ thấy câu trả lời
                if (tin.TryGetProperty("tool_calls", out var dsGoi) && dsGoi.ValueKind == JsonValueKind.Array)
                {
                    foreach (var goi in dsGoi.EnumerateArray().Where(g => g.ValueKind == JsonValueKind.Object))
                        toolCalls.Add(DocToolCall(goi, toolCalls.Count));
                }
            }

            if (goc.TryGetProperty("done", out var xong) && xong.ValueKind == JsonValueKind.True)
            {
                daXong = true;
                lyDoKetThuc = goc.TryGetProperty("done_reason", out var lyDo) && lyDo.ValueKind == JsonValueKind.String
                    ? lyDo.GetString()
                    : null;
                tokenVao = DocSoNguyen(goc, "prompt_eval_count");
                tokenRa = DocSoNguyen(goc, "eval_count");
            }
        }

        if (!daXong)
            throw new LlmException("Kết nối tới Ollama bị ngắt trước khi mô hình trả lời xong.");

        string doanCuoi = boLoc.KetThuc();
        if (doanCuoi.Length > 0)
            khiCoChu?.Invoke(doanCuoi);

        LyDoDung lyDoDung = toolCalls.Count > 0 ? LyDoDung.GoiTool
            : lyDoKetThuc == "length" ? LyDoDung.HetToken
            : LyDoDung.KetThuc;

        return new LlmResponse
        {
            NoiDung = boLoc.VanBan.Trim(),
            ToolCalls = toolCalls,
            LyDoDung = lyDoDung,
            TokenVao = tokenVao,
            TokenRa = tokenRa,
        };
    }

    private static JsonDocument PhanTichDong(string dong)
    {
        try
        {
            return JsonDocument.Parse(dong);
        }
        catch (JsonException ex)
        {
            throw new LlmException("Phản hồi từ Ollama sai định dạng (không phải JSON).", ex);
        }
    }

    /// <summary>Đọc một lời gọi công cụ: <c>{"function": {"name": ..., "arguments": {...}}}</c>; thiếu id thì tự sinh "call_{i}".</summary>
    private static LlmToolCall DocToolCall(JsonElement goi, int chiSo)
    {
        string? id = goi.TryGetProperty("id", out var idGoc) && idGoc.ValueKind == JsonValueKind.String ? idGoc.GetString() : null;
        string ten = "";
        JsonElement thamSo = TaoDoiTuongRong();

        if (goi.TryGetProperty("function", out var hamSo) && hamSo.ValueKind == JsonValueKind.Object)
        {
            if (hamSo.TryGetProperty("name", out var tenGoc) && tenGoc.ValueKind == JsonValueKind.String)
                ten = tenGoc.GetString() ?? "";
            if (hamSo.TryGetProperty("arguments", out var thamSoGoc))
                thamSo = DocThamSo(thamSoGoc);
        }

        return new LlmToolCall
        {
            Id = string.IsNullOrEmpty(id) ? $"call_{chiSo}" : id,
            Ten = ten,
            DauVao = thamSo,
        };
    }

    /// <summary>arguments thường là object; một số model trả về chuỗi JSON thì phân tích lại.</summary>
    private static JsonElement DocThamSo(JsonElement thamSo)
    {
        switch (thamSo.ValueKind)
        {
            case JsonValueKind.Object:
                return thamSo.Clone();
            case JsonValueKind.String:
                string chuoi = thamSo.GetString() ?? "";
                if (string.IsNullOrWhiteSpace(chuoi))
                    return TaoDoiTuongRong();
                try
                {
                    using var taiLieu = JsonDocument.Parse(chuoi);
                    return taiLieu.RootElement.Clone();
                }
                catch (JsonException)
                {
                    // Giữ nguyên chuỗi: công cụ sẽ báo lỗi tham số để mô hình tự sửa
                    return thamSo.Clone();
                }
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                return TaoDoiTuongRong();
            default:
                return thamSo.Clone();
        }
    }

    private static JsonElement TaoDoiTuongRong()
    {
        using var taiLieu = JsonDocument.Parse("{}");
        return taiLieu.RootElement.Clone();
    }

    private static int? DocSoNguyen(JsonElement goc, string ten) =>
        goc.TryGetProperty(ten, out var giaTri) && giaTri.ValueKind == JsonValueKind.Number && giaTri.TryGetInt32(out int so)
            ? so
            : null;

    // ===================== Tiện ích =====================

    /// <summary>Danh sách tên model trong phản hồi của <c>GET /api/tags</c>: <c>{"models": [{"name": "qwen3:8b"}, ...]}</c>.</summary>
    internal static List<string> DocDanhSachModel(string json)
    {
        var ketQua = new List<string>();
        using var taiLieu = JsonDocument.Parse(json);
        if (taiLieu.RootElement.ValueKind == JsonValueKind.Object
            && taiLieu.RootElement.TryGetProperty("models", out var dsModel)
            && dsModel.ValueKind == JsonValueKind.Array)
        {
            foreach (var m in dsModel.EnumerateArray())
            {
                if (m.ValueKind != JsonValueKind.Object)
                    continue;
                string? ten = null;
                if (m.TryGetProperty("name", out var tenGoc) && tenGoc.ValueKind == JsonValueKind.String)
                    ten = tenGoc.GetString();
                else if (m.TryGetProperty("model", out var modelGoc) && modelGoc.ValueKind == JsonValueKind.String)
                    ten = modelGoc.GetString();
                if (!string.IsNullOrWhiteSpace(ten))
                    ketQua.Add(ten);
            }
        }
        return ketQua;
    }

    /// <summary>So khớp tên model, coi "llama3.2" và "llama3.2:latest" là một.</summary>
    internal static bool CoModel(IEnumerable<string> danhSach, string model)
    {
        static string ChuanHoa(string ten)
        {
            ten = ten.Trim();
            return ten.Contains(':') ? ten : ten + ":latest";
        }

        string canTim = ChuanHoa(model);
        return danhSach.Any(ten => string.Equals(ChuanHoa(ten), canTim, StringComparison.OrdinalIgnoreCase));
    }

    private Uri TaoDiaChi(string duongDan)
    {
        string goc = DiaChiOllama;
        if (!Uri.TryCreate(goc.TrimEnd('/') + "/", UriKind.Absolute, out var uriGoc)
            || (uriGoc.Scheme != Uri.UriSchemeHttp && uriGoc.Scheme != Uri.UriSchemeHttps))
        {
            throw new LlmException($"Địa chỉ Ollama không hợp lệ: '{goc}'. Ví dụ đúng: {MacDinhAI.OllamaUrl}");
        }
        return new Uri(uriGoc, duongDan);
    }

    /// <summary>Chuyển phản hồi HTTP lỗi thành LlmException có thông điệp dễ hiểu.</summary>
    private static async Task<LlmException> TaoLoiHttpAsync(HttpResponseMessage phanHoi, string model, CancellationToken ct)
    {
        string chiTiet = await DocThongDiepLoiAsync(phanHoi, ct);

        // Ollama trả 404 {"error":"model \"x\" not found, try pulling it first"} khi máy chưa tải model
        bool thieuModel = chiTiet.Contains("model", StringComparison.OrdinalIgnoreCase)
            && (phanHoi.StatusCode == HttpStatusCode.NotFound || chiTiet.Contains("not found", StringComparison.OrdinalIgnoreCase));
        if (thieuModel)
            return new LlmException($"Máy chưa có model '{model}'. Chạy: ollama pull {model}");

        if (chiTiet.Contains("does not support tools", StringComparison.OrdinalIgnoreCase))
            return new LlmException($"Model '{model}' không hỗ trợ gọi công cụ (tools). Hãy chọn model khác, ví dụ {MacDinhAI.ModelOllama}.");

        return new LlmException($"Ollama báo lỗi (HTTP {(int)phanHoi.StatusCode}): {chiTiet}");
    }

    private static async Task<string> DocThongDiepLoiAsync(HttpResponseMessage phanHoi, CancellationToken ct)
    {
        string noiDung;
        try
        {
            noiDung = await phanHoi.Content.ReadAsStringAsync(ct);
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException)
        {
            noiDung = "";
        }

        try
        {
            using var taiLieu = JsonDocument.Parse(noiDung);
            if (taiLieu.RootElement.ValueKind == JsonValueKind.Object
                && taiLieu.RootElement.TryGetProperty("error", out var loi)
                && loi.ValueKind == JsonValueKind.String)
            {
                return loi.GetString() ?? "";
            }
        }
        catch (JsonException)
        {
            // Không phải JSON: dùng nguyên văn bản bên dưới
        }

        noiDung = noiDung.Trim();
        if (noiDung.Length == 0)
            return phanHoi.ReasonPhrase ?? "";
        return noiDung.Length > 300 ? noiDung[..300] + "…" : noiDung;
    }

    private static KetQuaKetNoiAIDTO ThatBai(string thongDiep) => new() { ThanhCong = false, ThongDiep = thongDiep };
}
