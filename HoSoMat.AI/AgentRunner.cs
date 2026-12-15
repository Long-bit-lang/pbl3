using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using HoSoMat.AI.Agents;
using HoSoMat.AI.Llm;
using HoSoMat.AI.Tools;
using HoSoMat.BLL.Abstractions;
using HoSoMat.BLL.Exceptions;
using HoSoMat.DTO;

namespace HoSoMat.AI;

/// <summary>Yêu cầu chạy một agent (đã có system prompt, lịch sử và cấu hình model).</summary>
public class AgentRequest
{
    /// <summary>NPC | TroLy | ThamPhan | BienKich (hằng số trong HoSoMat.DTO.LoaiAgent).</summary>
    public string LoaiAgent { get; set; } = "";
    public int MaTaiKhoan { get; set; }
    /// <summary>null với agent không gắn với lượt chơi (biên kịch).</summary>
    public int? MaLuotChoi { get; set; }
    public CauHinhAIDTO CauHinh { get; set; } = new();
    public string SystemPrompt { get; set; } = "";
    /// <summary>Lịch sử hội thoại, tin đầu tiên và tin cuối cùng là của người dùng.</summary>
    public List<LlmMessage> TinNhans { get; set; } = new();
    /// <summary>Khác null: buộc câu trả lời cuối là JSON theo schema này (structured output).</summary>
    public JsonObject? JsonSchemaDauRa { get; set; }
    /// <summary>
    /// Lượt cuối rỗng thì dùng phần chữ viết kèm lời gọi công cụ ở các lượt trước làm câu trả lời. Tắt cho agent
    /// mà chữ kèm công cụ chỉ là lời dẫn (vd trợ lý "Để tôi xem sổ tay").
    /// </summary>
    public bool DungLoiThoaiKemCongCu { get; set; } = true;
}

/// <summary>Kết quả một lần chạy agent.</summary>
public class AgentResult
{
    /// <summary>Văn bản trả lời của mô hình (đã cắt khoảng trắng hai đầu); xem DungLoiThoaiKemCongCu.</summary>
    public string NoiDung { get; set; } = "";
    public int SoLuotGoiMoHinh { get; set; }
    public int SoLuotGoiTool { get; set; }
    public int TongTokenVao { get; set; }
    public int TongTokenRa { get; set; }
}

/// <summary>
/// Vòng lặp agent dùng chung cho mọi agent: gửi yêu cầu tới mô hình; nếu mô hình yêu cầu dùng công cụ thì
/// thực thi công cụ (qua ToolRegistry), ghi AgentLog và gửi kết quả trở lại; dừng khi mô hình trả lời bằng văn bản
/// hoặc vượt quá <see cref="LuatChoi.SoVongAgentToiDa"/> vòng gọi công cụ.
/// Không phụ thuộc nhà cung cấp: mọi thứ đi qua ILlmClient (Ollama hoặc Claude) nên có thể kiểm thử bằng client giả.
/// </summary>
public class AgentRunner
{
    /// <summary>Lời nhắc gửi kèm kết quả công cụ trước lượt gọi mô hình cuối cùng.</summary>
    public const string NhacHetLuotGoiCongCu = "Bạn đã dùng hết lượt gọi công cụ, hãy trả lời ngay.";

