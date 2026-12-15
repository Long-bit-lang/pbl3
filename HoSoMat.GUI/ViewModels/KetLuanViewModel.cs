using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;
using HoSoMat.GUI.Services;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Kết luận vụ án (UC10): chọn nghi phạm, viết lập luận, nộp cho thẩm phán.</summary>
public partial class KetLuanViewModel : ViewModelBase
{
    private readonly GameService _game;
    private readonly IDieuHuong _dieuHuong;
    private readonly IHopThoai _hopThoai;

    private CancellationTokenSource? _huy;
    private int _maLuot;
    private bool _daRoi;

    public KetLuanViewModel(GameService game, IDieuHuong dieuHuong, IHopThoai hopThoai)
    {
        _game = game;
        _dieuHuong = dieuHuong;
        _hopThoai = hopThoai;
    }

    public override string TieuDe => "Kết luận vụ án";

    public ObservableCollection<NhanVatCongKhaiDTO> DsNghiPham { get; } = new();
    public ObservableCollection<ManhMoiDaThuDTO> DsManhMoi { get; } = new();

    /// <summary>Giới hạn của tầng nghiệp vụ.</summary>
    public int DoDaiToiDa => 4000;

    [ObservableProperty] private string _tenVuAn = "";
    [ObservableProperty] private bool _khongCoManhMoi;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LyDoChuaNop))]
    [NotifyCanExecuteChangedFor(nameof(NopCommand))]
    private NhanVatCongKhaiDTO? _nghiPham;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NhanDemKyTu), nameof(LyDoChuaNop))]
    [NotifyCanExecuteChangedFor(nameof(NopCommand))]
    private string _lapLuan = "";

    /// <summary>Đã tải xong và lượt chơi còn đang điều tra.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoTheNhap), nameof(LyDoChuaNop))]
    [NotifyCanExecuteChangedFor(nameof(NopCommand))]
    private bool _dangDieuTra;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoTheNhap), nameof(LyDoChuaNop))]
    [NotifyCanExecuteChangedFor(nameof(NopCommand))]
    private bool _dangChamDiem;

    public bool CoTheNhap => DangDieuTra && !DangChamDiem;

    private int SoKyTu => LapLuan.Trim().Length;

    public string NhanDemKyTu => $"{SoKyTu}/{DoDaiToiDa} ký tự (tối thiểu {LuatChoi.DoDaiLapLuanToiThieu})";

    /// <summary>Giải thích vì sao chưa bấm nộp được.</summary>
    public string? LyDoChuaNop =>
        !CoTheNhap ? null
        : KhongCoManhMoi ? "Bạn cần thu thập ít nhất một manh mối trước khi kết luận."
        : NghiPham is null ? "Hãy chọn người bạn cho là hung thủ."
        : SoKyTu < LuatChoi.DoDaiLapLuanToiThieu
            ? $"Lập luận còn thiếu {LuatChoi.DoDaiLapLuanToiThieu - SoKyTu} ký tự."
            : null;

    public override Task KhiMoAsync(object? thamSo)
    {
        if (thamSo is not int ma)
        {
            ThongBaoLoi = "Thiếu mã lượt chơi.";
            return Task.CompletedTask;
        }
        _maLuot = ma;

        return ChayAsync(async () =>
        {
            var hienTruong = await _game.LayHienTruongAsync(ma);
            var soTay = await _game.LaySoTayAsync(ma);
            if (_daRoi) return;

            TenVuAn = hienTruong.TenVuAn;
            DsNghiPham.Clear();
            foreach (var nhanVat in hienTruong.NhanVats.Where(n => !n.LaNanNhan)) DsNghiPham.Add(nhanVat);
            DsManhMoi.Clear();
            foreach (var manhMoi in soTay.ManhMois) DsManhMoi.Add(manhMoi);
            KhongCoManhMoi = DsManhMoi.Count == 0;

            DangDieuTra = hienTruong.LuotChoi.TrangThai == TrangThaiLuotChoi.DangChoi;
            OnPropertyChanged(nameof(LyDoChuaNop));
            if (!DangDieuTra) ThongBao = "Lượt điều tra này đã kết thúc.";
        });
    }

    public override void KhiRoi()
    {
        _daRoi = true;
        _huy?.Cancel();
    }

    public override bool CoTheRoi()
        => !DangDieuTra || SoKyTu == 0
           || _hopThoai.XacNhan(
               DangChamDiem
                   ? "Thẩm phán đang chấm, rời màn hình sẽ hủy việc nộp. Vẫn rời đi?"
                   : "Lập luận đang viết sẽ không được lưu. Vẫn rời màn hình?",
               "Chưa nộp xong kết luận");

    private bool CoTheNop()
        => CoTheNhap && !KhongCoManhMoi && NghiPham is not null && SoKyTu >= LuatChoi.DoDaiLapLuanToiThieu;

    [RelayCommand(CanExecute = nameof(CoTheNop))]
    private async Task NopAsync()
    {
        var nghiPham = NghiPham;
        if (nghiPham is null) return;
        var lapLuan = LapLuan;

        if (!_hopThoai.XacNhan(
                $"Bạn sẽ buộc tội {nghiPham.HoTen}.\nKết luận đã nộp không thể sửa và lượt điều tra sẽ kết thúc.\n\nNộp kết luận?",
                "Nộp kết luận"))
            return;

        var huy = new CancellationTokenSource();
        _huy = huy;
        DangChamDiem = true;
        await ChayAsync(async () =>
        {
            try
            {
                await Task.Run(() => _game.KetLuanAsync(_maLuot, nghiPham.MaNhanVat, lapLuan, huy.Token), huy.Token);
            }
            catch (OperationCanceledException) when (!_daRoi)
            {
                // Hủy đúng lúc kết quả vừa lưu xong thì vẫn mở kết quả.
                var hienTruong = await _game.LayHienTruongAsync(_maLuot);
                if (hienTruong.LuotChoi.TrangThai == TrangThaiLuotChoi.DangChoi) throw;
            }
            if (_daRoi) return;

            _dieuHuong.XoaLichSu();   // không quay lại được form kết luận
            await _dieuHuong.DiToiAsync<KetQuaViewModel>(_maLuot);
        });
        _huy = null;
        huy.Dispose();
        DangChamDiem = false;
    }

    [RelayCommand]
    private void Huy() => _huy?.Cancel();
}
