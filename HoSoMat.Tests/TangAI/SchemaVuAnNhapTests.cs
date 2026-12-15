using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using HoSoMat.AI.Agents;
using HoSoMat.AI.Tools;
using HoSoMat.DTO;
using HoSoMat.Tests.TangAI.HoTro;

namespace HoSoMat.Tests.TangAI;

public class SchemaVuAnNhapTests
{
    public static TheoryData<Type, string> CacDto => new()
    {
        { typeof(VuAnNhapDTO), "" },
        { typeof(NhanVatNhapDTO), "nhan_vat" },
        { typeof(BiMatNhapDTO), "nhan_vat.bi_mat" },
        { typeof(KyUcNhapDTO), "nhan_vat.ky_uc" },
        { typeof(DiaDiemNhapDTO), "dia_diem" },
        { typeof(ManhMoiNhapDTO), "manh_moi" },
        { typeof(SuKienNhapDTO), "dong_thoi_gian" },
    };

    private static JsonObject Nut(string duongDan)
    {
        var nut = SchemaVuAnNhap.Tao();
        foreach (var ten in duongDan.Split('.', StringSplitOptions.RemoveEmptyEntries))
            nut = nut["properties"]![ten]!["items"]!.AsObject();
        return nut;
    }

    private static string KieuJson(Type kieu) =>
        kieu == typeof(string) ? "string" : kieu == typeof(int) ? "integer" : kieu == typeof(bool) ? "boolean" : "array";

    [Theory]
    [MemberData(nameof(CacDto))]
    public void Schema_KhopJsonPropertyNameVaKieuCuaDto(Type dto, string duongDan)
    {
        var mongDoi = dto.GetProperties()
            .ToDictionary(p => p.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name, p => KieuJson(p.PropertyType));
        var nut = Nut(duongDan);
        var thucTe = nut["properties"]!.AsObject().ToDictionary(p => p.Key, p => (string)p.Value!["type"]!);

        Assert.Equal(mongDoi.OrderBy(p => p.Key), thucTe.OrderBy(p => p.Key));
        Assert.Equal(mongDoi.Keys.Order(), nut["required"]!.AsArray().Select(n => (string)n!).Order());
        Assert.False((bool)nut["additionalProperties"]!);
    }

    [Fact]
    public void Schema_LoaiManhMoiLaEnum() =>
        Assert.Equal(LoaiManhMoi.TatCa, Nut("manh_moi")["properties"]!["loai"]!["enum"]!.AsArray().Select(n => (string)n!));

    [Fact]
    public void Schema_KhongDungTuKhoaMaStructuredOutputKhongHoTro()
    {
        var json = SchemaVuAnNhap.Tao().ToJsonString();
        foreach (var tuKhoa in new[] { "anyOf", "minimum", "maximum", "minLength", "maxLength", "minItems", "\"null\"" })
            Assert.DoesNotContain(tuKhoa, json);
    }

    [Fact]
    public void Schema_MoiLanMotDoiTuongMoi()
    {
        var a = SchemaVuAnNhap.Tao();
        a.Remove("type");
        Assert.NotNull(SchemaVuAnNhap.Tao()["type"]);
    }

    [Fact]
    public void JsonDoDtoGhiRa_HopLeTheoSchema()
    {
        var vuAn = new VuAnNhapDTO
        {
            NhanVat = { new NhanVatNhapDTO { BiMat = { new BiMatNhapDTO() }, KyUc = { new KyUcNhapDTO() } } },
            DiaDiem = { new DiaDiemNhapDTO() },
            ManhMoi = { new ManhMoiNhapDTO() },
            DongThoiGian = { new SuKienNhapDTO() },
        };

        var loi = JsonSchemaValidator.KiemTra(SchemaVuAnNhap.Tao(), Tien.Js(JsonVuAnNhap.GhiJson(vuAn)));

        Assert.Empty(loi);
    }
}
