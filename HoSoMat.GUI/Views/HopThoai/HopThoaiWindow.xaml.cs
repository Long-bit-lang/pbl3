using System.Windows;
using System.Windows.Media;

namespace HoSoMat.GUI.Views.HopThoai;

public enum KieuHopThoai
{
    ThongTin,
    Loi,
    XacNhan
}

/// <summary>Hộp thoại thông báo / báo lỗi / xác nhận.</summary>
public partial class HopThoaiWindow : Window
{
    public HopThoaiWindow(string noiDung, string tieuDe, KieuHopThoai kieu)
    {
        InitializeComponent();
        Title = tieuDe;
        ONoiDung.Text = noiDung;

        var (kyTu, mau) = kieu switch
        {
            KieuHopThoai.Loi => ("\uEA39", "MauLoi"),
            KieuHopThoai.XacNhan => ("\uE897", "MauNhan"),
            _ => ("\uE946", "MauNhan"),
        };
        BieuTuongLoai.Text = kyTu;
        BieuTuongLoai.Foreground = (Brush)FindResource(mau);

        if (kieu != KieuHopThoai.XacNhan)
        {
            // Chỉ còn một nút "Đóng": nhận cả Enter lẫn Esc.
            NutDongY.Visibility = Visibility.Collapsed;
            NutDongY.IsDefault = false;
            NutHuy.Content = "Đóng";
            NutHuy.IsDefault = true;
            NutHuy.Style = (Style)FindResource("NutChinh");
        }
    }

    private void NutDongY_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
