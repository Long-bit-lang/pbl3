using System.Windows;
using System.Windows.Controls;
using HoSoMat.GUI.ViewModels;

namespace HoSoMat.GUI.Views;

/// <summary>Code-behind chỉ chuyển lựa chọn của TreeView (SelectedItem chỉ đọc) sang ViewModel.</summary>
public partial class QuanLyVuAnView : UserControl
{
    public QuanLyVuAnView() => InitializeComponent();

    private void Cay_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is not QuanLyVuAnNut nut || DataContext is not QuanLyVuAnViewModel vm) return;
        // Đợi TreeView chọn xong rồi mới xử lý: ViewModel có thể mở hộp thoại hoặc trả lại lựa chọn cũ.
        Dispatcher.BeginInvoke(new Action(() => vm.ChonNut(nut)));
    }
}
