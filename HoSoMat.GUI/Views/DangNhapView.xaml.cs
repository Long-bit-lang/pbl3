using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using HoSoMat.GUI.ViewModels;

namespace HoSoMat.GUI.Views;

/// <summary>Code-behind chỉ lo phần PasswordBox (không binding được) và đặt con trỏ.</summary>
public partial class DangNhapView : UserControl
{
    public DangNhapView()
    {
        InitializeComponent();
        DataContextChanged += KhiDoiViewModel;
        Loaded += (_, _) => OTenDangNhap.Focus();
    }

    private void KhiDoiViewModel(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is DangNhapViewModel cu) cu.PropertyChanged -= KhiThuocTinhDoi;
        if (e.NewValue is DangNhapViewModel moi) moi.PropertyChanged += KhiThuocTinhDoi;
    }

    private void KhiThuocTinhDoi(object? sender, PropertyChangedEventArgs e)
    {
        // Đổi giữa đăng nhập / đăng ký: xóa mật khẩu đã gõ (PasswordChanged cập nhật luôn ViewModel).
        if (e.PropertyName == nameof(DangNhapViewModel.LaDangKy))
        {
            OMatKhau.Clear();
            OXacNhan.Clear();
        }

        // Đăng nhập sai: ô mật khẩu mất con trỏ khi form bị khóa lúc chờ (và không tự lấy lại) – trả con trỏ về,
        // bôi chọn để gõ lại ngay, tránh Enter gửi lại mật khẩu sai. Ô tên đang trống thì giữ nguyên con trỏ.
        if (e.PropertyName == nameof(DangNhapViewModel.DangBan)
            && sender is DangNhapViewModel { DangBan: false, LaDangKy: false, ThongBaoLoi: not null } vm
            && !string.IsNullOrWhiteSpace(vm.TenDangNhap))
        {
            // Mức ưu tiên Input: chạy sau khi IsEnabled của form đã mở lại.
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                OMatKhau.Focus();
                OMatKhau.SelectAll();
            }));
        }
    }

    private void OMatKhau_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is DangNhapViewModel vm) vm.MatKhau = OMatKhau.Password;
    }

    private void OXacNhan_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is DangNhapViewModel vm) vm.XacNhanMatKhau = OXacNhan.Password;
    }
}
