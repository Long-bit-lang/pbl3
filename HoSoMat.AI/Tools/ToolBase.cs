using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using HoSoMat.DTO;

namespace HoSoMat.AI.Tools;

/// <summary>
/// Lớp cơ sở cho mọi công cụ: luôn kiểm tra tham số theo <see cref="InputSchema"/> trước khi thực thi
/// (sai → <see cref="ToolInputException"/> để AgentRunner gửi lỗi lại cho mô hình tự sửa), kèm các tiện ích
/// tạo schema và tuần tự hóa kết quả thành JSON gọn, giữ nguyên tiếng Việt.
/// </summary>
public abstract class ToolBase : ITool
{
    /// <summary>
    /// Tùy chọn JSON cho kết quả công cụ: tên thuộc tính snake_case (KyUc → ky_uc), không escape tiếng Việt
    /// (\uXXXX tốn token và khó đọc với mô hình nhỏ), bỏ thuộc tính null, không thụt lề.
    /// </summary>
    public static readonly JsonSerializerOptions TuyChonJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };

    public abstract string Ten { get; }
    public abstract string MoTa { get; }

    /// <summary>Schema của tham số – mỗi lần đọc tạo một đối tượng mới (JsonNode chỉ được gắn vào một cây cha).</summary>
    public abstract JsonObject InputSchema { get; }

    public async Task<string> ThucThiAsync(JsonElement input, CancellationToken ct = default)
    {
        var thamSo = ChuanHoaDauVao(input);
        var loi = JsonSchemaValidator.KiemTra(InputSchema, thamSo);
        if (loi.Count > 0)
            throw new ToolInputException($"Tham số không hợp lệ cho công cụ {Ten}: {string.Join(" ", loi)}");
        return await XuLyAsync(thamSo, ct);
    }

    /// <summary>Phần xử lý riêng của công cụ – tham số đã hợp lệ theo schema.</summary>
    protected abstract Task<string> XuLyAsync(JsonElement input, CancellationToken ct);

    // ------------------------------------------------------------------ đọc tham số

    /// <summary>Đọc tham số chuỗi (rỗng nếu không có).</summary>
    protected static string DocChuoi(JsonElement input, string ten) =>
        input.TryGetProperty(ten, out var giaTri) && giaTri.ValueKind == JsonValueKind.String
            ? giaTri.GetString() ?? ""
            : "";

    /// <summary>Đọc tham số số nguyên; chấp nhận cả dạng 5.0 (schema đã kiểm tra là số nguyên).</summary>
    protected static int DocSoNguyen(JsonElement input, string ten)
    {
        if (!input.TryGetProperty(ten, out var giaTri) || giaTri.ValueKind != JsonValueKind.Number)
            throw new ToolInputException($"Thiếu tham số số nguyên '{ten}'.");
        if (giaTri.TryGetInt32(out var so)) return so;
        var soThuc = giaTri.GetDouble();
        if (soThuc < int.MinValue || soThuc > int.MaxValue)
            throw new ToolInputException($"Tham số '{ten}' vượt quá phạm vi cho phép.");
        return (int)soThuc;
    }

    // ------------------------------------------------------------------ tạo schema

    /// <summary>Schema kiểu object: mọi tham số đều bắt buộc, không nhận tham số lạ (additionalProperties: false).</summary>
    protected static JsonObject TaoSchema(params (string Ten, JsonObject Kieu)[] thamSo)
    {
        var properties = new JsonObject();
        var required = new JsonArray();
        foreach (var (ten, kieu) in thamSo)
        {
            properties[ten] = kieu;
            required.Add(ten);
        }
        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = required,
            ["additionalProperties"] = false,
        };
    }

    protected static JsonObject KieuChuoi(string moTa, int? doDaiToiDa = null)
    {
        var kieu = new JsonObject { ["type"] = "string", ["description"] = moTa };
        if (doDaiToiDa is int toiDa) kieu["maxLength"] = toiDa;
        return kieu;
    }

    protected static JsonObject KieuSoNguyen(string moTa, int? nhoNhat = null, int? lonNhat = null)
    {
        var kieu = new JsonObject { ["type"] = "integer", ["description"] = moTa };
        if (nhoNhat is int min) kieu["minimum"] = min;
        if (lonNhat is int max) kieu["maximum"] = max;
        return kieu;
    }

    // ------------------------------------------------------------------ kết quả

    /// <summary>Tuần tự hóa kết quả (thường là kiểu ẩn danh) thành JSON gọn theo <see cref="TuyChonJson"/>.</summary>
    protected static string ChuyenJson(object giaTri) => JsonSerializer.Serialize(giaTri, giaTri.GetType(), TuyChonJson);

    /// <summary>Tên loại manh mối dễ hiểu cho mô hình (VatChung → "vật chứng").</summary>
    protected static string TenLoaiManhMoi(string? loai) => loai switch
    {
        LoaiManhMoi.VatChung => "vật chứng",
        LoaiManhMoi.LoiKhai => "lời khai",
        LoaiManhMoi.TaiLieu => "tài liệu",
        _ => loai ?? "",
    };

    /// <summary>
    /// Chuẩn hóa tham số mô hình gửi lên: thiếu/null → {}; chuỗi chứa JSON object (một số mô hình gửi
    /// arguments dạng chuỗi) → object.
    /// </summary>
    private static JsonElement ChuanHoaDauVao(JsonElement input)
    {
        switch (input.ValueKind)
        {
            case JsonValueKind.Undefined:
            case JsonValueKind.Null:
                return DocJson("{}");
            case JsonValueKind.String:
                var chuoi = input.GetString();
                if (string.IsNullOrWhiteSpace(chuoi)) return DocJson("{}");
                try
                {
                    var doiTuong = DocJson(chuoi);
                    return doiTuong.ValueKind == JsonValueKind.Object ? doiTuong : input;
                }
                catch (JsonException)
                {
                    return input; // để bước kiểm tra schema báo lỗi rõ ràng
                }
            default:
                return input;
        }
    }

    private static JsonElement DocJson(string json)
    {
        using var taiLieu = JsonDocument.Parse(json);
        return taiLieu.RootElement.Clone();
    }
}
