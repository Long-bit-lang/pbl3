using System.Windows;
using HoSoMat.DTO;
using HoSoMat.GUI.Views.HopThoai;

namespace HoSoMat.GUI.Services;

/// <summary>Hiện thực <see cref="IHopThoai"/> bằng các cửa sổ trong Views/HopThoai.</summary>
public sealed class HopThoai : IHopThoai
{
    public void ThongBao(string noiDung, string tieuDe = "Thông báo")
        => Hien(new HopThoaiWindow(noiDung, tieuDe, KieuHopThoai.ThongTin));

    public void Loi(string noiDung, string tieuDe = "Lỗi")
        => Hien(new HopThoaiWindow(noiDung, tieuDe, KieuHopThoai.Loi));

    public bool XacNhan(string noiDung, string tieuDe = "Xác nhận")
        => Hien(new HopThoaiWindow(noiDung, tieuDe, KieuHopThoai.XacNhan));

    public string? NhapChuoi(string nhan, string tieuDe, string giaTriMacDinh = "", bool laMatKhau = false,
        bool nhieuDong = false)
    {
        var cuaSo = new NhapChuoiWindow(nhan, tieuDe, giaTriMacDinh, laMatKhau, nhieuDong);
        return Hien(cuaSo) ? cuaSo.GiaTri : null;
    }

    public ManhMoiDaThuDTO? ChonBangChung(IReadOnlyList<ManhMoiDaThuDTO> dsManhMoi)
    {
        var cuaSo = new ChonBangChungWindow(dsManhMoi);
        return Hien(cuaSo) ? cuaSo.ManhMoiDaChon : null;
    }

    private static bool Hien(Window cuaSo)
    {
        // Cửa sổ cha: cửa sổ đang được dùng (để hộp thoại lồng nhau nằm đúng chỗ), không thì cửa sổ chính.
        var ungDung = Application.Current;
        var cha = ungDung?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w != cuaSo)
                  ?? ungDung?.MainWindow;
        if (cha is not null && cha != cuaSo && cha.IsVisible)
            cuaSo.Owner = cha;
        else
            cuaSo.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return cuaSo.ShowDialog() == true;
    }
}
