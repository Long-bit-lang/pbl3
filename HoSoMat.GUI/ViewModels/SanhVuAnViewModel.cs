using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HoSoMat.BLL.Services;
using HoSoMat.GUI.Services;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Sảnh vụ án (UC03–UC04): các vụ án đã xuất bản; bắt đầu, tiếp tục hoặc chơi lại.</summary>
public partial class SanhVuAnViewModel : ViewModelBase
{
    private readonly GameService _game;
    private readonly IDieuHuong _dieuHuong;

    public SanhVuAnViewModel(GameService game, IDieuHuong dieuHuong)
    {
        _game = game;
        _dieuHuong = dieuHuong;
    }

    public override string TieuDe => "Sảnh vụ án";

    public ObservableCollection<SanhVuAnThe> DsVuAn { get; } = new();

    /// <summary>Đã tải xong mà không có vụ án nào.</summary>
    [ObservableProperty]
    private bool _khongCoVuAn;

    public override Task KhiMoAsync(object? thamSo) => TaiLaiAsync();

    [RelayCommand]
    private Task TaiLaiAsync() => ChayAsync(async () =>
    {
        KhongCoVuAn = false;
        var ds = await _game.LayDanhSachVuAnAsync();
        DsVuAn.Clear();
        foreach (var vuAn in ds) DsVuAn.Add(new SanhVuAnThe(vuAn));
        KhongCoVuAn = DsVuAn.Count == 0;
    });

    [RelayCommand]
    private Task ChoiAsync(SanhVuAnThe? the) => the is null ? Task.CompletedTask : ChayAsync(async () =>
    {
        var luot = await _game.BatDauHoacTiepTucAsync(the.VuAn.MaVuAn);
        await _dieuHuong.DiToiAsync<HienTruongViewModel>(luot.MaLuotChoi);
    });
}
