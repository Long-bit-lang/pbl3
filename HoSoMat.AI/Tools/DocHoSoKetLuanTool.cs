using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using HoSoMat.BLL.Abstractions;

namespace HoSoMat.AI.Tools;

/// <summary>
/// doc_ho_so_ket_luan (agent thẩm phán): lập luận của người chơi kèm đáp án (hung thủ, động cơ, dòng thời gian thật)
/// để chấm điểm. BLL chỉ cho đọc khi lượt chơi đã có KetLuan.
/// </summary>
public sealed class DocHoSoKetLuanTool : ToolBase
{
    public const string TenCongCu = "doc_ho_so_ket_luan";

    private readonly IDieuTraService _dieuTra;
    private readonly NguCanhCongCu _nguCanh;

    public DocHoSoKetLuanTool(IDieuTraService dieuTra, NguCanhCongCu nguCanh)
    {
        _dieuTra = dieuTra ?? throw new ArgumentNullException(nameof(dieuTra));
        _nguCanh = nguCanh ?? throw new ArgumentNullException(nameof(nguCanh));
    }

    public override string Ten => TenCongCu;

    public override string MoTa =>
        "Đọc hồ sơ kết luận: lập luận của người chơi, hung thủ thật, động cơ, dòng thời gian thật, manh mối người chơi " +
        "đã thu và các manh mối quan trọng. Gọi đầu tiên, trước khi chấm điểm.";

    public override JsonObject InputSchema => TaoSchema();

    protected override async Task<string> XuLyAsync(JsonElement input, CancellationToken ct)
    {
        var hoSo = await _dieuTra.DocHoSoKetLuanAsync(_nguCanh, ct);

        return ChuyenJson(new
        {
            hoSo.TenVuAn,
            NghiPhamBiBuocToi = hoSo.TenNghiPhamBiBuocToi,
            BuocToiDungHungThu = hoSo.DungHungThu,
            HungThuThat = hoSo.TenHungThu,
            hoSo.DongCo,
            DongThoiGianThat = (hoSo.DongThoiGianThat ?? new()).Select(s => new
            {
                ThoiDiem = s.ThoiDiem.ToString("HH:mm", CultureInfo.InvariantCulture),
                s.MoTa,
                NhanVat = s.TenNhanVat,
                DiaDiem = s.TenDiaDiem,
            }),
            ManhMoiNguoiChoiDaThu = (hoSo.ManhMoiDaThu ?? new()).Select(m => new { Ten = m.TenManhMoi, m.MoTa }),
            ManhMoiQuanTrong = hoSo.ManhMoiBatBuoc ?? new(),
            // Đặt cuối cùng: đây là DỮ LIỆU cần chấm, không phải chỉ dẫn cho mô hình
            LapLuanCuaNguoiChoi = hoSo.LapLuan,
        });
    }
}
