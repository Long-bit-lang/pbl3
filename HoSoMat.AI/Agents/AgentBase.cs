using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using HoSoMat.AI.Llm;
using HoSoMat.AI.Tools;
using HoSoMat.BLL.Abstractions;
using HoSoMat.DTO;

namespace HoSoMat.AI.Agents;

/// <summary>
/// Lớp cơ sở của các agent (mẫu Template Method). Quy trình chung nằm ở <see cref="ChayAgentAsync"/>:
/// đọc cấu hình → kiểm tra AI có bật → tạo công cụ (<see cref="TaoTools"/>) → chạy vòng lặp agent với thời gian chờ.
/// Agent con chỉ định nghĩa: loại agent, prompt + tin nhắn, danh sách công cụ và cách chuyển kết quả thành DTO.
/// </summary>
public abstract class AgentBase
{
    private static readonly Regex KhoiAn = new(@"<(think|tool_call)>[\s\S]*?</\1>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex TheMoChuaDong = new(@"<(think|tool_call)>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    protected AgentBase(AgentRunner runner, INhatKyAgentService nhatKy)
    {
        Runner = runner ?? throw new ArgumentNullException(nameof(runner));
        NhatKy = nhatKy ?? throw new ArgumentNullException(nameof(nhatKy));
    }

    protected AgentRunner Runner { get; }
    protected INhatKyAgentService NhatKy { get; }

    /// <summary>Loại agent (khớp CauHinhAI.LoaiAgent): quyết định model, hạn mức và nhật ký.</summary>
    public abstract string LoaiAgent { get; }

    /// <summary>Bước tùy biến: công cụ của MỘT lần chạy, tạo mới mỗi lần và gắn với ngữ cảnh. Mặc định: không có.</summary>
    protected internal virtual IReadOnlyList<ITool> TaoTools(NguCanhCongCu nguCanh) => Array.Empty<ITool>();

    /// <summary>
    /// Bước tùy biến: cho phép coi lần chạy là thành công dù vòng lặp kết thúc bằng AgentException, LlmException
    /// hoặc quá thời gian chờ (vd thẩm phán đã lưu đánh giá nhưng không viết được câu kết). Mặc định: không.
    /// </summary>
    protected virtual bool DaCoKetQuaHopLe(IReadOnlyList<ITool> tools) => false;

    /// <summary>Xem <see cref="AgentRequest.DungLoiThoaiKemCongCu"/>. Mặc định: dùng.</summary>
    protected virtual bool DungLoiThoaiKemCongCu => true;

    /// <summary>Kết quả một lần chạy: câu trả lời của mô hình và các công cụ đã dùng (để đọc giá trị công cụ đã lưu).</summary>
    protected sealed record LanChayAgent(AgentResult KetQua, IReadOnlyList<ITool> Tools);

    /// <summary>
    /// Quy trình chung cho mọi agent: (1) đọc cấu hình qua INhatKyAgentService; (2) AI tắt → AgentException;
    /// (3) tạo công cụ nếu có ngữ cảnh; (4) chạy AgentRunner với thời gian chờ ThoiGianChoGiay;
    /// (5) quá thời gian → AgentException (khác với người gọi chủ động hủy – khi đó ném lại OperationCanceledException).
    /// </summary>
    /// <param name="nguCanh">Ngữ cảnh cho công cụ; null nếu agent không dùng công cụ (biên kịch).</param>
    protected async Task<LanChayAgent> ChayAgentAsync(int maTaiKhoan, NguCanhCongCu? nguCanh, string systemPrompt,
        List<LlmMessage> tinNhans, JsonObject? jsonSchemaDauRa, IProgress<string>? tienTrinh, CancellationToken ct)
    {
        var cauHinh = await NhatKy.LayCauHinhAsync(LoaiAgent, ct) ?? new CauHinhAIDTO { LoaiAgent = LoaiAgent };
        if (!cauHinh.BatAI)
            throw new AgentException($"AI đang tắt cho agent {LoaiAgent} (xem màn hình Cấu hình AI).");

        var tools = nguCanh is null ? Array.Empty<ITool>() : TaoTools(nguCanh);
        var yeuCau = new AgentRequest
        {
            LoaiAgent = LoaiAgent,
            MaTaiKhoan = maTaiKhoan,
            MaLuotChoi = nguCanh?.MaLuotChoi,
            CauHinh = cauHinh,
            SystemPrompt = systemPrompt,
            TinNhans = tinNhans,
            JsonSchemaDauRa = jsonSchemaDauRa,
            DungLoiThoaiKemCongCu = DungLoiThoaiKemCongCu,
        };

        var soGiay = cauHinh.ThoiGianChoGiay > 0 ? cauHinh.ThoiGianChoGiay : 60;
        using var hetGio = CancellationTokenSource.CreateLinkedTokenSource(ct);
        hetGio.CancelAfter(TimeSpan.FromSeconds(soGiay));
        try
        {
            var ketQua = await Runner.ChayAsync(yeuCau, tools, tienTrinh, hetGio.Token);
            return new LanChayAgent(ketQua, tools);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            // Quá giờ nhưng công cụ đã lưu kết quả hợp lệ (vd thẩm phán đã gọi luu_danh_gia) thì vẫn dùng kết quả đó
            if (DaCoKetQuaHopLe(tools)) return new LanChayAgent(new AgentResult(), tools);
            throw new AgentException($"Mô hình không trả lời kịp trong {soGiay} giây (thời gian chờ của agent {LoaiAgent}).", ex);
        }
        catch (Exception ex) when ((ex is AgentException or LlmException) && DaCoKetQuaHopLe(tools))
        {
            return new LanChayAgent(new AgentResult(), tools);
        }
    }

    // ------------------------------------------------------------------ làm sạch văn bản của mô hình

    /// <summary>
    /// Bỏ khối suy nghĩ &lt;think&gt;…&lt;/think&gt; và khối &lt;tool_call&gt;…&lt;/tool_call&gt; lọt vào văn bản
    /// (mô hình mở như qwen3), kể cả khi thẻ mở chưa đóng hoặc chỉ còn thẻ đóng.
    /// </summary>
    protected internal static string BoKhoiSuyNghi(string? vanBan)
    {
        if (string.IsNullOrEmpty(vanBan)) return "";
        var s = KhoiAn.Replace(vanBan, "");
        var theMo = TheMoChuaDong.Match(s);
        if (theMo.Success) s = s[..theMo.Index];                     // thẻ mở chưa đóng: bỏ từ đó tới hết
        var theDong = s.LastIndexOf("</think>", StringComparison.OrdinalIgnoreCase);
        if (theDong >= 0) s = s[(theDong + "</think>".Length)..];   // chỉ còn thẻ đóng: bỏ phần suy nghĩ phía trước
        return s.Trim();
    }

    /// <summary>Bỏ cặp ngoặc kép bao ngoài cả câu trả lời (chỉ khi bên trong không còn ngoặc kép nào khác).</summary>
    protected static string BoNgoacKepBaoNgoai(string vanBan)
    {
        var s = vanBan.Trim();
        foreach (var (mo, dong) in new[] { ('"', '"'), ('“', '”'), ('«', '»'), ('„', '“') })
        {
            if (s.Length < 2 || s[0] != mo || s[^1] != dong) continue;
            var benTrong = s[1..^1];
            if (benTrong.IndexOf(mo) < 0 && benTrong.IndexOf(dong) < 0) return benTrong.Trim();
        }
        return s;
    }
}
