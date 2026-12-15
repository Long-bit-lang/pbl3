using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using HoSoMat.GUI.ViewModels;

namespace HoSoMat.GUI.Views;

/// <summary>Code-behind chỉ lo việc thuần giao diện: tự cuộn khung chat và đặt con trỏ vào ô nhập.</summary>
public partial class ThamVanView : UserControl
{
    private ThamVanViewModel? _vm;
    private bool _bamCuoi = true;   // đang ở cuối khung chat thì tiếp tục bám theo chữ mới

    public ThamVanView()
    {
        InitializeComponent();
        DataContextChanged += KhiDoiDataContext;
        Loaded += (_, _) => DatConTro();
    }

    private void KhiDoiDataContext(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_vm is not null)
        {
            _vm.CanCuonXuongCuoi -= CuonXuongCuoi;
            _vm.CanNhapCauHoi -= NhapCauHoi;
        }
        _vm = e.NewValue as ThamVanViewModel;
        if (_vm is not null)
        {
            _vm.CanCuonXuongCuoi += CuonXuongCuoi;
            _vm.CanNhapCauHoi += NhapCauHoi;
        }
    }

    private void CuonXuongCuoi(object? sender, EventArgs e)
    {
        _bamCuoi = true;
        CuonChat.ScrollToEnd();
    }

    private void NhapCauHoi(object? sender, EventArgs e) => DatConTro();

    // Chờ binding IsEnabled cập nhật xong rồi mới đặt con trỏ được.
    private void DatConTro() => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
    {
        if (!OCauHoi.IsEnabled) return;
        OCauHoi.Focus();
        OCauHoi.CaretIndex = OCauHoi.Text.Length;
    });

    private void CuonChat_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.ExtentHeightChange == 0 && e.ViewportHeightChange == 0)
            _bamCuoi = CuonChat.VerticalOffset >= CuonChat.ScrollableHeight - 8;   // người dùng tự cuộn
        else if (_bamCuoi)
            CuonChat.ScrollToEnd();
    }
}
