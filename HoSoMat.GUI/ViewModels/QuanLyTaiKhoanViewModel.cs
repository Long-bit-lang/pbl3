using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;
using HoSoMat.GUI.Converters;
using HoSoMat.GUI.Services;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Quản trị viên: tìm, tạo, khóa/mở khóa, đặt lại mật khẩu và đổi vai trò tài khoản (UC18).</summary>
public partial class QuanLyTaiKhoanViewModel : ViewModelBase
{
    private readonly AdminService _admin;
    private readonly IHopThoai _hopThoai;
    private int _lanTim;   // bỏ kết quả của lần tìm cũ khi đã có lần tìm mới hơn

    public QuanLyTaiKhoanViewModel(AdminService admin, IHopThoai hopThoai)
    {
        _admin = admin;
        _hopThoai = hopThoai;
        DsVaiTro = VaiTroTen.TatCa
            .Select(v => new KeyValuePair<string, string>(v, MaSangChuConverter.Doi(v)))
            .ToList();
        DsLocVaiTro = DsVaiTro.Prepend(new KeyValuePair<string, string>("", "Tất cả vai trò")).ToList();
    }

    public override string TieuDe => "Quản lý tài khoản";

    /// <summary>Khóa: mã vai trò; giá trị: chữ hiển thị.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> DsVaiTro { get; }
    public IReadOnlyList<KeyValuePair<string, string>> DsLocVaiTro { get; }

    public ObservableCollection<QuanLyTaiKhoanDong> DsTaiKhoan { get; } = new();

    [ObservableProperty]
    private string _tuKhoa = "";

    [ObservableProperty]
    private string _locVaiTro = "";

