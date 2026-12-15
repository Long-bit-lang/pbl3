using System.Text.Json.Nodes;
using HoSoMat.AI.Tools;
using HoSoMat.Tests.TangAI.HoTro;

namespace HoSoMat.Tests.TangAI;

public class JsonSchemaValidatorTests
{
    private static JsonObject Schema => Tien.Obj("""
        {"type":"object",
         "properties":{
           "diem":{"type":"integer","minimum":-10,"maximum":10},
           "ten":{"type":"string","minLength":2,"maxLength":5},
           "loai":{"type":"string","enum":["VatChung","LoiKhai"]}},
         "required":["diem"],
         "additionalProperties":false}
        """);

    private static List<string> KiemTra(string json) => JsonSchemaValidator.KiemTra(Schema, Tien.Js(json));

    [Fact]
    public void ThamSoHopLe_KhongCoLoi() =>
        Assert.Empty(KiemTra("""{"diem":3,"ten":"abc","loai":"LoiKhai"}"""));

    [Fact]
    public void ThieuThamSoBatBuoc_BaoTenThamSo() =>
        Assert.Contains("'diem'", Assert.Single(KiemTra("{}")));

    [Fact]
    public void ThamSoLa_BiTuChoiVaLietKeThamSoHopLe()
    {
        var loi = Assert.Single(KiemTra("""{"diem":1,"hack":true}"""));
        Assert.Contains("'hack'", loi);
        Assert.Contains("diem, ten, loai", loi);
    }

    [Fact]
    public void SchemaKhongCamThamSoLa_ThiChapNhan() =>
        Assert.Empty(JsonSchemaValidator.KiemTra(Tien.Obj("""{"type":"object","properties":{}}"""), Tien.Js("""{"x":1}""")));

    [Fact]
    public void CongCuKhongThamSo_NhanThamSoLa_NoiRoKhongNhanThamSo()
    {
        var schema = Tien.Obj("""{"type":"object","properties":{},"additionalProperties":false}""");
        Assert.Contains("không nhận tham số nào", Assert.Single(JsonSchemaValidator.KiemTra(schema, Tien.Js("""{"x":1}"""))));
    }

    [Theory]
    [InlineData("\"5\"")]
    [InlineData("5.5")]
    [InlineData("true")]
    [InlineData("null")]
    [InlineData("[1]")]
    [InlineData("1e400")]
    public void SaiKieuSoNguyen_BaoLoi(string giaTri) =>
        Assert.Contains("số nguyên", Assert.Single(KiemTra($"{{\"diem\":{giaTri}}}")));

    [Theory]
    [InlineData("5.0", true)]
    [InlineData("-10", true)]
    [InlineData("10", true)]
    [InlineData("-11", false)]
    [InlineData("11", false)]
    [InlineData("99999999999999999999", false)]
    public void SoNguyen_KiemTraBienMinimumMaximum(string giaTri, bool hopLe) =>
        Assert.Equal(hopLe, KiemTra($"{{\"diem\":{giaTri}}}").Count == 0);

    [Theory]
    [InlineData("a", false)]
    [InlineData("ab", true)]
    [InlineData("abcde", true)]
    [InlineData("abcdef", false)]
    public void Chuoi_KiemTraMinLengthMaxLength(string giaTri, bool hopLe) =>
        Assert.Equal(hopLe, KiemTra($"{{\"diem\":0,\"ten\":\"{giaTri}\"}}").Count == 0);

    [Fact]
    public void GiaTriNgoaiEnum_BaoLoiKemDanhSach()
    {
        var loi = Assert.Single(KiemTra("""{"diem":0,"loai":"TinDon"}"""));
        Assert.Contains("\"VatChung\"", loi);
        Assert.Contains("\"LoiKhai\"", loi);
    }

    [Theory]
    [InlineData("1.0", true)]
    [InlineData("2", true)]
    [InlineData("true", true)]
    [InlineData("3", false)]
    [InlineData("false", false)]
    public void Enum_SoSanhSoVaLogic(string giaTri, bool hopLe)
    {
        var schema = Tien.Obj("""{"enum":[1,2,true]}""");
        Assert.Equal(hopLe, JsonSchemaValidator.KiemTra(schema, Tien.Js(giaTri)).Count == 0);
    }

    [Fact]
    public void MangVaDoiTuongLong_LoiGhiDungDuongDan()
    {
        var schema = Tien.Obj("""
            {"type":"object","properties":{"ds":{"type":"array","items":
              {"type":"object","properties":{"ma":{"type":"integer"}},"required":["ma"]}}}}
            """);
        var loi = JsonSchemaValidator.KiemTra(schema, Tien.Js("""{"ds":[{"ma":1},{"ma":"x"},{}]}"""));
        Assert.Equal(2, loi.Count);
        Assert.Contains("'ds[1].ma'", loi[0]);
        Assert.Contains("'ds[2].ma'", loi[1]);
    }

    [Fact]
    public void KieuDangMang_ChapNhanMotTrongCacKieu()
    {
        var schema = Tien.Obj("""{"type":["string","null"]}""");
        Assert.Empty(JsonSchemaValidator.KiemTra(schema, Tien.Js("null")));
        Assert.Empty(JsonSchemaValidator.KiemTra(schema, Tien.Js("\"a\"")));
        Assert.Contains("chuỗi hoặc null", Assert.Single(JsonSchemaValidator.KiemTra(schema, Tien.Js("1"))));
    }

    [Fact]
    public void GocKhongPhaiDoiTuong_BaoLoi() =>
        Assert.Contains("đối tượng JSON", Assert.Single(KiemTra("[]")));

    [Fact]
    public void NhieuLoi_DuocGomDayDu() =>
        Assert.Equal(3, KiemTra("""{"ten":"a","la":1}""").Count);
}
