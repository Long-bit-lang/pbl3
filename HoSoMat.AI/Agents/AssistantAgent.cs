using HoSoMat.AI.Llm;
using HoSoMat.AI.Tools;
using HoSoMat.BLL.Abstractions;
using HoSoMat.DTO;

namespace HoSoMat.AI.Agents;

/// <summary>
/// Agent trợ lý thám tử: xem sổ tay và số lượng/loại manh mối còn thiếu rồi đưa gợi ý mức độ tăng dần (cấp 1–3),
/// không nói thẳng đáp án (công cụ cũng không cho biết hung thủ hay nội dung manh mối còn thiếu).
/// </summary>
public class AssistantAgent : AgentBase, IAssistantAgent
{
    private readonly IDieuTraService _dieuTra;
    private readonly PromptBuilder _promptBuilder;

    public AssistantAgent(AgentRunner runner, INhatKyAgentService nhatKy, IDieuTraService dieuTra,
        PromptBuilder promptBuilder)
        : base(runner, nhatKy)
    {
        _dieuTra = dieuTra ?? throw new ArgumentNullException(nameof(dieuTra));
        _promptBuilder = promptBuilder ?? throw new ArgumentNullException(nameof(promptBuilder));
    }

    public override string LoaiAgent => HoSoMat.DTO.LoaiAgent.TroLy;

    /// <summary>Chữ viết kèm công cụ xem sổ tay chỉ là lời dẫn, không phải gợi ý.</summary>
    protected override bool DungLoiThoaiKemCongCu => false;

    protected internal override IReadOnlyList<ITool> TaoTools(NguCanhCongCu nguCanh) => new ITool[]
    {
        new XemSoTayTool(_dieuTra, nguCanh),
        new XemManhMoiConThieuTool(_dieuTra, nguCanh),
    };

    public async Task<string> GoiYAsync(int maTaiKhoan, int maLuotChoi, int capDo, CancellationToken ct = default)
    {
        capDo = Math.Clamp(capDo, 1, LuatChoi.SoGoiYToiDa);
        var nguCanh = new NguCanhCongCu(maTaiKhoan, maLuotChoi);

        var hoSo = await _dieuTra.LayHoSoTroLyAsync(nguCanh, ct);
        var systemPrompt = _promptBuilder.TaoPromptTroLy(hoSo, capDo);
        var tinNhans = new List<LlmMessage>
        {
            LlmMessage.CuaNguoiDung(
                $"Thám tử xin gợi ý cấp {capDo}/{LuatChoi.SoGoiYToiDa}. Hãy xem sổ tay và các manh mối còn thiếu " +
                "rồi đưa một gợi ý ngắn."),
        };

        var lanChay = await ChayAgentAsync(maTaiKhoan, nguCanh, systemPrompt, tinNhans, null, null, ct);

        var goiY = BoNgoacKepBaoNgoai(BoKhoiSuyNghi(lanChay.KetQua.NoiDung));
        if (goiY.Length == 0)
            throw new AgentException("Trợ lý chưa đưa ra được gợi ý.");
        return goiY;
    }
}
