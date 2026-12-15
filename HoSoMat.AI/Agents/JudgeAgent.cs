using HoSoMat.AI.Llm;
using HoSoMat.AI.Tools;
using HoSoMat.BLL.Abstractions;
using HoSoMat.DTO;

namespace HoSoMat.AI.Agents;

/// <summary>
/// Agent thẩm phán: đọc hồ sơ kết luận (doc_ho_so_ket_luan), chấm chất lượng lập luận 0–100 và lưu qua
/// luu_danh_gia. Kết quả lấy từ giá trị công cụ đã lưu – không tin con số mô hình tự viết trong văn bản.
/// Đúng/sai hung thủ và điểm tổng do BLL tính.
/// </summary>
public class JudgeAgent : AgentBase, IJudgeAgent
{
    private readonly IDieuTraService _dieuTra;
    private readonly PromptBuilder _promptBuilder;

    public JudgeAgent(AgentRunner runner, INhatKyAgentService nhatKy, IDieuTraService dieuTra, PromptBuilder promptBuilder)
        : base(runner, nhatKy)
    {
        _dieuTra = dieuTra ?? throw new ArgumentNullException(nameof(dieuTra));
        _promptBuilder = promptBuilder ?? throw new ArgumentNullException(nameof(promptBuilder));
    }

    public override string LoaiAgent => HoSoMat.DTO.LoaiAgent.ThamPhan;

    protected internal override IReadOnlyList<ITool> TaoTools(NguCanhCongCu nguCanh) => new ITool[]
    {
        new DocHoSoKetLuanTool(_dieuTra, nguCanh),
        new LuuDanhGiaTool(_dieuTra, nguCanh),
    };

    /// <summary>Đã lưu đánh giá thì coi là xong, kể cả khi mô hình không viết câu kết hoặc gọi công cụ quá nhiều.</summary>
    protected override bool DaCoKetQuaHopLe(IReadOnlyList<ITool> tools) =>
        tools.OfType<LuuDanhGiaTool>().Any(t => t.DaLuu);

    public async Task<DanhGiaDTO> ChamLapLuanAsync(int maTaiKhoan, int maLuotChoi, CancellationToken ct = default)
    {
        var nguCanh = new NguCanhCongCu(maTaiKhoan, maLuotChoi);
        var tinNhans = new List<LlmMessage>
        {
            LlmMessage.CuaNguoiDung(
                "Người chơi vừa nộp kết luận vụ án. Hãy đọc hồ sơ bằng doc_ho_so_ket_luan, chấm điểm lập luận " +
                "rồi lưu bằng luu_danh_gia."),
        };

        var lanChay = await ChayAgentAsync(maTaiKhoan, nguCanh, _promptBuilder.TaoPromptThamPhan(), tinNhans, null, null, ct);

        var luuDanhGia = lanChay.Tools.OfType<LuuDanhGiaTool>().FirstOrDefault();
        if (luuDanhGia?.DiemDaLuu is not int diem)
            throw new AgentException("Agent thẩm phán chưa lưu đánh giá (không gọi công cụ luu_danh_gia).");

        return new DanhGiaDTO
        {
            DiemLapLuan = diem,
            NhanXet = luuDanhGia.NhanXetDaLuu ?? "",
            LaDuPhong = false,
        };
    }
}
