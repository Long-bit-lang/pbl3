using System.Text.Json.Nodes;
using HoSoMat.AI.Tools;
using HoSoMat.Tests.TangAI.HoTro;

namespace HoSoMat.Tests.TangAI;

public class ToolRegistryTests
{
    [Theory]
    [InlineData("tra_cuu")]
    [InlineData("TRA_CUU")]
    [InlineData("  Tra_Cuu  ")]
    public void Tim_KhongPhanBietHoaThuongVaKhoangTrang(string ten)
    {
        var congCu = new CongCuGia("tra_cuu");
        Assert.Same(congCu, new ToolRegistry(new[] { congCu }).Tim(ten));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("khong_co")]
    public void Tim_KhongCo_TraNull(string? ten) =>
        Assert.Null(new ToolRegistry(new[] { new CongCuGia("tra_cuu") }).Tim(ten!));

    [Fact]
    public void TrungTenCongCu_NemArgumentException() =>
        Assert.Throws<ArgumentException>(() => new ToolRegistry(new ITool[] { new CongCuGia("a"), new CongCuGia("A") }));

    [Fact]
    public void DanhSachTen_GiuThuTu_VaNullThiRong()
    {
        var registry = new ToolRegistry(new ITool[] { new CongCuGia("b"), new CongCuGia("a") });
        Assert.Equal(new[] { "b", "a" }, registry.DanhSachTen);
        Assert.Equal(2, registry.SoLuong);
        Assert.Equal(0, new ToolRegistry(null!).SoLuong);
    }

    [Fact]
    public void SchemaGuiMoHinh_ChuyenRangBuocThanhMoTa_KeCaThamSoLong()
    {
        var goc = Tien.Obj("""
            {"type":"object","properties":{
              "a":{"type":"integer","description":"Mức","minimum":-10,"maximum":10},
              "b":{"type":"string","maxLength":200},
              "c":{"type":"integer","minimum":1},
              "d":{"type":"array","items":{"type":"integer","maximum":5}},
              "maximum":{"type":"string","minLength":2}}}
            """);
        var ban = ToolRegistry.TaoSchemaGuiMoHinh(goc);
        var p = ban["properties"]!;

        Assert.Equal("Mức (từ -10 đến 10)", (string?)p["a"]!["description"]);
        Assert.Equal("(tối đa 200 ký tự)", (string?)p["b"]!["description"]);
        Assert.Equal("(tối thiểu 1)", (string?)p["c"]!["description"]);
        Assert.Equal("(tối đa 5)", (string?)p["d"]!["items"]!["description"]);
        // Tham số tên "maximum" không được xóa nhầm
        Assert.Equal("(ít nhất 2 ký tự)", (string?)p["maximum"]!["description"]);
        Assert.Null(p["a"]!["minimum"]);
        Assert.Null(p["a"]!["maximum"]);
        Assert.Null(p["b"]!["maxLength"]);
        // Schema gốc (dùng để kiểm tra thật) không đổi
        Assert.Equal(-10, (int?)goc["properties"]!["a"]!["minimum"]);
    }

    [Fact]
    public void LayDinhNghia_MoiLanMotBanSaoMoi()
    {
        var registry = new ToolRegistry(new[] { new CongCuGia("a") });
        var lan1 = registry.LayDinhNghia()[0];
        lan1.InputSchema["type"] = "string";
        var lan2 = registry.LayDinhNghia()[0];

        Assert.Equal("a", lan2.Ten);
        Assert.Equal("Công cụ giả", lan2.MoTa);
        Assert.Equal("object", (string?)lan2.InputSchema["type"]);
    }
}
