using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Đăng nhập (UC02) và đăng ký (UC01) trên cùng một màn hình.</summary>
public partial class DangNhapViewModel : ViewModelBase
{
    private readonly AuthService _authService;

    public DangNhapViewModel(AuthService authService) => _authService = authService;

    public override string TieuDe => "Đăng nhập";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieuDeForm), nameof(NhanNutGui), nameof(NhanNutChuyen))]
    private bool _laDangKy;

    [ObservableProperty]
    private string _tenDangNhap = "";

    [ObservableProperty]
    private string _hoTen = "";

    [ObservableProperty]
    private string _email = "";

    // Mật khẩu do code-behind gán từ PasswordBox (không binding, không thông báo thay đổi).
    public string MatKhau { get; set; } = "";
    public string XacNhanMatKhau { get; set; } = "";

    public string TieuDeForm => LaDangKy ? "Tạo tài khoản thám tử" : "Đăng nhập";
    public string NhanNutGui => LaDangKy ? "Đăng ký" : "Đăng nhập";
    public string NhanNutChuyen => LaDangKy ? "Đã có tài khoản? Đăng nhập" : "Chưa có tài khoản? Đăng ký";

    /// <summary>Nút chính (và phím Enter): đăng nhập hoặc đăng ký tùy chế độ.</summary>
    [RelayCommand]
    private Task GuiAsync() => LaDangKy ? DangKyAsync() : DangNhapAsync();

    [RelayCommand]
    private void ChuyenCheDo()
    {
        ThongBaoLoi = null;
        ThongBao = null;
        LaDangKy = !LaDangKy;
    }

    // Đăng nhập thành công: PhienLamViec phát sự kiện, MainViewModel tự dựng menu và chuyển màn hình.
    private Task DangNhapAsync() => ChayAsync(() => _authService.DangNhapAsync(TenDangNhap, MatKhau));

    private async Task DangKyAsync()
    {
        var thanhCong = await ChayAsync(() => _authService.DangKyAsync(new DangKyDTO
        {
            TenDangNhap = TenDangNhap,
            MatKhau = MatKhau,
            XacNhanMatKhau = XacNhanMatKhau,
            HoTen = HoTen,
            Email = string.IsNullOrWhiteSpace(Email) ? null : Email,
        }));
        if (!thanhCong) return;

        LaDangKy = false;   // code-behind xóa các ô mật khẩu
        HoTen = "";
        Email = "";
        ThongBao = "Đăng ký thành công. Mời bạn đăng nhập.";
    }
}
