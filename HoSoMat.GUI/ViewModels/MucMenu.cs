using CommunityToolkit.Mvvm.ComponentModel;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Một mục của menu bên trái.</summary>
public partial class MucMenu : ObservableObject
{
    public MucMenu(string tieuDe, string bieuTuong, Type kieuViewModel)
    {
        TieuDe = tieuDe;
        BieuTuong = bieuTuong;
        KieuViewModel = kieuViewModel;
    }

    public string TieuDe { get; }
    /// <summary>Ký tự trong phông "Segoe MDL2 Assets".</summary>
    public string BieuTuong { get; }
    public Type KieuViewModel { get; }

    [ObservableProperty]
    private bool _dangChon;
}
