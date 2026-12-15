using System.Windows;
using System.Windows.Controls;
using HoSoMat.GUI.ViewModels;

namespace HoSoMat.GUI.Views;

/// <summary>Code-behind chỉ lo phần PasswordBox (không binding được).</summary>
public partial class HoSoCaNhanView : UserControl
{
    public HoSoCaNhanView()
    {
        InitializeComponent();
        DataContextChanged += KhiDoiViewModel;
    }

    private void KhiDoiViewModel(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is HoSoCaNhanViewModel cu) cu.CanXoaMatKhau -= KhiCanXoaMatKhau;
        if (e.NewValue is HoSoCaNhanViewModel moi) moi.CanXoaMatKhau += KhiCanXoaMatKhau;
    }

    // Clear() phát PasswordChanged nên ViewModel cũng được xóa theo.
    private void KhiCanXoaMatKhau(object? sender, EventArgs e)
    {
        OMatKhauCu.Clear();
        OMatKhauMoi.Clear();
        OXacNhan.Clear();
    }

    private void OMatKhauCu_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is HoSoCaNhanViewModel vm) vm.MatKhauCu = OMatKhauCu.Password;
    }

    private void OMatKhauMoi_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is HoSoCaNhanViewModel vm) vm.MatKhauMoi = OMatKhauMoi.Password;
    }

    private void OXacNhan_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is HoSoCaNhanViewModel vm) vm.XacNhanMatKhau = OXacNhan.Password;
    }
}
