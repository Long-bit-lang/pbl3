using HoSoMat.BLL.Services;
using HoSoMat.DTO;
using HoSoMat.Web.TroChoi;

namespace HoSoMat.Tests.TangWeb;

/// <summary>Chi tiết điểm ở trang kết quả: diễn giải điểm đã lưu (CongThucDiem) thành từng dòng.</summary>
public class ChiTietDiemTests
{
    private const string Tru = "−"; // dấu trừ của dòng phạt, không phải gạch nối

    private const string GhiChuTinhLai =
        "Chi tiết được tính lại theo dữ liệu hiện tại của vụ án nên có thể lệch với điểm đã lưu.";

    /// <summary>Kết quả như BLL trả: điểm lưu tính theo số phút chính xác, SoPhutChoi làm tròn 1 chữ số.</summary>
    private static KetQuaVuAnDTO TaoKetQua(bool dungHungThu, bool duManhMoi, int diemLapLuan, int soGoiY,
        double soPhutChinhXac) => new()
    {
        DungHungThu = dungHungThu,
        DuManhMoi = duManhMoi,
        DiemLapLuan = diemLapLuan,
        SoGoiYDaDung = soGoiY,
        SoPhutChoi = Math.Round(soPhutChinhXac, 1),
        Diem = CongThucDiem.Tinh(dungHungThu, duManhMoi, diemLapLuan, soGoiY, soPhutChinhXac)
    };

    [Fact]
    public void ThangDuManhMoi_NamDongDungThuTu_TongBangDiemDaLuu()
    {
        var ketQua = TaoKetQua(true, true, 80, 0, 12);

        var chiTiet = ChiTietDiem.Tinh(ketQua);

        Assert.Equal(new ChiTietDiem.Dong[]
        {
            new("Đúng hung thủ", "+500", false),
            new("Đủ manh mối quan trọng", "+200", false),
            new("Lập luận (80/100 × 3)", "+240", false),
            new("Phạt gợi ý (0 lần)", Tru + "0", false),
            new("Phạt thời gian (quá 30 phút, tối đa 200)", Tru + "0", false)
        }, chiTiet.CacDong);
        Assert.Equal(940, ketQua.Diem);
        Assert.Equal(940, chiTiet.Tong);
        Assert.Null(chiTiet.GhiChu);
    }

    [Fact]
    public void Thua_ThieuManhMoi_HaiDongDauCong0()
    {
        var chiTiet = ChiTietDiem.Tinh(TaoKetQua(false, false, 40, 0, 20));

        Assert.Equal(new[] { "+0", "+0", "+120", Tru + "0", Tru + "0" }, chiTiet.CacDong.Select(d => d.GiaTri));
        Assert.Equal(120, chiTiet.Tong);
        Assert.Null(chiTiet.GhiChu);
    }

    [Fact]
    public void DungGoiY_DongPhatGoiYTruTheoSoLan()
    {
        var chiTiet = ChiTietDiem.Tinh(TaoKetQua(true, true, 50, 2, 10));

        Assert.Equal(new ChiTietDiem.Dong("Phạt gợi ý (2 lần)", Tru + "100", true), chiTiet.CacDong[3]);
        Assert.Equal(750, chiTiet.Tong); // 500 + 200 + 150 − 100
        Assert.Null(chiTiet.GhiChu);
    }

    [Fact]
    public void PhatThoiGian_ChiTinhPhutTronVenVuotNguong()
    {
        var chiTiet = ChiTietDiem.Tinh(TaoKetQua(true, true, 0, 0, 40.5));

        Assert.Equal(new ChiTietDiem.Dong("Phạt thời gian (quá 30 phút, tối đa 200)", Tru + "20", true),
            chiTiet.CacDong[4]);
        Assert.Equal(680, chiTiet.Tong);
        Assert.Null(chiTiet.GhiChu);
    }

    [Theory]
    [InlineData(40.96, 20)]   // làm tròn thành 41 phút: tính lại ra 22
    [InlineData(30.96, 0)]    // 31 phút: tính lại ra 2
    [InlineData(129.96, 198)] // 130 phút: tính lại ra 200
    public void PhatThoiGian_LechMotPhutDoLamTron_TheoDiemDaLuu(double soPhutChinhXac, int phatMongDoi)
    {
        var ketQua = TaoKetQua(true, true, 60, 1, soPhutChinhXac);

        var chiTiet = ChiTietDiem.Tinh(ketQua);

        Assert.Equal(Tru + phatMongDoi, chiTiet.CacDong[4].GiaTri);
        Assert.Equal(phatMongDoi > 0, chiTiet.CacDong[4].LaPhat);
        Assert.Equal(ketQua.Diem, chiTiet.Tong);
        Assert.Null(chiTiet.GhiChu);
    }

    [Fact]
    public void PhatThoiGian_KhongVuotMucToiDa()
    {
        var ketQua = TaoKetQua(true, true, 0, 0, 24 * 60); // "Tiếp tục" sau một ngày

        var chiTiet = ChiTietDiem.Tinh(ketQua);

        Assert.Equal(Tru + LuatChoi.PhatThoiGianToiDa, chiTiet.CacDong[4].GiaTri);
        Assert.Equal(ketQua.Diem, chiTiet.Tong);
        Assert.Null(chiTiet.GhiChu);
    }

    [Theory]
    [InlineData(10, 3, 20, -120)]  // 30 − 150
    [InlineData(0, 0, 24 * 60, -200)] // chỉ còn phạt thời gian tối đa
    public void TongAm_DiemLuuBang0_GhiChuKhongXuongDuoi0(int diemLapLuan, int soGoiY, double soPhut, int tong)
    {
        var ketQua = TaoKetQua(false, false, diemLapLuan, soGoiY, soPhut);

        var chiTiet = ChiTietDiem.Tinh(ketQua);

        Assert.Equal(0, ketQua.Diem);
        Assert.Equal(tong, chiTiet.Tong);
        Assert.Equal("Điểm không xuống dưới 0.", chiTiet.GhiChu);
    }

    [Fact]
    public void DuLieuVuAnDoiSauKhiCham_GhiChuTinhLai()
    {
        // Lúc chấm còn thiếu manh mối bắt buộc; manh mối của vụ án được sửa sau đó nên giờ tính lại là đủ.
        var ketQua = TaoKetQua(true, false, 50, 0, 10);
        ketQua.DuManhMoi = true;

        var chiTiet = ChiTietDiem.Tinh(ketQua);

        Assert.Equal(650, ketQua.Diem);
        Assert.Equal(850, chiTiet.Tong);
        Assert.Equal(GhiChuTinhLai, chiTiet.GhiChu);
    }
}
