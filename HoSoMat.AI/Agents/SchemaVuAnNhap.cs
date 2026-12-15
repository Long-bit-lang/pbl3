using System.Text.Json.Nodes;
using HoSoMat.DTO;

namespace HoSoMat.AI.Agents;

/// <summary>
/// JSON Schema của bản nháp vụ án (structured output cho agent biên kịch), khớp các [JsonPropertyName] của
/// VuAnNhapDTO. Chỉ dùng type/properties/required/items/enum và additionalProperties: false (mọi trường bắt buộc,
/// không null/anyOf/minimum) để hợp cả Ollama (tham số format) lẫn Claude (output_config.format).
/// Ràng buộc giá trị (độ khó 1–5, mức độ 1–3, "HH:mm"...) do prompt hướng dẫn và CaseValidator kiểm tra.
/// </summary>
public static class SchemaVuAnNhap
{
    /// <summary>Tạo schema mới (mỗi lần gọi một đối tượng riêng).</summary>
    public static JsonObject Tao()
    {
        var biMat = DoiTuong(
            ("noi_dung", Chuoi()),
            ("muc_do", SoNguyen()),
            ("manh_moi_mo_khoa", Chuoi()));

        var kyUc = DoiTuong(
            ("chu_de", Chuoi()),
            ("noi_dung", Chuoi()),
            ("la_su_that", Logic()),
            ("manh_moi_dieu_kien", Chuoi()));

        var nhanVat = DoiTuong(
            ("ma_tam", Chuoi()),
            ("ho_ten", Chuoi()),
            ("tuoi", SoNguyen()),
            ("nghe_nghiep", Chuoi()),
            ("quan_he_nan_nhan", Chuoi()),
            ("tinh_cach", Chuoi()),
            ("cach_noi_chuyen", Chuoi()),
            ("la_nan_nhan", Logic()),
            ("la_hung_thu", Logic()),
            ("bi_mat", Mang(biMat)),
            ("ky_uc", Mang(kyUc)));

        var diaDiem = DoiTuong(
            ("ma_tam", Chuoi()),
            ("ten_dia_diem", Chuoi()),
            ("mo_ta", Chuoi()));

        var manhMoi = DoiTuong(
            ("ma_tam", Chuoi()),
            ("ten_manh_moi", Chuoi()),
            ("mo_ta", Chuoi()),
            ("loai", Chuoi(LoaiManhMoi.TatCa)),
            ("dia_diem", Chuoi()),
            ("nhan_vat_nguon", Chuoi()),
            ("la_bat_buoc", Logic()));

        var suKien = DoiTuong(
            ("thoi_diem", Chuoi()),
            ("mo_ta", Chuoi()),
            ("nhan_vat", Chuoi()),
            ("dia_diem", Chuoi()),
            ("la_su_that", Logic()));

        // Thứ tự thuộc tính = thứ tự mô hình sinh ra: thông tin chung → địa điểm → nhân vật → manh mối → dòng thời gian
        return DoiTuong(
            ("ten_vu_an", Chuoi()),
            ("tom_tat", Chuoi()),
            ("boi_canh", Chuoi()),
            ("do_kho", SoNguyen()),
            ("dong_co", Chuoi()),
            ("dia_diem", Mang(diaDiem)),
            ("nhan_vat", Mang(nhanVat)),
            ("manh_moi", Mang(manhMoi)),
            ("dong_thoi_gian", Mang(suKien)));
    }

    private static JsonObject DoiTuong(params (string Ten, JsonObject Kieu)[] thuocTinh)
    {
        var properties = new JsonObject();
        var required = new JsonArray();
        foreach (var (ten, kieu) in thuocTinh)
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

    private static JsonObject Mang(JsonObject phanTu) => new() { ["type"] = "array", ["items"] = phanTu };

    private static JsonObject Chuoi(IEnumerable<string>? giaTriChoPhep = null)
    {
        var kieu = new JsonObject { ["type"] = "string" };
        if (giaTriChoPhep is not null)
            kieu["enum"] = new JsonArray(giaTriChoPhep.Select(g => (JsonNode?)JsonValue.Create(g)).ToArray());
        return kieu;
    }

    private static JsonObject SoNguyen() => new() { ["type"] = "integer" };

    private static JsonObject Logic() => new() { ["type"] = "boolean" };
}