    [ObservableProperty]
    private bool _khongCoKetQua;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(KhoaCommand), nameof(MoKhoaCommand), nameof(DatLaiMatKhauCommand),
        nameof(DoiVaiTroCommand))]
    private QuanLyTaiKhoanDong? _chon;

    /// <summary>Vai trò đang chọn trong ô "Đổi vai trò".</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DoiVaiTroCommand))]
    private string? _vaiTroMoi;

    // ----- Form tạo tài khoản -----

    [ObservableProperty]
    private bool _dangTao;

    [ObservableProperty]
    private string _tenDangNhapMoi = "";

    [ObservableProperty]
    private string _hoTenMoi = "";

    [ObservableProperty]
    private string _emailMoi = "";

    [ObservableProperty]
    private string _vaiTroTao = VaiTroTen.NguoiChoi;

    // PasswordBox không binding được: code-behind gán vào đây.
    public string MatKhauMoi { get; set; } = "";
    public string XacNhanMatKhauMoi { get; set; } = "";

    partial void OnChonChanged(QuanLyTaiKhoanDong? value) => VaiTroMoi = value?.Tk.TenVaiTro;

    partial void OnLocVaiTroChanged(string value) => _ = TimAsync();

    public override Task KhiMoAsync(object? thamSo) => TimAsync();

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task TimAsync() => ChayAsync(() => TaiAsync(Chon?.Tk.MaTaiKhoan));

    private async Task TaiAsync(int? maCanChon)
    {
        int lan = ++_lanTim;
        KhongCoKetQua = false;
        var ds = await _admin.TimTaiKhoanAsync(TuKhoa, LocVaiTro);
        if (lan != _lanTim) return;

        DsTaiKhoan.Clear();
        foreach (var tk in ds) DsTaiKhoan.Add(new QuanLyTaiKhoanDong(tk));
        Chon = DsTaiKhoan.FirstOrDefault(d => d.Tk.MaTaiKhoan == maCanChon);
        KhongCoKetQua = DsTaiKhoan.Count == 0;
    }

    private bool CoTheKhoa() => Chon?.Tk.TrangThai == true;

    private bool CoTheMoKhoa() => Chon is { } d && (!d.Tk.TrangThai || d.KhoaTamDen is not null);

    private bool CoChonTaiKhoan() => Chon is not null;

    private bool CoTheDoiVaiTro()
        => Chon is not null && !string.IsNullOrEmpty(VaiTroMoi) && VaiTroMoi != Chon.Tk.TenVaiTro;

    [RelayCommand(CanExecute = nameof(CoTheKhoa))]
    private async Task KhoaAsync()
    {
        var tk = Chon!.Tk;
        if (!_hopThoai.XacNhan(
                $"Khóa tài khoản \"{tk.TenDangNhap}\"? Người này sẽ không đăng nhập được cho tới khi được mở khóa.",
                "Khóa tài khoản")) return;
        await ThucHienAsync(() => _admin.KhoaTaiKhoanAsync(tk.MaTaiKhoan), $"Đã khóa tài khoản \"{tk.TenDangNhap}\".");
    }

    [RelayCommand(CanExecute = nameof(CoTheMoKhoa))]
    private async Task MoKhoaAsync()
    {
        var tk = Chon!.Tk;
        if (!_hopThoai.XacNhan($"Mở khóa tài khoản \"{tk.TenDangNhap}\"?", "Mở khóa tài khoản")) return;
        await ThucHienAsync(() => _admin.MoKhoaTaiKhoanAsync(tk.MaTaiKhoan),
            $"Đã mở khóa tài khoản \"{tk.TenDangNhap}\".");
    }

    [RelayCommand(CanExecute = nameof(CoChonTaiKhoan))]
    private async Task DatLaiMatKhauAsync()
    {
        var tk = Chon!.Tk;
        var matKhau = _hopThoai.NhapChuoi($"Mật khẩu mới cho tài khoản \"{tk.TenDangNhap}\":",
            "Đặt lại mật khẩu", laMatKhau: true);
        if (matKhau is null) return;
        var nhapLai = _hopThoai.NhapChuoi(
            "Nhập lại mật khẩu mới để xác nhận. Mật khẩu cũ sẽ không dùng được nữa.",
            "Xác nhận đặt lại mật khẩu", laMatKhau: true);
        if (nhapLai is null) return;
        if (nhapLai != matKhau)
        {
            _hopThoai.Loi("Hai lần nhập mật khẩu không khớp. Mật khẩu chưa được thay đổi.");
            return;
        }

        await ThucHienAsync(() => _admin.DatLaiMatKhauAsync(tk.MaTaiKhoan, matKhau),
            $"Đã đặt lại mật khẩu cho \"{tk.TenDangNhap}\".");
    }

    [RelayCommand(CanExecute = nameof(CoTheDoiVaiTro))]
    private async Task DoiVaiTroAsync()
    {
        var tk = Chon!.Tk;
        var vaiTro = VaiTroMoi!;
        var tenVaiTro = MaSangChuConverter.Doi(vaiTro);
        if (!_hopThoai.XacNhan(
                $"Đổi vai trò của \"{tk.TenDangNhap}\" từ \"{MaSangChuConverter.Doi(tk.TenVaiTro)}\" sang \"{tenVaiTro}\"?",
                "Đổi vai trò")) return;
        await ThucHienAsync(() => _admin.DoiVaiTroAsync(tk.MaTaiKhoan, vaiTro),
            $"Đã đổi vai trò của \"{tk.TenDangNhap}\" thành \"{tenVaiTro}\".");
    }

    /// <summary>Chạy một thao tác trên tài khoản rồi tải lại bảng, giữ nguyên dòng đang chọn.</summary>
    private Task ThucHienAsync(Func<Task<TaiKhoanDTO>> viec, string thongBao) => ChayAsync(async () =>
    {
        var ketQua = await viec();
        await TaiAsync(ketQua.MaTaiKhoan);
    }, thongBao);

    [RelayCommand]
    private void MoFormTao()
    {
        ThongBaoLoi = null;
        ThongBao = null;
        TenDangNhapMoi = HoTenMoi = EmailMoi = "";
        VaiTroTao = VaiTroTen.NguoiChoi;
        DangTao = true;   // View xóa hai ô mật khẩu khi form hiện ra
    }

    [RelayCommand]
    private void HuyTao()
    {
        ThongBaoLoi = null;
        DangTao = false;
    }

    [RelayCommand]
    private Task TaoAsync() => ChayAsync(async () =>
    {
        if (MatKhauMoi != XacNhanMatKhauMoi)
            throw new NghiepVuException("Mật khẩu nhập lại không khớp.");

        var tk = await _admin.TaoTaiKhoanAsync(new TaoTaiKhoanDTO
        {
            TenDangNhap = TenDangNhapMoi,
            MatKhau = MatKhauMoi,
            HoTen = HoTenMoi,
            Email = EmailMoi,
            TenVaiTro = VaiTroTao,
        });
        DangTao = false;
        ThongBao = $"Đã tạo tài khoản \"{tk.TenDangNhap}\".";
        TuKhoa = "";       // bỏ bộ lọc để tài khoản mới chắc chắn hiện trong bảng
        LocVaiTro = "";
        await TaiAsync(tk.MaTaiKhoan);
    });
}
