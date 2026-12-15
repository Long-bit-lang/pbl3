using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace HoSoMat.AI.Tools;

/// <summary>
/// Kiểm tra tham số mô hình gửi lên theo JSON Schema của công cụ. Không tin mô hình: mọi tham số đều được
/// kiểm tra lại trước khi thực thi. Hỗ trợ một tập con đủ dùng cho các công cụ của game:
/// type (object/string/integer/number/boolean/array/null), properties, required, additionalProperties: false,
/// items, minimum/maximum, minLength/maxLength, enum.
/// </summary>
public static class JsonSchemaValidator
{
    private static readonly JsonSerializerOptions TuyChonIn = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // giữ nguyên tiếng Việt trong thông báo lỗi
    };

    /// <summary>Kiểm tra <paramref name="input"/> theo <paramref name="schema"/>; trả về danh sách lỗi (rỗng = hợp lệ).</summary>
    public static List<string> KiemTra(JsonObject schema, JsonElement input)
    {
        ArgumentNullException.ThrowIfNull(schema);
        var loi = new List<string>();
        KiemTraNut(schema, input, "", loi);
        return loi;
    }

    private static void KiemTraNut(JsonObject schema, JsonElement giaTri, string duongDan, List<string> loi)
    {
        // 1. Kiểu dữ liệu – sai kiểu thì không kiểm tra tiếp các ràng buộc khác của nút này
        var cacKieu = LayCacKieu(schema["type"]);
        if (cacKieu.Count > 0 && !cacKieu.Any(k => DungKieu(k, giaTri)))
        {
            loi.Add($"{TenThamSo(duongDan)} phải là {string.Join(" hoặc ", cacKieu.Select(MoTaKieu))} " +
                    $"(nhận được {MoTaGiaTri(giaTri)}).");
            return;
        }

        // 2. Danh sách giá trị cho phép
        if (schema["enum"] is JsonArray dsHopLe && !dsHopLe.Any(n => BangNhau(giaTri, n)))
        {
            var cacGiaTri = dsHopLe.Select(n => n?.ToJsonString(TuyChonIn) ?? "null");
            loi.Add($"{TenThamSo(duongDan)} phải là một trong các giá trị: {string.Join(", ", cacGiaTri)}.");
        }

        // 3. Ràng buộc riêng theo loại giá trị
        switch (giaTri.ValueKind)
        {
            case JsonValueKind.Number:
                KiemTraSo(schema, giaTri, duongDan, loi);
                break;
            case JsonValueKind.String:
                KiemTraChuoi(schema, giaTri.GetString() ?? "", duongDan, loi);
                break;
            case JsonValueKind.Object:
                KiemTraDoiTuong(schema, giaTri, duongDan, loi);
                break;
            case JsonValueKind.Array:
                KiemTraMang(schema, giaTri, duongDan, loi);
                break;
        }
    }

    private static void KiemTraSo(JsonObject schema, JsonElement giaTri, string duongDan, List<string> loi)
    {
        if (!giaTri.TryGetDouble(out var so) || !double.IsFinite(so))
        {
            loi.Add($"{TenThamSo(duongDan)} có giá trị số không hợp lệ.");
            return;
        }
        if (LaySo(schema["minimum"]) is double nhoNhat && so < nhoNhat)
            loi.Add($"{TenThamSo(duongDan)} phải lớn hơn hoặc bằng {InSo(nhoNhat)} (nhận được {giaTri.GetRawText()}).");
        if (LaySo(schema["maximum"]) is double lonNhat && so > lonNhat)
            loi.Add($"{TenThamSo(duongDan)} phải nhỏ hơn hoặc bằng {InSo(lonNhat)} (nhận được {giaTri.GetRawText()}).");
    }

    private static void KiemTraChuoi(JsonObject schema, string chuoi, string duongDan, List<string> loi)
    {
        if (LaySo(schema["minLength"]) is double toiThieu && chuoi.Length < toiThieu)
            loi.Add($"{TenThamSo(duongDan)} phải có ít nhất {InSo(toiThieu)} ký tự.");
        if (LaySo(schema["maxLength"]) is double daiNhat && chuoi.Length > daiNhat)
            loi.Add($"{TenThamSo(duongDan)} dài tối đa {InSo(daiNhat)} ký tự (hiện có {chuoi.Length} ký tự).");
    }

    private static void KiemTraDoiTuong(JsonObject schema, JsonElement giaTri, string duongDan, List<string> loi)
    {
        var properties = schema["properties"] as JsonObject;

        // Tham số bắt buộc
        if (schema["required"] is JsonArray batBuoc)
        {
            foreach (var nut in batBuoc)
            {
                if (nut is JsonValue v && v.TryGetValue<string>(out var ten) && !giaTri.TryGetProperty(ten, out _))
                    loi.Add($"Thiếu tham số bắt buộc '{NoiDuongDan(duongDan, ten)}'.");
            }
        }

        // Từng tham số: kiểm tra đệ quy nếu có trong schema; không có thì xét additionalProperties
        var khongNhanThem = schema["additionalProperties"] is JsonValue them
                            && them.TryGetValue<bool>(out var choPhep) && !choPhep;
        foreach (var thuocTinh in giaTri.EnumerateObject())
        {
            var duongDanCon = NoiDuongDan(duongDan, thuocTinh.Name);
            if (properties is not null && properties.TryGetPropertyValue(thuocTinh.Name, out var nutCon))
            {
                if (nutCon is JsonObject schemaCon)
                    KiemTraNut(schemaCon, thuocTinh.Value, duongDanCon, loi);
            }
            else if (khongNhanThem)
            {
                loi.Add($"Không có tham số '{duongDanCon}'. {MoTaThamSoHopLe(properties)}");
            }
        }
    }

    private static void KiemTraMang(JsonObject schema, JsonElement giaTri, string duongDan, List<string> loi)
    {
        if (schema["items"] is not JsonObject schemaPhanTu) return;
        var i = 0;
        foreach (var phanTu in giaTri.EnumerateArray())
        {
            KiemTraNut(schemaPhanTu, phanTu, $"{duongDan}[{i}]", loi);
            i++;
        }
    }

    // ----------------------------------------------------------------- tiện ích

    private static List<string> LayCacKieu(JsonNode? nut)
    {
        var ketQua = new List<string>();
        if (nut is JsonValue v && v.TryGetValue<string>(out var kieu))
        {
            ketQua.Add(kieu);
        }
        else if (nut is JsonArray mang)
        {
            foreach (var phanTu in mang)
                if (phanTu is JsonValue pv && pv.TryGetValue<string>(out var k)) ketQua.Add(k);
        }
        return ketQua;
    }

    private static bool DungKieu(string kieu, JsonElement giaTri) => kieu switch
    {
        "object" => giaTri.ValueKind == JsonValueKind.Object,
        "array" => giaTri.ValueKind == JsonValueKind.Array,
        "string" => giaTri.ValueKind == JsonValueKind.String,
        "boolean" => giaTri.ValueKind is JsonValueKind.True or JsonValueKind.False,
        "null" => giaTri.ValueKind == JsonValueKind.Null,
        "number" => giaTri.ValueKind == JsonValueKind.Number,
        "integer" => giaTri.ValueKind == JsonValueKind.Number && LaSoNguyen(giaTri),
        _ => true, // kiểu không hỗ trợ: bỏ qua
    };

    /// <summary>5 và 5.0 đều là số nguyên; 5.5 thì không. (Chuỗi "5" đã bị loại ở bước kiểm tra kiểu.)</summary>
    private static bool LaSoNguyen(JsonElement giaTri)
    {
        if (giaTri.TryGetInt64(out _)) return true;
        return giaTri.TryGetDouble(out var so) && double.IsFinite(so) && Math.Floor(so) == so;
    }

    private static bool BangNhau(JsonElement giaTri, JsonNode? nut)
    {
        if (nut is null) return giaTri.ValueKind == JsonValueKind.Null;
        switch (giaTri.ValueKind)
        {
            case JsonValueKind.String:
                return nut is JsonValue vs && vs.TryGetValue<string>(out var s) && s == giaTri.GetString();
            case JsonValueKind.Number:
                return LaySo(nut) is double d && giaTri.TryGetDouble(out var x) && x == d;
            case JsonValueKind.True:
            case JsonValueKind.False:
                return nut is JsonValue vb && vb.TryGetValue<bool>(out var b) && b == (giaTri.ValueKind == JsonValueKind.True);
            default:
                return JsonNode.DeepEquals(JsonNode.Parse(giaTri.GetRawText()), nut);
        }
    }

    /// <summary>Đọc một số trong schema (minimum, maxLength...) bất kể nó được tạo từ int, double hay từ văn bản JSON.</summary>
    private static double? LaySo(JsonNode? nut)
    {
        if (nut is not JsonValue) return null;
        return double.TryParse(nut.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var so) ? so : null;
    }

    private static string InSo(double so) => so.ToString(CultureInfo.InvariantCulture);

    private static string NoiDuongDan(string duongDan, string ten) => duongDan.Length == 0 ? ten : $"{duongDan}.{ten}";

    private static string TenThamSo(string duongDan) =>
        duongDan.Length == 0 ? "Tham số của công cụ" : $"Tham số '{duongDan}'";

    private static string MoTaThamSoHopLe(JsonObject? properties) =>
        properties is null || properties.Count == 0
            ? "Công cụ này không nhận tham số nào (gửi {})."
            : $"Các tham số hợp lệ: {string.Join(", ", properties.Select(p => p.Key))}.";

    private static string MoTaKieu(string kieu) => kieu switch
    {
        "object" => "đối tượng JSON",
        "array" => "mảng",
        "string" => "chuỗi",
        "integer" => "số nguyên",
        "number" => "số",
        "boolean" => "true/false",
        "null" => "null",
        _ => kieu,
    };

    private static string MoTaGiaTri(JsonElement giaTri) => giaTri.ValueKind switch
    {
        JsonValueKind.Object => "đối tượng JSON",
        JsonValueKind.Array => "mảng",
        JsonValueKind.String => $"chuỗi \"{CatNgan(giaTri.GetString() ?? "", 40)}\"",
        JsonValueKind.Number => $"số {giaTri.GetRawText()}",
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null => "null",
        _ => "không có giá trị",
    };

    private static string CatNgan(string s, int toiDa) => s.Length <= toiDa ? s : s[..toiDa] + "…";
}
