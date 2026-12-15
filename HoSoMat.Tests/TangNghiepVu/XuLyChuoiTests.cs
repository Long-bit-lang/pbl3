using HoSoMat.BLL.Services;

namespace HoSoMat.Tests.TangNghiepVu;

public class XuLyChuoiTests
{
    [Fact]
    public void BoDau_BoCaDauVaChuD()
    {
        Assert.Equal("Toi qua o dau, Dong?", XuLyChuoi.BoDau("Tối qua ở đâu, Đông?"));
        Assert.Equal("", XuLyChuoi.BoDau(null));
    }

    [Fact]
    public void ChuanHoa_ChuThuongVaGopKhoangTrang()
        => Assert.Equal("trà còn cặn", XuLyChuoi.ChuanHoa("  Trà \t CÒN \n cặn  "));

    [Fact]
    public void TachTu_TachRoiSoVaChu_BoDauCau()
        => Assert.Equal(new[] { "lúc", "21", "h", "15", "nhé" }, XuLyChuoi.TachTu("Lúc 21h15, nhé!"));

    [Fact]
    public void TachTuKhoa_GiuTuToiChiThoiGian_BoDaiTuToi()
    {
        // "tối" (buổi tối) phải giữ, "tôi" (đại từ) bị lọc TRƯỚC khi bỏ dấu.
        Assert.Equal(new[] { "toi", "qua" }, XuLyChuoi.TachTuKhoa("Tối qua tôi", boDau: true));
    }

    [Theory]
    [InlineData("Lộc bỏ thuốc ngủ vào trà", true)]
    [InlineData("loc bo thuoc ngu vao tra", true)]
    [InlineData("Lộc lấy tiền trong két", false)]
    [InlineData("", false)]
    public void CoNhacToi_CanItNhatMotNuaTuKhoa(string lapLuan, bool mongDoi)
        => Assert.Equal(mongDoi, XuLyChuoi.CoNhacToi(lapLuan, "Tách trà còn cặn thuốc ngủ"));

    [Theory]
    [InlineData("Chào anh", true)]
    [InlineData("xin chao", true)]
    [InlineData("Hello", true)]
    [InlineData("Hi anh", true)]
    [InlineData("Alo", true)]
    [InlineData("Tối qua anh ở đâu?", false)]
    public void LaLoiChao_NhanDienLoiChao(string cau, bool mongDoi)
        => Assert.Equal(mongDoi, XuLyChuoi.LaLoiChao(cau));

    [Theory]
    [InlineData("Tối đó anh có ăn cháo không?")]
    [InlineData("Cái chảo trong bếp là của ai?")]
    [InlineData("Tôi hi vọng anh nói thật.")]
    public void LaLoiChao_CauHoiThat_KhongPhaiLoiChao(string cau)
        => Assert.False(XuLyChuoi.LaLoiChao(cau));

    [Theory]
    [InlineData("abcdef", 10, "abcdef")]
    [InlineData("abcdef", 4, "abc…")]
    [InlineData("abcdef", 1, "…")]
    [InlineData("abcdef", 0, "")]
    public void CatNgan_KhongVuotDoDaiToiDa(string vanBan, int toiDa, string mongDoi)
        => Assert.Equal(mongDoi, XuLyChuoi.CatNgan(vanBan, toiDa));
}
