using HoSoMat.BLL.Services;

namespace HoSoMat.Tests.TangNghiepVu;

public class CongThucDiemTests
{
    [Theory]
    [InlineData(true, true, 0, 0, 30, 700)]          // TC15: đúng hung thủ + đủ manh mối
    [InlineData(true, true, 100, 0, 5, 1000)]
    [InlineData(true, false, 80, 0, 10, 740)]
    [InlineData(false, true, 50, 0, 10, 350)]
    [InlineData(true, true, 80, 2, 10, 840)]         // mỗi gợi ý trừ 50
    [InlineData(true, true, 0, 0, 30.9, 700)]        // chỉ phạt phút trọn vẹn
    [InlineData(true, true, 0, 0, 31, 698)]
    [InlineData(true, true, 0, 0, 40.5, 680)]
    [InlineData(true, true, 0, 0, 129, 502)]         // phạt thời gian tối đa 200
    [InlineData(true, true, 0, 0, 130, 500)]
    [InlineData(true, true, 0, 0, 1440, 500)]        // "Tiếp tục" sau một ngày
    [InlineData(false, false, 0, 3, 100, 0)]         // không âm
    [InlineData(false, false, 150, 0, 0, 300)]       // kẹp điểm lập luận
    [InlineData(false, false, -5, -2, -10, 0)]
    public void Tinh_TheoCongThucBaoCao(bool dung, bool du, int lapLuan, int goiY, double phut, int mongDoi)
        => Assert.Equal(mongDoi, CongThucDiem.Tinh(dung, du, lapLuan, goiY, phut));

    [Fact]
    public void Tinh_SoPhutNaN_CoiNhu0()
        => Assert.Equal(700, CongThucDiem.Tinh(true, true, 0, 0, double.NaN));

    private static readonly string[] BaManhMoi =
        { "Tách trà còn cặn thuốc ngủ", "Biên nhận chuyển tiền", "Lời khai của Trang về khay trà" };

    [Theory]
    [InlineData("", 0)]
    [InlineData("Tách trà còn thuốc ngủ.", 33)]
    [InlineData("Tách trà có thuốc ngủ và biên nhận chuyển tiền.", 67)]
    [InlineData("Tách trà thuốc ngủ, biên nhận chuyển tiền, lời khai của Trang về khay trà.", 100)]
    public void TinhDiemLapLuanDuPhong_TheoTiLeManhMoiDuocNhacToi(string lapLuan, int mongDoi)
        => Assert.Equal(mongDoi, CongThucDiem.TinhDiemLapLuanDuPhong(lapLuan, BaManhMoi));

    [Fact]
    public void TinhDiemLapLuanDuPhong_KhongCoManhMoiBatBuoc_Tra0()
        => Assert.Equal(0, CongThucDiem.TinhDiemLapLuanDuPhong("gì đó", Array.Empty<string>()));
}
