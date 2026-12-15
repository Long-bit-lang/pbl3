using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Validators;

namespace HoSoMat.Tests.TangNghiepVu;

public class KiemTraTaiKhoanTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("ab")]
    [InlineData("tên_có_dấu")]
    [InlineData("co khoang trang")]
    [InlineData("a123456789a123456789a123456789a123456789a1234567890")]   // 51 ký tự
    public void TenDangNhap_KhongHopLe_BaoLoi(string? ten)
        => Assert.Throws<NghiepVuException>(() => KiemTraTaiKhoan.ChuanHoaTenDangNhap(ten));

    [Fact]
    public void TenDangNhap_CatKhoangTrangHaiDau()
        => Assert.Equal("Tham.tu_1", KiemTraTaiKhoan.ChuanHoaTenDangNhap("  Tham.tu_1 "));

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    [InlineData(72, true)]
    [InlineData(73, false)]
    public void MatKhau_DoDaiBien(int doDai, bool hopLe)
    {
        var loi = Record.Exception(() => KiemTraTaiKhoan.KiemTraMatKhau(new string('a', doDai)));

        Assert.Equal(hopLe, loi is null);
    }

    [Fact]
    public void XacNhanMatKhau_PhanBietHoaThuong()
        => Assert.Throws<NghiepVuException>(() => KiemTraTaiKhoan.KiemTraXacNhanMatKhau("Abc123", "abc123"));

    [Fact]
    public void HoTen_GopKhoangTrang_VaGioiHan100()
    {
        Assert.Equal("Nguyễn Văn A", KiemTraTaiKhoan.ChuanHoaHoTen("  Nguyễn   Văn  A "));
        Assert.Throws<NghiepVuException>(() => KiemTraTaiKhoan.ChuanHoaHoTen(new string('a', 101)));
        Assert.Throws<NghiepVuException>(() => KiemTraTaiKhoan.ChuanHoaHoTen(""));
    }

    [Theory]
    [InlineData("khong-co-a-cong")]
    [InlineData("a@b")]
    [InlineData("tên@mien.vn")]
    [InlineData("a b@mien.vn")]
    public void Email_KhongHopLe_BaoLoi(string email)
        => Assert.Throws<NghiepVuException>(() => KiemTraTaiKhoan.ChuanHoaEmail(email));

    [Fact]
    public void Email_RongLaNull_HopLeThiChuThuong()
    {
        Assert.Null(KiemTraTaiKhoan.ChuanHoaEmail("  "));
        Assert.Equal("a.b@mien.com.vn", KiemTraTaiKhoan.ChuanHoaEmail(" A.B@Mien.Com.VN "));
    }

    [Fact]
    public void VaiTro_ChuanHoaTenChuan_SaiThiBaoLoi()
    {
        Assert.Equal("BienKich", KiemTraTaiKhoan.ChuanHoaTenVaiTro(" bienkich "));
        Assert.Throws<NghiepVuException>(() => KiemTraTaiKhoan.ChuanHoaTenVaiTro("Admin"));
        Assert.Throws<NghiepVuException>(() => KiemTraTaiKhoan.ChuanHoaTenVaiTro(null));
    }
}
