using System.Net;
using HoSoMat.BLL.Exceptions;
using HoSoMat.DAL.Seed;
using HoSoMat.DTO;
using HoSoMat.Web.Components.Pages.QuanTri;

namespace HoSoMat.Tests.TangWeb;

/// <summary>Trang Cấu hình AI: chỉ quản trị viên mở được; đọc ô số; model đặt sẵn khi đổi nhà cung cấp.</summary>
public class CauHinhAITests
{
    private const string TrangCauHinhAI = "/quan-tri/cau-hinh-ai";

    [Fact]
    public async Task ChuaDangNhap_ChuyenDenDangNhapKemDiaChiQuayLai()
    {
        await using var app = new UngDungWebThu();

        var dich = (await app.TaoTrinhDuyet().GetAsync(TrangCauHinhAI)).DichChuyenHuong();

        Assert.Equal("/tai-khoan/dang-nhap", dich?.AbsolutePath);
        Assert.Equal("?ReturnUrl=%2Fquan-tri%2Fcau-hinh-ai", dich?.Query);
    }

    [Theory]
    [InlineData(DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi)]
    [InlineData(DuLieuMau.TenDangNhapBienKich, DuLieuMau.MatKhauBienKich)]
    public async Task KhongPhaiQuanTri_BiChuyenVeSanh(string tenDangNhap, string matKhau)
    {
        await using var app = new UngDungWebThu();
        var trinhDuyet = app.TaoTrinhDuyet();
        Assert.True((await trinhDuyet.DangNhapAsync(tenDangNhap, matKhau)).DatCookie(TrinhDuyetThu.CookieDangNhap));

        var dich = (await trinhDuyet.GetAsync(TrangCauHinhAI)).DichChuyenHuong();

        Assert.Equal("/", dich?.AbsolutePath);
    }

    [Fact]
    public async Task QuanTri_MoDuocTrang()
    {
        await using var app = new UngDungWebThu();
        var trinhDuyet = app.TaoTrinhDuyet();
        Assert.True((await trinhDuyet.DangNhapAsync(DuLieuMau.TenDangNhapQuanTri, DuLieuMau.MatKhauQuanTri))
            .DatCookie(TrinhDuyetThu.CookieDangNhap));

        var phanHoi = await trinhDuyet.GetAsync(TrangCauHinhAI);

        Assert.Equal(HttpStatusCode.OK, phanHoi.StatusCode);
        Assert.Contains("<!--Blazor:", await phanHoi.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("1500", 1500)]
    [InlineData(" 301 ", 301)]
    [InlineData("-1", -1)] // số âm vẫn đọc được: BLL báo lỗi bằng câu của nó
    public void DocSo_SoNguyen_TraVeSo(string chuoi, int mong)
        => Assert.Equal(mong, CauHinhAIThe.DocSo(chuoi, "Số token tối đa"));

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1.5")]
    [InlineData("1,000")]
    [InlineData("99999999999")] // vượt quá int
    public void DocSo_KhongPhaiSoNguyen_BaoLoiTheoTenTruong(string chuoi)
    {
        var loi = Assert.Throws<NghiepVuException>(() => CauHinhAIThe.DocSo(chuoi, "Thời gian chờ"));

        Assert.Equal("Thời gian chờ phải là số nguyên.", loi.Message);
    }

    [Theory]
    [InlineData(NhaCungCapAI.Ollama, LoaiAgent.NPC, "qwen3:8b")]
    [InlineData(NhaCungCapAI.Ollama, LoaiAgent.TroLy, "qwen3:8b")]
    [InlineData(NhaCungCapAI.Ollama, LoaiAgent.ThamPhan, "qwen3:8b")]
    [InlineData(NhaCungCapAI.Ollama, LoaiAgent.BienKich, "qwen3:8b")]
    [InlineData(NhaCungCapAI.Claude, LoaiAgent.NPC, "claude-haiku-5-5")]
    [InlineData(NhaCungCapAI.Claude, LoaiAgent.TroLy, "claude-haiku-5-5")]
    [InlineData(NhaCungCapAI.Claude, LoaiAgent.ThamPhan, "claude-opus-5-5")]
    [InlineData(NhaCungCapAI.Claude, LoaiAgent.BienKich, "claude-opus-5-5")]
    public void ModelMacDinh_TheoNhaCungCapVaLoaiAgent(string nhaCungCap, string loaiAgent, string mong)
        => Assert.Equal(mong, CauHinhAIThe.ModelMacDinh(nhaCungCap, loaiAgent));
}
