using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HoSoMat.BLL.Services;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Quản trị viên chọn nhà cung cấp, model và hạn mức cho từng loại agent (UC19).</summary>
public partial class CauHinhAIViewModel : ViewModelBase
{
    private readonly AdminService _admin;

    public CauHinhAIViewModel(AdminService admin) => _admin = admin;

    public override string TieuDe => "Cấu hình AI";

    public ObservableCollection<CauHinhAITheViewModel> DsThe { get; } = new();

    [ObservableProperty]
    private bool _chuaCoDuLieu;

    public override Task KhiMoAsync(object? thamSo) => TaiAsync();

    public override void KhiRoi()
    {
        foreach (var the in DsThe) the.KiemTraCommand.Cancel();
    }

    [RelayCommand]
    private async Task TaiAsync()
    {
        ChuaCoDuLieu = false;
        await ChayAsync(async () =>
        {
            var ds = await _admin.LayCauHinhAIAsync();
            DsThe.Clear();
            foreach (var cauHinh in ds) DsThe.Add(new CauHinhAITheViewModel(_admin, cauHinh));
        });
        ChuaCoDuLieu = DsThe.Count == 0;
    }
}
