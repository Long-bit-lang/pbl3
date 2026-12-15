using System.Text.Json.Nodes;
using HoSoMat.AI.Llm;

namespace HoSoMat.AI.Tools;

/// <summary>
/// Danh bạ công cụ của MỘT lần chạy agent: tra công cụ theo tên mô hình gửi lên và tạo định nghĩa công cụ
/// gửi kèm yêu cầu. Thêm công cụ mới chỉ cần thêm lớp hiện thực ITool (mẫu Strategy), không sửa AgentRunner.
/// </summary>
public sealed class ToolRegistry
{
    // Ràng buộc mà Claude (strict tool use) không hỗ trợ trong schema gửi lên – chuyển thành mô tả bằng lời.
    private static readonly string[] RangBuocChiKiemTraTaiCho =
    {
        "minimum", "maximum", "exclusiveMinimum", "exclusiveMaximum", "multipleOf", "minLength", "maxLength",
    };

    private readonly List<ITool> _danhSach = new();
    private readonly Dictionary<string, ITool> _theoTen = new(StringComparer.OrdinalIgnoreCase);

    public ToolRegistry(IEnumerable<ITool> tools)
    {
        foreach (var tool in tools ?? Enumerable.Empty<ITool>())
        {
            if (!_theoTen.TryAdd(tool.Ten, tool))
                throw new ArgumentException($"Trùng tên công cụ '{tool.Ten}'.", nameof(tools));
            _danhSach.Add(tool);
        }
    }

    public int SoLuong => _danhSach.Count;

    public IReadOnlyList<string> DanhSachTen => _danhSach.Select(t => t.Ten).ToList();

    /// <summary>Tìm công cụ theo tên (không phân biệt hoa thường); không có → null.</summary>
    public ITool? Tim(string ten) =>
        string.IsNullOrWhiteSpace(ten) ? null : _theoTen.GetValueOrDefault(ten.Trim());

    /// <summary>
    /// Định nghĩa công cụ gửi cho mô hình. Mỗi lần gọi tạo bản sao schema mới (client có thể gắn schema vào
    /// cây JSON của yêu cầu). Các ràng buộc minimum/maximum/maxLength được bỏ khỏi bản gửi đi (Claude strict
    /// tool use không hỗ trợ) và ghi thành lời trong description; việc kiểm tra thật vẫn dùng schema đầy đủ.
    /// </summary>
    public IReadOnlyList<LlmToolDefinition> LayDinhNghia() =>
        _danhSach.Select(t => new LlmToolDefinition
        {
            Ten = t.Ten,
            MoTa = t.MoTa,
            InputSchema = TaoSchemaGuiMoHinh(t.InputSchema),
        }).ToList();

    /// <summary>Bản sao schema dùng để gửi cho mô hình (xem <see cref="LayDinhNghia"/>).</summary>
    public static JsonObject TaoSchemaGuiMoHinh(JsonObject schema)
    {
        var banSao = schema.DeepClone().AsObject();
        ChuyenRangBuocVaoMoTa(banSao);
        return banSao;
    }

    private static void ChuyenRangBuocVaoMoTa(JsonObject nut)
    {
        var min = DocGiaTri(nut, "minimum");
        var max = DocGiaTri(nut, "maximum");
        var daiNhat = DocGiaTri(nut, "maxLength");
        var ngan = DocGiaTri(nut, "minLength");

        var ghiChu = new List<string>();
        if (min is not null && max is not null) ghiChu.Add($"từ {min} đến {max}");
        else if (min is not null) ghiChu.Add($"tối thiểu {min}");
        else if (max is not null) ghiChu.Add($"tối đa {max}");
        if (ngan is not null) ghiChu.Add($"ít nhất {ngan} ký tự");
        if (daiNhat is not null) ghiChu.Add($"tối đa {daiNhat} ký tự");

        foreach (var tuKhoa in RangBuocChiKiemTraTaiCho) nut.Remove(tuKhoa);

        if (ghiChu.Count > 0)
        {
            var moTa = nut["description"] is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : "";
            var phanThem = $"({string.Join(", ", ghiChu)})";
            nut["description"] = moTa.Length == 0 ? phanThem : $"{moTa} {phanThem}";
        }

        // Đệ quy vào các tham số con và phần tử mảng
        if (nut["properties"] is JsonObject properties)
        {
            foreach (var (_, con) in properties.ToList())
                if (con is JsonObject doiTuongCon) ChuyenRangBuocVaoMoTa(doiTuongCon);
        }
        if (nut["items"] is JsonObject phanTu) ChuyenRangBuocVaoMoTa(phanTu);
    }

    private static string? DocGiaTri(JsonObject nut, string tuKhoa) =>
        nut[tuKhoa] is JsonValue v ? v.ToJsonString() : null;
}
