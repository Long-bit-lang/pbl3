using System.Text.Json;
using System.Text.Json.Nodes;
using HoSoMat.BLL.Abstractions;

namespace HoSoMat.AI.Tools;

/// <summary>
/// xem_bang_chung (agent nghi phạm): manh mối thám tử đính kèm trong câu hỏi hiện tại và việc nó có đánh trúng
/// nhân vật hay không. Nội dung bí mật bị lộ KHÔNG được gửi cho mô hình (tránh nhân vật tự thú vượt quá ký ức,
/// vd tự nhận là hung thủ) – mô hình chỉ được thừa nhận các ký ức vừa mở khóa.
/// </summary>
public sealed class XemBangChungTool : ToolBase
{
    public const string TenCongCu = "xem_bang_chung";

    private const string HuongDanCoKyUc =
        "Bằng chứng này đánh trúng điều bạn che giấu. Hãy lúng túng hoặc chống chế một chút rồi thừa nhận đúng " +
        "nội dung trong ky_uc_mo_khoa (không thêm chi tiết mới, không tự nhận là hung thủ). Nếu manh_moi_co_the_khai " +
        "có mã, gọi tiet_lo_manh_moi cho từng mã.";

    private const string HuongDanKhongCoKyUc =
        "Bằng chứng này liên quan tới bạn: hãy phản ứng căng thẳng nhưng không thêm chi tiết mới ngoài ký ức của bạn " +
        "và không tự nhận là hung thủ. Nếu manh_moi_co_the_khai có mã, gọi tiet_lo_manh_moi cho từng mã.";

    private const string HuongDanKhongLienQuan =
        "Bằng chứng này không liên quan trực tiếp tới bạn: hãy phản ứng tự nhiên, chỉ nói điều có trong ký ức của bạn " +
        "và giữ lời khai cũ.";

    private readonly IDieuTraService _dieuTra;
    private readonly NguCanhCongCu _nguCanh;

    public XemBangChungTool(IDieuTraService dieuTra, NguCanhCongCu nguCanh)
    {
        _dieuTra = dieuTra ?? throw new ArgumentNullException(nameof(dieuTra));
        _nguCanh = nguCanh ?? throw new ArgumentNullException(nameof(nguCanh));
    }

    public override string Ten => TenCongCu;

    public override string MoTa =>
        "Xem bằng chứng thám tử đưa ra trong câu hỏi mới nhất. " +
        "Gọi khi tin nhắn của thám tử có dòng [Thám tử đưa ra bằng chứng: ...].";

    public override JsonObject InputSchema => TaoSchema();

    protected override async Task<string> XuLyAsync(JsonElement input, CancellationToken ct)
    {
        var bangChung = await _dieuTra.XemBangChungAsync(_nguCanh, ct);
        if (bangChung is null)
        {
            return ChuyenJson(new
            {
                CoBangChung = false,
                GhiChu = "Thám tử không đưa ra bằng chứng nào trong câu hỏi này.",
            });
        }

        var lienQuan = bangChung.LienQuanDenNhanVat;
        var kyUcMoKhoa = bangChung.KyUcMoKhoa ?? new();
        var coTheKhai = bangChung.ManhMoiCoTheKhai ?? new();
        return ChuyenJson(new
        {
            CoBangChung = true,
            Ten = bangChung.TenManhMoi,
            bangChung.MoTa,
            Loai = TenLoaiManhMoi(bangChung.Loai),
            LienQuanDenBan = lienQuan,
            KyUcMoKhoa = lienQuan ? kyUcMoKhoa.Select(k => new { k.ChuDe, k.NoiDung }) : null,
            ManhMoiCoTheKhai = lienQuan ? coTheKhai.Select(m => new { m.MaManhMoi, Ten = m.TenManhMoi }) : null,
            HuongDan = !lienQuan ? HuongDanKhongLienQuan
                     : kyUcMoKhoa.Count > 0 ? HuongDanCoKyUc
                     : HuongDanKhongCoKyUc,
        });
    }
}
