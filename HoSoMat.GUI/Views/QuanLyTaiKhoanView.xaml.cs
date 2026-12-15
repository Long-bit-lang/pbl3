using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using HoSoMat.GUI.ViewModels;

namespace HoSoMat.GUI.Views;

/// <summary>Code-behind chỉ lo phần PasswordBox (không binding được) và đặt con trỏ trong form tạo tài khoản.</summary>
public partial class QuanLyTaiKhoanView : UserControl
{
    public QuanLyTaiKhoanView() => InitializeComponent();

    private void FormTao_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is not true) return;
        OMatKhauMoi.Clear();
        OXacNhanMoi.Clear();
        Dispatcher.BeginInvoke(() => OTenDangNhapMoi.Focus(), DispatcherPriority.Input);
    }

    private void OMatKhauMoi_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is QuanLyTaiKhoanViewModel vm) vm.MatKhauMoi = OMatKhauMoi.Password;
    }

    private void OXacNhanMoi_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is QuanLyTaiKhoanViewModel vm) vm.XacNhanMatKhauMoi = OXacNhanMoi.Password;
    }
}
