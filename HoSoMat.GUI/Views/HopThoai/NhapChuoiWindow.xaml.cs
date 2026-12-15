using System.Windows;

namespace HoSoMat.GUI.Views.HopThoai;

/// <summary>Hộp thoại nhập một chuỗi (thường, mật khẩu hoặc nhiều dòng).</summary>
public partial class NhapChuoiWindow : Window
{
    private readonly bool _laMatKhau;

    public NhapChuoiWindow(string nhan, string tieuDe, string giaTriMacDinh, bool laMatKhau, bool nhieuDong)
    {
        InitializeComponent();
        Title = tieuDe;
        ONhan.Text = nhan;
        _laMatKhau = laMatKhau;

        if (laMatKhau)
        {
            OChuoi.Visibility = Visibility.Collapsed;
            OMatKhau.Visibility = Visibility.Visible;
            OMatKhau.Password = giaTriMacDinh;
        }
        else
        {
            if (nhieuDong)
            {
                OChuoi.AcceptsReturn = true;   // Enter xuống dòng thay vì bấm "Đồng ý"
                OChuoi.Height = 130;
            }
            OChuoi.Text = giaTriMacDinh;
        }

        Loaded += (_, _) =>
        {
            if (_laMatKhau)
            {
                OMatKhau.Focus();
                OMatKhau.SelectAll();
            }
            else
            {
                OChuoi.Focus();
                OChuoi.SelectAll();
            }
        };
    }

    public string GiaTri => _laMatKhau ? OMatKhau.Password : OChuoi.Text;

    private void NutDongY_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
