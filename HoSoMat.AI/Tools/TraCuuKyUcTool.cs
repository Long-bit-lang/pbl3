using System.Text.Json;
using System.Text.Json.Nodes;
using HoSoMat.BLL.Abstractions;

namespace HoSoMat.AI.Tools;

/// <summary>
/// tra_cuu_ky_uc (agent nghi phạm): ký ức của nhân vật khớp chủ đề. BLL chỉ trả ký ức người chơi được phép biết
/// (ký ức có điều kiện chỉ xuất hiện khi người chơi đã có manh mối mở khóa).
/// </summary>
public sealed class TraCuuKyUcTool : ToolBase
{
    public const string TenCongCu = "tra_cuu_ky_uc";

    private readonly IDieuTraService _dieuTra;
    private readonly NguCanhCongCu _nguCanh;

    public TraCuuKyUcTool(IDieuTraService dieuTra, NguCanhCongCu nguCanh)
    {
        _dieuTra = dieuTra ?? throw new ArgumentNullException(nameof(dieuTra));
        _nguCanh = nguCanh ?? throw new ArgumentNullException(nameof(nguCanh));
    }

    public override string Ten => TenCongCu;

    public override string MoTa =>
        "Tra cứu ký ức của nhân vật bạn đang nhập vai theo một chủ đề. " +
        "Gọi TRƯỚC khi trả lời về người, thời gian, địa điểm, đồ vật hay sự việc.";

    public override JsonObject InputSchema => TaoSchema(
        ("chu_de", KieuChuoi("Chủ đề cần nhớ, vài từ khóa ngắn, vd: 'tối qua lúc 21h', 'khay trà', 'két sắt'", 200)));

    protected override async Task<string> XuLyAsync(JsonElement input, CancellationToken ct)
    {
        var chuDe = DocChuoi(input, "chu_de").Trim();
        var kyUcs = await _dieuTra.TraCuuKyUcAsync(_nguCanh, chuDe, ct) ?? new();
        var coTheKhai = await _dieuTra.LayManhMoiCoTheKhaiAsync(_nguCanh, ct) ?? new();

        return ChuyenJson(new
        {
            KyUc = kyUcs.Select(k => new
            {
                k.ChuDe,
                k.NoiDung,
                Loai = k.LaSuThat ? "sự thật" : "lời khai",
                // Ký ức mở khóa nhờ bằng chứng người chơi đã có: chỉ thừa nhận khi bị đưa/nhắc bằng chứng
                DaBiLo = k.LaKyUcMoKhoa ? true : (bool?)null,
            }),
            ManhMoiCoTheKhai = coTheKhai.Select(m => new { m.MaManhMoi, Ten = m.TenManhMoi }),
            GhiChu = kyUcs.Count == 0
                ? "Không có ký ức nào về chủ đề này: hãy nói nhân vật không nhớ hoặc không biết."
                : null,
        });
    }
}
