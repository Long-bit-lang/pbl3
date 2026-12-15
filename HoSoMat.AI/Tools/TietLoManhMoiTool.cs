using System.Text.Json;
using System.Text.Json.Nodes;
using HoSoMat.BLL.Abstractions;

namespace HoSoMat.AI.Tools;

/// <summary>
/// tiet_lo_manh_moi (agent nghi phạm): nhân vật khai ra một manh mối lời khai. BLL quyết định có cho phép hay không
/// (điều kiện mở khóa, đúng nhân vật nguồn) – bị từ chối thì trả ThanhCong = false, không ghi sổ tay.
/// </summary>
public sealed class TietLoManhMoiTool : ToolBase
{
    public const string TenCongCu = "tiet_lo_manh_moi";

    private readonly IDieuTraService _dieuTra;
    private readonly NguCanhCongCu _nguCanh;

    public TietLoManhMoiTool(IDieuTraService dieuTra, NguCanhCongCu nguCanh)
    {
        _dieuTra = dieuTra ?? throw new ArgumentNullException(nameof(dieuTra));
        _nguCanh = nguCanh ?? throw new ArgumentNullException(nameof(nguCanh));
    }

    public override string Ten => TenCongCu;

    public override string MoTa =>
        "Khai ra một manh mối khi bị đối chất bằng bằng chứng không thể chối. Chỉ dùng mã có trong " +
        "manh_moi_co_the_khai. Hệ thống có thể từ chối nếu chưa đủ điều kiện.";

    public override JsonObject InputSchema => TaoSchema(
        ("ma_manh_moi", KieuSoNguyen("Mã manh mối lấy từ manh_moi_co_the_khai", nhoNhat: 1)));

    protected override async Task<string> XuLyAsync(JsonElement input, CancellationToken ct)
    {
        var maManhMoi = DocSoNguyen(input, "ma_manh_moi");
        var ketQua = await _dieuTra.TietLoManhMoiAsync(_nguCanh, maManhMoi, ct);

        return ChuyenJson(new
        {
            ketQua.ThanhCong,
            ketQua.ThongDiep,
            TenManhMoi = ketQua.ManhMoi?.TenManhMoi,
            HuongDan = ketQua.ThanhCong ? "Hãy nói ra điều này bằng lời của nhân vật." : null,
        });
    }
}
