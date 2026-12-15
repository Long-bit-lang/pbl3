using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HoSoMat.DTO;

namespace HoSoMat.GUI.Views.HopThoai;

/// <summary>Chọn một manh mối đã thu để đưa ra khi thẩm vấn.</summary>
public partial class ChonBangChungWindow : Window
{
    public ChonBangChungWindow(IReadOnlyList<ManhMoiDaThuDTO> dsManhMoi)
    {
        InitializeComponent();
        DsBangChung.ItemsSource = dsManhMoi;
        if (dsManhMoi.Count == 0) OTrong.Visibility = Visibility.Visible;
    }

    public ManhMoiDaThuDTO? ManhMoiDaChon => DsBangChung.SelectedItem as ManhMoiDaThuDTO;

    private void DsBangChung_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => NutDuaRa.IsEnabled = ManhMoiDaChon is not null;

    private void DsBangChung_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        // Chỉ nhận nhấp đúp lên một mục (không phải lên thanh cuộn).
        if (e.OriginalSource is DependencyObject nguon
            && ItemsControl.ContainerFromElement(DsBangChung, nguon) is ListBoxItem
            && ManhMoiDaChon is not null)
            DialogResult = true;
    }

    private void NutDuaRa_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
