using CommunityToolkit.Mvvm.ComponentModel;
using HoSoMat.DTO;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Một vật có thể xem xét tại địa điểm đang chọn.</summary>
public partial class HienTruongVatThe : ObservableObject
{
    public HienTruongVatThe(VatTheDTO vatThe)
    {
        MaManhMoi = vatThe.MaManhMoi;
        Ten = vatThe.Ten;
        Loai = vatThe.Loai;
        _daThuThap = vatThe.DaThuThap;
        _moTa = vatThe.MoTa;
    }

    public int MaManhMoi { get; }
    public string Ten { get; }
    public string Loai { get; }

    [ObservableProperty]
    private bool _daThuThap;

    [ObservableProperty]
    private string? _moTa;

    /// <summary>Vừa được thu thập: View chạy hiệu ứng lóe sáng.</summary>
    [ObservableProperty]
    private bool _vuaThuThap;
}
