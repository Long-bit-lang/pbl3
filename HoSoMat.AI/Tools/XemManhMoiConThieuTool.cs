using System.Text.Json;
using System.Text.Json.Nodes;
using HoSoMat.BLL.Abstractions;

namespace HoSoMat.AI.Tools;

/// <summary>
/// xem_manh_moi_con_thieu (agent trợ lý): chỉ SỐ LƯỢNG và LOẠI manh mối bắt buộc còn thiếu – không có nội dung,
/// nên trợ lý không thể vô tình nói ra đáp án.
/// </summary>
public sealed class XemManhMoiConThieuTool : ToolBase
{
    public const string TenCongCu = "xem_manh_moi_con_thieu";

    private readonly IDieuTraService _dieuTra;
    private readonly NguCanhCongCu _nguCanh;

    public XemManhMoiConThieuTool(IDieuTraService dieuTra, NguCanhCongCu nguCanh)
    {
        _dieuTra = dieuTra ?? throw new ArgumentNullException(nameof(dieuTra));
        _nguCanh = nguCanh ?? throw new ArgumentNullException(nameof(nguCanh));
    }

    public override string Ten => TenCongCu;

    public override string MoTa =>
        "Xem số lượng và loại manh mối quan trọng mà thám tử còn thiếu (không có nội dung). Gọi trước khi đưa gợi ý.";

    public override JsonObject InputSchema => TaoSchema();

    protected override async Task<string> XuLyAsync(JsonElement input, CancellationToken ct)
    {
        var conThieu = await _dieuTra.XemManhMoiConThieuAsync(_nguCanh, ct);
        var theoLoai = (conThieu.TheoLoai ?? new())
            .Where(p => p.Value > 0)
            .GroupBy(p => TenLoaiManhMoi(p.Key))
            .ToDictionary(g => g.Key, g => g.Sum(p => p.Value));

        return ChuyenJson(new
        {
            conThieu.SoLuongConThieu,
            TheoLoai = theoLoai,
            GhiChu = conThieu.SoLuongConThieu <= 0
                ? "Thám tử đã có đủ manh mối quan trọng: hãy khuyên thám tử sắp xếp lại thời điểm, cơ hội, động cơ để kết luận."
                : null,
        });
    }
}
