using System.Text.Json;
using System.Text.Json.Nodes;
using HoSoMat.BLL.Abstractions;

namespace HoSoMat.AI.Tools;

/// <summary>
/// cap_nhat_thai_do (agent nghi phạm): cộng dồn độ tin tưởng / căng thẳng (mỗi tham số −10..10, BLL kẹp 0–100).
/// Mỗi lần chạy agent chỉ được gọi thành công một lần – lần thứ hai ném ToolInputException.
/// </summary>
public sealed class CapNhatThaiDoTool : ToolBase
{
    public const string TenCongCu = "cap_nhat_thai_do";

    private readonly IDieuTraService _dieuTra;
    private readonly NguCanhCongCu _nguCanh;
    private bool _daCapNhat;

    public CapNhatThaiDoTool(IDieuTraService dieuTra, NguCanhCongCu nguCanh)
    {
        _dieuTra = dieuTra ?? throw new ArgumentNullException(nameof(dieuTra));
        _nguCanh = nguCanh ?? throw new ArgumentNullException(nameof(nguCanh));
    }

    public override string Ten => TenCongCu;

    public override string MoTa =>
        "Cập nhật thái độ của nhân vật với thám tử, tối đa 1 lần mỗi lượt. Gọi khi câu hỏi khiến nhân vật " +
        "thấy bị đe dọa, bị dồn ép hoặc được cảm thông.";

    public override JsonObject InputSchema => TaoSchema(
        ("tin_tuong", KieuSoNguyen("Mức thay đổi độ tin tưởng: dương khi được cảm thông, âm khi bị xúc phạm hay nghi ngờ", -10, 10)),
        ("cang_thang", KieuSoNguyen("Mức thay đổi độ căng thẳng: dương khi bị dồn ép, âm khi được trấn an", -10, 10)),
        ("ly_do", KieuChuoi("Lý do ngắn gọn", 300)));

    protected override async Task<string> XuLyAsync(JsonElement input, CancellationToken ct)
    {
        if (_daCapNhat)
            throw new ToolInputException(
                "Mỗi lượt chỉ được cập nhật thái độ một lần. Đừng gọi lại công cụ này, hãy trả lời thám tử.");

        var tinTuong = DocSoNguyen(input, "tin_tuong");
        var cangThang = DocSoNguyen(input, "cang_thang");
        var lyDo = DocChuoi(input, "ly_do").Trim();

        var thaiDo = await _dieuTra.CapNhatThaiDoAsync(_nguCanh, tinTuong, cangThang, lyDo, ct);
        _daCapNhat = true; // chỉ tính khi đã cập nhật thành công (gọi sai tham số vẫn được gọi lại)

        return ChuyenJson(new
        {
            thaiDo.DoTinTuong,
            thaiDo.DoCangThang,
            GhiChu = "Đã cập nhật thái độ. Giờ hãy trả lời thám tử.",
        });
    }
}