    private static readonly JsonSerializerOptions TuyChonLog = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // nhật ký đọc được tiếng Việt
    };

    private readonly ILlmClientFactory _llmFactory;
    private readonly INhatKyAgentService _nhatKy;

    public AgentRunner(ILlmClientFactory llmFactory, INhatKyAgentService nhatKy)
    {
        _llmFactory = llmFactory ?? throw new ArgumentNullException(nameof(llmFactory));
        _nhatKy = nhatKy ?? throw new ArgumentNullException(nameof(nhatKy));
    }

    /// <summary>
    /// Chạy vòng lặp agent. Tối đa 6 vòng gọi công cụ (≤ 7 lượt gọi mô hình).
    /// </summary>
    /// <param name="tools">Công cụ của lần chạy này (tạo mới mỗi lần, gắn với ngữ cảnh lượt chơi); rỗng nếu không dùng.</param>
    /// <param name="tienTrinh">Nhận toàn bộ văn bản hiện có của lượt gọi mô hình đang chạy ("" = xóa) – hiệu ứng gõ chữ.</param>
    /// <exception cref="LlmException">Lỗi kết nối/mô hình, hoặc mô hình từ chối trả lời.</exception>
    /// <exception cref="AgentException">Câu trả lời rỗng hoặc vượt quá số vòng gọi công cụ.</exception>
    /// <exception cref="OperationCanceledException">Bị hủy hoặc quá thời gian chờ (đã ghi nhật ký lỗi).</exception>
    public virtual async Task<AgentResult> ChayAsync(AgentRequest yeuCau, IReadOnlyList<ITool> tools,
        IProgress<string>? tienTrinh, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(yeuCau);
        if (yeuCau.CauHinh is null) throw new ArgumentException("Thiếu cấu hình AI.", nameof(yeuCau));

        var tinNhans = new List<LlmMessage>(yeuCau.TinNhans ?? new List<LlmMessage>());
        if (tinNhans.Count == 0) throw new AgentException("Không có tin nhắn nào để gửi cho mô hình.");

        var client = _llmFactory.Tao(yeuCau.CauHinh.NhaCungCap);
        var registry = new ToolRegistry(tools ?? Array.Empty<ITool>());
        var ketQua = new AgentResult();
        var soVongToiDa = LuatChoi.SoVongAgentToiDa;
        var dongHoTong = Stopwatch.StartNew();
        // Chữ (đã lọc phần suy nghĩ) của các lượt có gọi công cụ: nhiều mô hình nói luôn rồi trả lượt cuối rỗng.
        var loiThoaiKemCongCu = new List<string>();

        try
        {
            for (var vong = 0; ; vong++)
            {
                ct.ThrowIfCancellationRequested();

                var phanHoi = await GoiMoHinhAsync(client, yeuCau, registry, tinNhans, tienTrinh,
                    laLuotCuoi: vong >= soVongToiDa, coLoiThoaiTruoc: loiThoaiKemCongCu.Count > 0, ct);
                ketQua.SoLuotGoiMoHinh++;
                ketQua.TongTokenVao += phanHoi.TokenVao ?? 0;
                ketQua.TongTokenRa += phanHoi.TokenRa ?? 0;

                if (phanHoi.LyDoDung == LyDoDung.TuChoi)
                    throw new LlmException("Mô hình từ chối trả lời yêu cầu này.");

                // Không yêu cầu công cụ: đây là câu trả lời cuối cùng
                if (phanHoi.ToolCalls.Count == 0)
                {
                    var noiDung = (phanHoi.NoiDung ?? "").Trim();
                    // Chỉ lấy lại từ NoiDung của các lượt trước, không bao giờ từ chữ đã stream.
                    if (loiThoaiKemCongCu.Count > 0 && AgentBase.BoKhoiSuyNghi(noiDung).Length == 0)
                        noiDung = string.Join("\n", loiThoaiKemCongCu);
                    if (noiDung.Length == 0)
                    {
                        throw new AgentException(phanHoi.LyDoDung == LyDoDung.HetToken
                            ? "Mô hình dùng hết giới hạn token mà chưa trả lời. Hãy tăng MaxTokens trong Cấu hình AI."
                            : "Mô hình trả về câu trả lời rỗng.");
                    }
                    ketQua.NoiDung = noiDung;
                    return ketQua;
                }

                // Lượt cuối (đã nhắc) mà mô hình vẫn đòi gọi công cụ
                if (vong >= soVongToiDa)
                    throw new AgentException($"Vượt quá {soVongToiDa} vòng gọi công cụ.");

                if (yeuCau.DungLoiThoaiKemCongCu)
                {
                    var loiThoai = AgentBase.BoKhoiSuyNghi(phanHoi.NoiDung);
                    if (loiThoai.Length > 0 && !loiThoaiKemCongCu.Contains(loiThoai))
                        loiThoaiKemCongCu.Add(loiThoai);
                }

                // Ghi lại lượt của mô hình (kèm dữ liệu gốc để client gửi lại nguyên vẹn), rồi thực thi từng công cụ
                tinNhans.Add(new LlmMessage
                {
                    VaiTro = VaiTroLlm.MoHinh,
                    NoiDung = string.IsNullOrEmpty(phanHoi.NoiDung) ? null : phanHoi.NoiDung,
                    ToolCalls = phanHoi.ToolCalls,
                    DuLieuGoc = phanHoi.DuLieuGoc,
                });

                var ketQuaCongCu = new List<LlmToolResult>();
                foreach (var loiGoi in phanHoi.ToolCalls)
                {
                    ketQuaCongCu.Add(await ThucThiCongCuAsync(registry, loiGoi, yeuCau, ct));
                    ketQua.SoLuotGoiTool++;
                }

                // MỘT tin người dùng chứa mọi kết quả công cụ; trước lượt cuối thì nhắc mô hình trả lời ngay
                tinNhans.Add(new LlmMessage
                {
                    VaiTro = VaiTroLlm.NguoiDung,
                    ToolResults = ketQuaCongCu,
                    NoiDung = vong + 1 >= soVongToiDa ? NhacHetLuotGoiCongCu : null,
                });
            }
        }
        catch (OperationCanceledException)
        {
            // Hủy hoặc quá thời gian chờ: vẫn ghi nhật ký (token đã hủy nên dùng CancellationToken.None bên trong)
            await GhiNhatKyAsync(yeuCau, null, TomTatTinCuoi(tinNhans),
                "Lượt chạy agent bị hủy hoặc quá thời gian chờ.", null, null, dongHoTong, coLoi: true);
            throw;
        }
    }

    /// <summary>
    /// Gọi mô hình một lượt, phát văn bản dần cho giao diện và ghi MỘT dòng AgentLog (TenTool = null; thủ tục
    /// sp_KiemTraHanMucAI đếm các dòng này để tính hạn mức). CoLoi = true nếu mô hình từ chối, trả lời rỗng (mà
    /// không có lời thoại ở lượt trước để dùng), hoặc vẫn đòi gọi công cụ ở lượt cuối.
    /// </summary>
    private async Task<LlmResponse> GoiMoHinhAsync(ILlmClient client, AgentRequest yeuCau, ToolRegistry registry,
        List<LlmMessage> tinNhans, IProgress<string>? tienTrinh, bool laLuotCuoi, bool coLoiThoaiTruoc,
        CancellationToken ct)
    {
        var request = new LlmRequest
        {
            Model = yeuCau.CauHinh.Model,
            SystemPrompt = yeuCau.SystemPrompt ?? "",
            Messages = tinNhans.ToArray(),          // ảnh chụp lịch sử tại thời điểm gọi
            Tools = registry.LayDinhNghia(),        // bản sao schema mới cho mỗi lượt
            MaxTokens = yeuCau.CauHinh.MaxTokens,
            JsonSchemaDauRa = yeuCau.JsonSchemaDauRa?.DeepClone().AsObject(),
            LoaiAgent = yeuCau.LoaiAgent,
        };

        // Xóa chữ của lượt trước trên giao diện rồi hiện dần toàn bộ văn bản nhận được
        tienTrinh?.Report("");
        var daNhan = new StringBuilder();
        void KhiCoChu(string doan)
        {
            if (string.IsNullOrEmpty(doan)) return;
            daNhan.Append(doan);
            tienTrinh?.Report(daNhan.ToString());
        }

        var dauVaoLog = TomTatTinCuoi(tinNhans);
        var dongHo = Stopwatch.StartNew();
        LlmResponse? phanHoi;
        try
        {
            phanHoi = await client.GuiAsync(request, KhiCoChu, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await GhiNhatKyAsync(yeuCau, null, dauVaoLog, $"Lỗi khi gọi mô hình: {ex.Message}", null, null, dongHo, coLoi: true);
            throw;
        }
        dongHo.Stop();

        if (phanHoi is null)
        {
            await GhiNhatKyAsync(yeuCau, null, dauVaoLog, "Mô hình không trả về phản hồi.", null, null, dongHo, coLoi: true);
            throw new LlmException("Mô hình không trả về phản hồi.");
        }

        // Câu trả lời chỉ lấy từ phanHoi.NoiDung: chữ đã phát qua khiCoChu có thể là phần suy nghĩ mà client
        // đã loại bỏ sau đó (thẻ </think> không có thẻ mở), không được dùng lại.
        var ketQuaLog = MoTaPhanHoi(phanHoi);
        var coLoi = phanHoi.LyDoDung == LyDoDung.TuChoi;
        if (phanHoi.ToolCalls.Count == 0 && string.IsNullOrWhiteSpace(phanHoi.NoiDung))
        {
            if (coLoiThoaiTruoc && !coLoi)
                ketQuaLog = "(Câu trả lời rỗng – dùng lời thoại ở lượt gọi công cụ trước.)";
            else
            {
                ketQuaLog = "[Lỗi] Mô hình trả về câu trả lời rỗng.";
                coLoi = true;
            }
        }
        else if (laLuotCuoi && phanHoi.ToolCalls.Count > 0)
        {
            ketQuaLog += $"\n[Lỗi] Vượt quá {LuatChoi.SoVongAgentToiDa} vòng gọi công cụ.";
            coLoi = true;
        }

        await GhiNhatKyAsync(yeuCau, null, dauVaoLog, ketQuaLog, phanHoi.TokenVao, phanHoi.TokenRa, dongHo, coLoi);
        return phanHoi;
    }

    /// <summary>
    /// Thực thi một lời gọi công cụ. Công cụ không tồn tại, tham số sai (ToolInputException) hay vi phạm luật
    /// (NghiepVuException) → kết quả có cờ lỗi gửi lại cho mô hình tự sửa. Lỗi hệ thống khác → ghi nhật ký rồi ném tiếp.
    /// </summary>
    private async Task<LlmToolResult> ThucThiCongCuAsync(ToolRegistry registry, LlmToolCall loiGoi, AgentRequest yeuCau,
        CancellationToken ct)
    {
        var dauVaoLog = ChuoiThamSo(loiGoi.DauVao);
        var tenTool = CatNgan(loiGoi.Ten ?? "", 50); // cột TenTool là VARCHAR(50)
        var dongHo = Stopwatch.StartNew();
        string noiDung;
        bool laLoi;

        var tool = registry.Tim(loiGoi.Ten ?? "");
        if (tool is null)
        {
            noiDung = registry.SoLuong == 0
                ? $"Không có công cụ '{loiGoi.Ten}'. Hãy trả lời trực tiếp, không gọi công cụ."
                : $"Không có công cụ '{loiGoi.Ten}'. Chỉ dùng: {string.Join(", ", registry.DanhSachTen)}.";
            laLoi = true;
        }
        else
        {
            try
            {
                noiDung = await tool.ThucThiAsync(loiGoi.DauVao, ct);
                laLoi = false;
            }
            catch (ToolInputException ex)
            {
                noiDung = ex.Message;
                laLoi = true;
            }
            catch (NghiepVuException ex)
            {
                noiDung = ex.Message;
                laLoi = true;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await GhiNhatKyAsync(yeuCau, tenTool, dauVaoLog, $"Lỗi hệ thống khi chạy công cụ: {ex.Message}", null, null,
                    dongHo, coLoi: true);
                throw;
            }
        }
        dongHo.Stop();

        await GhiNhatKyAsync(yeuCau, tenTool, dauVaoLog, noiDung, null, null, dongHo, coLoi: laLoi);
        return new LlmToolResult
        {
            ToolCallId = loiGoi.Id,
            TenTool = loiGoi.Ten ?? "",
            NoiDung = noiDung,
            LaLoi = laLoi,
        };
    }

    /// <summary>Ghi một dòng AgentLog; không bao giờ làm hỏng lượt chơi vì lỗi ghi nhật ký.</summary>
    private async Task GhiNhatKyAsync(AgentRequest yeuCau, string? tenTool, string? dauVao, string? ketQua,
        int? tokenVao, int? tokenRa, Stopwatch dongHo, bool coLoi)
    {
        try
        {
            await _nhatKy.GhiAsync(new GhiNhatKyDTO
            {
                LoaiAgent = yeuCau.LoaiAgent,
                MaTaiKhoan = yeuCau.MaTaiKhoan,
                MaLuotChoi = yeuCau.MaLuotChoi,
                Model = yeuCau.CauHinh.Model,
                TenTool = tenTool,
                DauVao = dauVao,
                KetQua = ketQua,
                TokenVao = tokenVao,
                TokenRa = tokenRa,
                ThoiGianMs = (int)Math.Min(int.MaxValue, dongHo.ElapsedMilliseconds),
                CoLoi = coLoi,
            }, CancellationToken.None);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[AgentRunner] Không ghi được AgentLog: {ex.Message}");
        }
    }

    /// <summary>Tóm tắt tin nhắn cuối (câu hỏi, hoặc kết quả công cụ) để ghi vào cột DauVao.</summary>
    private static string TomTatTinCuoi(IReadOnlyList<LlmMessage> tinNhans)
    {
        if (tinNhans.Count == 0) return "";
        var tin = tinNhans[^1];
        var sb = new StringBuilder();
        foreach (var kq in tin.ToolResults ?? Array.Empty<LlmToolResult>())
            sb.AppendLine($"[{kq.TenTool}{(kq.LaLoi ? " – lỗi" : "")}] {kq.NoiDung}");
        if (!string.IsNullOrWhiteSpace(tin.NoiDung)) sb.Append(tin.NoiDung);
        return sb.ToString().Trim();
    }

    /// <summary>Nội dung ghi vào cột KetQua cho lượt gọi mô hình: văn bản, hoặc JSON các lời gọi công cụ.</summary>
    private static string MoTaPhanHoi(LlmResponse phanHoi)
    {
        var vanBan = (phanHoi.NoiDung ?? "").Trim();
        if (phanHoi.LyDoDung == LyDoDung.TuChoi)
            return $"[Mô hình từ chối] {vanBan}".Trim();
        if (phanHoi.ToolCalls.Count == 0)
            return phanHoi.LyDoDung == LyDoDung.HetToken ? $"{vanBan} …(bị cắt do hết giới hạn token)" : vanBan;

        var danhSach = new JsonArray();
        foreach (var loiGoi in phanHoi.ToolCalls)
        {
            danhSach.Add(new JsonObject
            {
                ["ten"] = loiGoi.Ten,
                ["dau_vao"] = DocThamSoLog(loiGoi.DauVao),
            });
        }
        var json = danhSach.ToJsonString(TuyChonLog);
        return vanBan.Length == 0 ? json : $"{vanBan}\n{json}";
    }

    private static JsonNode? DocThamSoLog(JsonElement dauVao)
    {
        try
        {
            return JsonNode.Parse(ChuoiThamSo(dauVao));
        }
        catch (JsonException)
        {
            return JsonValue.Create(ChuoiThamSo(dauVao));
        }
    }

    private static string ChuoiThamSo(JsonElement dauVao) =>
        dauVao.ValueKind == JsonValueKind.Undefined ? "{}" : dauVao.GetRawText();

    private static string CatNgan(string s, int toiDa) => s.Length <= toiDa ? s : s[..toiDa];
}
