using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HoSoMat.BLL.Services;
using HoSoMat.GUI.Services;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Lịch sử lượt chơi của tôi và bảng xếp hạng toàn hệ thống (UC11).</summary>
public partial class LichSuViewModel : ViewModelBase
{
    private readonly GameService _game;
    private readonly PhienLamViec _phien;
    private readonly IDieuHuong _dieuHuong;

    public LichSuViewModel(GameService game, PhienLamViec phien, IDieuHuong dieuHuong)
    {
        _game = game;
        _phien = phien;
        _dieuHuong = dieuHuong;
    }

    public override string TieuDe => "Lịch sử & xếp hạng";

    public ObservableCollection<LichSuLuot> DsLuot { get; } = new();
    public ObservableCollection<LichSuHang> DsHang { get; } = new();

    [ObservableProperty] private bool _khongCoLuot;
    [ObservableProperty] private bool _khongCoHang;

    public override Task KhiMoAsync(object? thamSo) => TaiLaiAsync();

    [RelayCommand]
    private Task TaiLaiAsync() => ChayAsync(async () =>
    {
        KhongCoLuot = KhongCoHang = false;

        var luots = await _game.LayLichSuAsync();
        DsLuot.Clear();
        foreach (var luot in luots) DsLuot.Add(new LichSuLuot(luot));
        KhongCoLuot = DsLuot.Count == 0;

        var hangs = await _game.LayBangXepHangAsync();
        var maToi = _phien.NguoiDung?.MaTaiKhoan;
        DsHang.Clear();
        foreach (var dong in hangs) DsHang.Add(new LichSuHang(dong, dong.MaTaiKhoan == maToi));
        KhongCoHang = DsHang.Count == 0;
    });

    [RelayCommand]
    private Task XemKetQuaAsync(LichSuLuot? muc)
        => muc is null || !muc.CoKetQua
            ? Task.CompletedTask
            : _dieuHuong.DiToiAsync<KetQuaViewModel>(muc.Luot.MaLuotChoi);

    [RelayCommand]
    private Task TiepTucAsync(LichSuLuot? muc)
        => muc is null || !muc.DangChoi
            ? Task.CompletedTask
            : _dieuHuong.DiToiAsync<HienTruongViewModel>(muc.Luot.MaLuotChoi);
}
