using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Hồ sơ cá nhân (UC12): xem thông tin tài khoản, sửa họ tên/email, đổi mật khẩu.</summary>
public partial class HoSoCaNhanViewModel : ViewModelBase
{
    private readonly AuthService _authService;
    private readonly PhienLamViec _phien;

    public HoSoCaNhanViewModel(AuthService authService, PhienLamViec phien)
    {
        _authService = authService;
        _phien = phien;
    }

    public override string TieuDe => "Hồ sơ cá nhân";

    [ObservableProperty]
    private TaiKhoanDTO? _taiKhoan;

    [ObservableProperty]
    private string _hoTen = "";

    [ObservableProperty]
    private string _email = "";

    // Mật khẩu do code-behind gán từ PasswordBox (không binding, không thông báo thay đổi).
    public string MatKhauCu { get; set; } = "";
    public string MatKhauMoi { get; set; } = "";
    public string XacNhanMatKhau { get; set; } = "";

    /// <summary>Đổi mật khẩu xong: code-behind xóa trắng các ô mật khẩu.</summary>
    public event EventHandler? CanXoaMatKhau;

    public override Task KhiMoAsync(object? thamSo)
    {
        if (_phien.NguoiDung is { } nguoiDung) HienThi(nguoiDung);
        else ThongBaoLoi = "Bạn cần đăng nhập để xem hồ sơ.";
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task LuuHoSoAsync() => ChayAsync(async () =>
    {
        var email = string.IsNullOrWhiteSpace(Email) ? null : Email;
        HienThi(await _authService.CapNhatHoSoAsync(HoTen, email));
    }, "Đã cập nhật hồ sơ.");

    [RelayCommand]
    private async Task DoiMatKhauAsync()
    {
        var thanhCong = await ChayAsync(
            () => _authService.DoiMatKhauAsync(MatKhauCu, MatKhauMoi, XacNhanMatKhau),
            "Đổi mật khẩu thành công.");
        if (thanhCong) CanXoaMatKhau?.Invoke(this, EventArgs.Empty);
    }

    private void HienThi(TaiKhoanDTO taiKhoan)
    {
        TaiKhoan = taiKhoan;
        HoTen = taiKhoan.HoTen;
        Email = taiKhoan.Email ?? "";
    }
}
