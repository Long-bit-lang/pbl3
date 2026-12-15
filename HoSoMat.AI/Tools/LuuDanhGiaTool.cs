using System.Text.Json;
using System.Text.Json.Nodes;
using HoSoMat.BLL.Abstractions;

namespace HoSoMat.AI.Tools;

/// <summary>
/// luu_danh_gia (agent thẩm phán): lưu DiemLapLuan (0–100) và NhanXetAI vào KetLuan. Giá trị đã lưu được giữ lại
/// trên chính đối tượng công cụ để JudgeAgent đọc sau khi vòng lặp kết thúc.
/// </summary>
public sealed class LuuDanhGiaTool : ToolBase
{
    public const string TenCongCu = "luu_danh_gia";

    private readonly IDieuTraService _dieuTra;
    private readonly NguCanhCongCu _nguCanh;

    public LuuDanhGiaTool(IDieuTraService dieuTra, NguCanhCongCu nguCanh)
    {
        _dieuTra = dieuTra ?? throw new ArgumentNullException(nameof(dieuTra));
        _nguCanh = nguCanh ?? throw new ArgumentNullException(nameof(nguCanh));
    }

    /// <summary>Điểm đã lưu thành công gần nhất (null nếu chưa lưu).</summary>
    public int? DiemDaLuu { get; private set; }

    /// <summary>Nhận xét đã lưu thành công gần nhất.</summary>
    public string? NhanXetDaLuu { get; private set; }

    public bool DaLuu => DiemDaLuu.HasValue;

    public override string Ten => TenCongCu;

    public override string MoTa =>
        "Lưu điểm lập luận và nhận xét cho người chơi. Bắt buộc gọi một lần sau khi chấm xong.";

    public override JsonObject InputSchema => TaoSchema(
        ("diem", KieuSoNguyen("Điểm lập luận", 0, 100)),
        ("nhan_xet", KieuChuoi("Nhận xét 2–4 câu tiếng Việt gửi người chơi, gọi người chơi là 'bạn'", 2000)));

    protected override async Task<string> XuLyAsync(JsonElement input, CancellationToken ct)
    {
        var diem = DocSoNguyen(input, "diem");
        var nhanXet = DocChuoi(input, "nhan_xet").Trim();
        if (nhanXet.Length == 0)
            throw new ToolInputException("Nhận xét không được để trống: hãy viết 2–4 câu nhận xét cho người chơi.");

        await _dieuTra.LuuDanhGiaAsync(_nguCanh, diem, nhanXet, ct);
        DiemDaLuu = diem;
        NhanXetDaLuu = nhanXet;

        return ChuyenJson(new
        {
            DaLuu = true,
            Diem = diem,
            GhiChu = "Đã lưu đánh giá. Hãy kết thúc bằng một câu ngắn: Đã chấm xong.",
        });
    }
}
