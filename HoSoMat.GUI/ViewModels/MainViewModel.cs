using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HoSoMat.BLL.Services;
using HoSoMat.DAL;
using HoSoMat.DTO;
using HoSoMat.GUI.Converters;
using HoSoMat.GUI.Services;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Vỏ ứng dụng: khởi động CSDL, menu theo vai trò, thanh trên và màn hình đang hiển thị.</summary>
public partial class MainViewModel : ObservableObject
{
    private readonly PhienLamViec _phien;
    private readonly IDieuHuong _dieuHuong;
    private readonly AuthService _authService;
    private readonly IHopThoai _hopThoai;
    private readonly IDbContextFactory<HoSoMatDbContext> _dbFactory;

    public MainViewModel(PhienLamViec phien, IDieuHuong dieuHuong, AuthService authService, IHopThoai hopThoai,
        IDbContextFactory<HoSoMatDbContext> dbFactory)
    {
        _phien = phien;
        _dieuHuong = dieuHuong;
        _authService = authService;
        _hopThoai = hopThoai;
        _dbFactory = dbFactory;

        _dieuHuong.ManHinhThayDoi += (_, _) => CapNhatManHinh();
        _phien.NguoiDungThayDoi += (_, _) => TrenLuongGiaoDien(CapNhatNguoiDung);
    }

    [ObservableProperty]
    private ViewModelBase? _manHinhHienTai;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DaDangNhap), nameof(TenVaiTroHienThi))]
    private TaiKhoanDTO? _nguoiDung;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HienLopPhu))]
    private bool _dangKhoiDong = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HienLopPhu))]
    private string? _loiKhoiDong;

    public ObservableCollection<MucMenu> DsMenu { get; } = new();

    public bool DaDangNhap => NguoiDung is not null;
    public string TenVaiTroHienThi => MaSangChuConverter.Doi(NguoiDung?.TenVaiTro);
    public bool CoTheQuayLai => _dieuHuong.CoTheQuayLai;
    public bool HienLopPhu => DangKhoiDong || LoiKhoiDong is not null;

    /// <summary>Tạo/nâng cấp CSDL và nạp dữ liệu mẫu rồi mở màn hình đăng nhập.</summary>
    public async Task KhoiDongAsync()
    {
        LoiKhoiDong = null;
        DangKhoiDong = true;
        try
        {
            // Chạy ngoài luồng giao diện vì lần mở kết nối đầu tiên có thể chặn khá lâu.
            await Task.Run(() => HoSoMatDbInitializer.KhoiTaoAsync(_dbFactory));
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            LoiKhoiDong = ex.GetBaseException().Message;
            return;
        }
        finally
        {
            DangKhoiDong = false;
        }

        await _dieuHuong.DiToiAsync<DangNhapViewModel>();
    }

    /// <summary>Gọi khi đóng cửa sổ để màn hình hiện tại lưu dữ liệu, dừng timer.</summary>
    public void KhiDongUngDung()
    {
        try { ManHinhHienTai?.KhiRoi(); }
        catch (Exception ex) { Debug.WriteLine(ex); }
    }

    /// <summary>Màn hình đang mở có cho phép rời đi không (có thể hỏi người dùng).</summary>
    public bool CoTheRoiManHinh() => ManHinhHienTai?.CoTheRoi() != false;

    [RelayCommand]
    private Task ThuLaiAsync() => KhoiDongAsync();

    [RelayCommand]
    private void Thoat() => Application.Current.Shutdown();

    // Cho phép chạy đồng thời để menu không bị khóa trong lúc màn hình vừa chọn đang tải dữ liệu.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ChonMenuAsync(MucMenu? muc)
    {
        if (muc is null || !CoTheRoiManHinh()) return;
        _dieuHuong.XoaLichSu();
        await _dieuHuong.DiToiAsync(muc.KieuViewModel);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task QuayLaiAsync() => CoTheRoiManHinh() ? _dieuHuong.QuayLaiAsync() : Task.CompletedTask;

    [RelayCommand]
    private void DangXuat()
    {
        if (_hopThoai.XacNhan("Bạn muốn đăng xuất khỏi hệ thống?", "Đăng xuất") && CoTheRoiManHinh())
            _authService.DangXuat();   // sự kiện NguoiDungThayDoi sẽ đưa về màn hình đăng nhập
    }

    [RelayCommand]
    private void XoaLoi()
    {
        if (ManHinhHienTai is not null) ManHinhHienTai.ThongBaoLoi = null;
    }

    [RelayCommand]
    private void XoaThongBao()
    {
        if (ManHinhHienTai is not null) ManHinhHienTai.ThongBao = null;
    }

    private void CapNhatManHinh()
    {
        ManHinhHienTai = _dieuHuong.ManHinhHienTai;
        OnPropertyChanged(nameof(CoTheQuayLai));

        // Màn hình con (không có trong menu) giữ nguyên mục đang chọn.
        var kieu = ManHinhHienTai?.GetType();
        if (!DsMenu.Any(m => m.KieuViewModel == kieu)) return;
        foreach (var muc in DsMenu)
            muc.DangChon = muc.KieuViewModel == kieu;
    }

    private void CapNhatNguoiDung()
    {
        var cu = NguoiDung;
        var moi = _phien.NguoiDung;
        NguoiDung = moi;

        if (moi is null)   // đăng xuất
        {
            DsMenu.Clear();
            _dieuHuong.XoaLichSu();
            MoManHinh(typeof(DangNhapViewModel));
        }
        else if (cu is null || cu.MaTaiKhoan != moi.MaTaiKhoan || cu.TenVaiTro != moi.TenVaiTro)   // đăng nhập
        {
            DungMenu(moi);
            _dieuHuong.XoaLichSu();
            MoManHinh(typeof(SanhVuAnViewModel));
        }
        // Còn lại: chỉ cập nhật hồ sơ (họ tên, email) – giữ nguyên màn hình.
    }

    /// <summary>Menu theo vai trò. Đây chỉ là ẩn/hiện; BLL mới là nơi kiểm tra quyền thật.</summary>
    private void DungMenu(TaiKhoanDTO nguoiDung)
    {
        DsMenu.Clear();
        DsMenu.Add(new MucMenu("Sảnh vụ án", "", typeof(SanhVuAnViewModel)));
        DsMenu.Add(new MucMenu("Lịch sử & xếp hạng", "", typeof(LichSuViewModel)));
        DsMenu.Add(new MucMenu("Hồ sơ cá nhân", "", typeof(HoSoCaNhanViewModel)));
        if (nguoiDung.LaBienKich)
        {
            DsMenu.Add(new MucMenu("Quản lý vụ án", "", typeof(QuanLyVuAnViewModel)));
            DsMenu.Add(new MucMenu("Xưởng biên kịch AI", "", typeof(XuongBienKichViewModel)));
        }
        if (nguoiDung.LaQuanTri)
        {
            DsMenu.Add(new MucMenu("Quản lý tài khoản", "", typeof(QuanLyTaiKhoanViewModel)));
            DsMenu.Add(new MucMenu("Cấu hình AI", "", typeof(CauHinhAIViewModel)));
            DsMenu.Add(new MucMenu("Nhật ký agent", "", typeof(NhatKyAgentViewModel)));
        }
    }

    private async void MoManHinh(Type kieuViewModel)
    {
        try
        {
            await _dieuHuong.DiToiAsync(kieuViewModel);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            _hopThoai.Loi("Không mở được màn hình: " + ex.GetBaseException().Message);
        }
    }

    private static void TrenLuongGiaoDien(Action viec)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) viec();
        else dispatcher.Invoke(viec);
    }
}
