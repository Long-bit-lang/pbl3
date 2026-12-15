using System.Text.Json;
using System.Text.Json.Nodes;
using HoSoMat.BLL.Abstractions;

namespace HoSoMat.AI.Tools;

/// <summary>xem_so_tay (agent trợ lý): manh mối đã thu, nhân vật đã/chưa thẩm vấn, số câu hỏi và số gợi ý đã dùng.</summary>
public sealed class XemSoTayTool : ToolBase
{
    public const string TenCongCu = "xem_so_tay";

    private readonly IDieuTraService _dieuTra;
    private readonly NguCanhCongCu _nguCanh;

    public XemSoTayTool(IDieuTraService dieuTra, NguCanhCongCu nguCanh)
    {
        _dieuTra = dieuTra ?? throw new ArgumentNullException(nameof(dieuTra));
        _nguCanh = nguCanh ?? throw new ArgumentNullException(nameof(nguCanh));
    }

    public override string Ten => TenCongCu;

    public override string MoTa =>
        "Xem sổ tay điều tra của thám tử: manh mối đã thu, nhân vật đã hoặc chưa thẩm vấn, số câu hỏi và số gợi ý " +
        "đã dùng. Gọi trước khi đưa gợi ý.";

    public override JsonObject InputSchema => TaoSchema();

    protected override async Task<string> XuLyAsync(JsonElement input, CancellationToken ct)
    {
        var soTay = await _dieuTra.XemSoTayAsync(_nguCanh, ct);
        var manhMois = soTay.ManhMois ?? new();
        var nhanVats = soTay.NhanVats ?? new();

        return ChuyenJson(new
        {
            ManhMoiDaThu = manhMois.Select(m => new
            {
                Ten = m.TenManhMoi,
                Loai = TenLoaiManhMoi(m.Loai),
                m.MoTa,
                Nguon = string.IsNullOrWhiteSpace(m.TenNguon) ? null : m.TenNguon,
            }),
            // Nạn nhân không thẩm vấn được nên tách riêng để trợ lý không gợi ý hỏi nạn nhân
            NanNhan = nhanVats.Where(n => n.LaNanNhan).Select(n => n.HoTen),
            NhanVat = nhanVats.Where(n => !n.LaNanNhan).Select(n => new
            {
                n.HoTen,
                QuanHe = n.QuanHeNanNhan,
                n.DaThamVan,
                n.DoTinTuong,
                n.DoCangThang,
            }),
            soTay.SoCauHoiDaHoi,
            soTay.SoGoiYDaDung,
            soTay.SoGoiYConLai,
        });
    }
}
