using HoSoMat.Web.Components.Chung;

namespace HoSoMat.Tests.TangWeb;

/// <summary>Hộp thoại dùng chung: mỗi nút chỉ trả lời hộp đã vẽ ra nó.</summary>
public class HopThoaiTests
{
    // Bấm đúp "Đồng ý" qua mạng chậm: lần bấm thứ hai tới máy chủ sau khi luồng đã mở hộp kế tiếp (cùng nội dung, vd hai
    // lần "Chưa lưu" liên tiếp). Nó không được trả lời hộp mới thay người dùng.
    [Fact]
    public async Task TraLoi_LanBamThuHaiCuaHopDaDong_KhongTraLoiHopKeTiep()
    {
        var hopThoai = new HopThoai();
        var hoiDau = hopThoai.XacNhanAsync("Bỏ các thay đổi?", "Chưa lưu");
        var hopDau = hopThoai.CauHoi!;
        hopThoai.TraLoi(hopDau, "");
        Assert.True(await hoiDau);

        var hoiSau = hopThoai.XacNhanAsync("Bỏ các thay đổi?", "Chưa lưu");
        var hopSau = hopThoai.CauHoi!;
        Assert.NotSame(hopDau, hopSau);
        hopThoai.TraLoi(hopDau, "");
        Assert.False(hoiSau.IsCompleted);
        Assert.Same(hopSau, hopThoai.CauHoi);

        hopThoai.TraLoi(hopSau, null);
        Assert.False(await hoiSau);
        Assert.Null(hopThoai.CauHoi);
    }

    [Fact]
    public async Task NhapChuoi_DongY_TraChuDaNhap_HopMoiThayChoHopCuLaHuy()
    {
        var hopThoai = new HopThoai();
        var hoiCu = hopThoai.NhapChuoiAsync("Lý do", "Từ chối bản nháp");
        var hoiMoi = hopThoai.NhapChuoiAsync("Lý do", "Từ chối bản nháp", "Thiếu manh mối");
        Assert.Null(await hoiCu);
        Assert.Equal("Thiếu manh mối", hopThoai.CauHoi!.GiaTriMacDinh);

        hopThoai.TraLoi(hopThoai.CauHoi, "");
        Assert.Equal("", await hoiMoi);
    }

    // Ô mật khẩu luôn một dòng (khung vẽ <input type=password autocomplete=new-password> chỉ cho ô một dòng).
    [Fact]
    public async Task NhapChuoi_LaMatKhau_LuonMotDong_TraMatKhauDaNhap()
    {
        var hopThoai = new HopThoai();
        var hoi = hopThoai.NhapChuoiAsync("Mật khẩu mới", "Đặt lại mật khẩu", nhieuDong: true, doDaiToiDa: 72,
            laMatKhau: true);
        var cauHoi = hopThoai.CauHoi!;
        Assert.True(cauHoi.LaMatKhau);
        Assert.False(cauHoi.NhieuDong);
        Assert.Equal(72, cauHoi.DoDaiToiDa);

        hopThoai.TraLoi(cauHoi, "MatKhau@123");
        Assert.Equal("MatKhau@123", await hoi);
    }
}
