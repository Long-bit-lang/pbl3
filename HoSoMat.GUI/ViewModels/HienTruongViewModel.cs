using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;
using HoSoMat.GUI.Services;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Hiện trường (UC05): trung tâm của lượt chơi – địa điểm, vật chứng, nhân vật, đồng hồ.</summary>
public partial class HienTruongViewModel : ViewModelBase
{
    // Chỉ nhớ địa điểm đang xem (lựa chọn trên giao diện) để quay lại đúng chỗ; dữ liệu vẫn tải lại từ service.
    private static readonly Dictionary<int, int> DiaDiemGanNhat = new();

    private readonly GameService _game;
    private readonly IDieuHuong _dieuHuong;
    private readonly IHopThoai _hopThoai;
    private readonly DispatcherTimer _dongHo = new() { Interval = TimeSpan.FromSeconds(1) };

    private int _maLuot;
    private DateTime _batDau;
    private DateTime? _ketThuc;
    private int _lanKhamPha;
    private bool _daRoi;

    public HienTruongViewModel(GameService game, IDieuHuong dieuHuong, IHopThoai hopThoai)
    {
        _game = game;
        _dieuHuong = dieuHuong;
        _hopThoai = hopThoai;
        _dongHo.Tick += (_, _) => CapNhatDongHo();
    }

    public override string TieuDe => "Hiện trường";

    public ObservableCollection<DiaDiemDTO> DsDiaDiem { get; } = new();
    public ObservableCollection<HienTruongVatThe> DsVatThe { get; } = new();
    public ObservableCollection<HienTruongNhanVat> DsNhanVat { get; } = new();

    [ObservableProperty] private string _tenVuAn = "";
    [ObservableProperty] private string _tomTat = "";
    [ObservableProperty] private string _boiCanh = "";
    [ObservableProperty] private bool _moRongBoiCanh;
    [ObservableProperty] private string _thoiGianChoi = "00:00:00";
    [ObservableProperty] private bool _quaGio;
    [ObservableProperty] private int _soManhMoiDaThu;
    [ObservableProperty] private int _soGoiYConLai;
    [ObservableProperty] private DiaDiemDTO? _diaDiemDangChon;
    [ObservableProperty] private bool _khongCoDiaDiem;
    [ObservableProperty] private bool _khongCoVatThe;
    [ObservableProperty] private bool _khongCoNhanVat;

    /// <summary>Thông báo nổi bật khi vừa thu được manh mối.</summary>
    [ObservableProperty] private string? _thongBaoManhMoi;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(KetLuanCommand), nameof(BoCuocCommand), nameof(MoSoTayCommand))]
    private bool _dangDieuTra;

    /// <summary>Lượt chơi đã có kết luận (vào lại từ lịch sử): cho xem kết quả.</summary>
    [ObservableProperty] private bool _coKetQua;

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
            if (_daRoi) return;

            var luot = hienTruong.LuotChoi;
            TenVuAn = hienTruong.TenVuAn;
            TomTat = hienTruong.TomTat;
            BoiCanh = hienTruong.BoiCanh;
            SoManhMoiDaThu = hienTruong.SoManhMoiDaThu;
            SoGoiYConLai = hienTruong.SoGoiYConLai;
            // Lần đầu vào vụ án thì mở sẵn bối cảnh.
            MoRongBoiCanh = SoManhMoiDaThu == 0 && !hienTruong.NhanVats.Any(n => n.DaThamVan);

            DsNhanVat.Clear();
            foreach (var nhanVat in hienTruong.NhanVats) DsNhanVat.Add(new HienTruongNhanVat(nhanVat));
            KhongCoNhanVat = DsNhanVat.Count == 0;

            _batDau = luot.BatDau;
            _ketThuc = luot.KetThuc;
            DangDieuTra = luot.TrangThai == TrangThaiLuotChoi.DangChoi;
            CoKetQua = luot.TrangThai is TrangThaiLuotChoi.Thang or TrangThaiLuotChoi.Thua;
            CapNhatDongHo();
            if (DangDieuTra) _dongHo.Start();
            else ThongBao = "Lượt điều tra này đã kết thúc.";

            DsDiaDiem.Clear();
            foreach (var diaDiem in hienTruong.DiaDiems) DsDiaDiem.Add(diaDiem);
            KhongCoDiaDiem = DsDiaDiem.Count == 0;

            var daXem = DiaDiemGanNhat.GetValueOrDefault(ma);
            DiaDiemDangChon = DsDiaDiem.FirstOrDefault(d => d.MaDiaDiem == daXem) ?? DsDiaDiem.FirstOrDefault();
        });
    }

    public override void KhiRoi()
    {
        _daRoi = true;
        _dongHo.Stop();
    }

    partial void OnDiaDiemDangChonChanged(DiaDiemDTO? value) => _ = KhamPhaAsync(value);

    private async Task KhamPhaAsync(DiaDiemDTO? diaDiem)
    {
        var lan = ++_lanKhamPha;
        DsVatThe.Clear();
        KhongCoVatThe = false;
        if (diaDiem is null) return;
        DiaDiemGanNhat[_maLuot] = diaDiem.MaDiaDiem;

        await ChayAsync(async () =>
        {
            var ketQua = await _game.KhamPhaDiaDiemAsync(_maLuot, diaDiem.MaDiaDiem);
            if (lan != _lanKhamPha) return;   // người chơi đã chuyển sang địa điểm khác

            DsVatThe.Clear();
            foreach (var vatThe in ketQua.VatThes) DsVatThe.Add(new HienTruongVatThe(vatThe));
            KhongCoVatThe = DsVatThe.Count == 0;
        });
    }

    private void CapNhatDongHo()
    {
        var den = DangDieuTra ? DateTime.Now : _ketThuc ?? _batDau;
        var thoiGian = den > _batDau ? den - _batDau : TimeSpan.Zero;
        ThoiGianChoi = $"{(int)thoiGian.TotalHours:00}:{thoiGian.Minutes:00}:{thoiGian.Seconds:00}";
        QuaGio = thoiGian.TotalMinutes > LuatChoi.SoPhutKhongPhat;
    }

    [RelayCommand]
    private Task XemXetAsync(HienTruongVatThe? vatThe)
        => vatThe is null || vatThe.DaThuThap ? Task.CompletedTask : ChayAsync(async () =>
        {
            var manhMoi = await _game.ThuThapManhMoiAsync(_maLuot, vatThe.MaManhMoi);
            vatThe.MoTa = manhMoi.MoTa;
            vatThe.DaThuThap = true;
            vatThe.VuaThuThap = true;
            SoManhMoiDaThu++;
            ThongBaoManhMoi = $"Manh mối mới! Đã thêm vào sổ tay: {manhMoi.TenManhMoi}";
        });

    [RelayCommand]
    private void DongThongBaoManhMoi() => ThongBaoManhMoi = null;

    [RelayCommand]
    private Task ThamVanNhanVatAsync(HienTruongNhanVat? nhanVat)
        => nhanVat is null || !nhanVat.CoTheThamVan
            ? Task.CompletedTask
            : _dieuHuong.DiToiAsync<ThamVanViewModel>(new ThamSoThamVan(_maLuot, nhanVat.NhanVat.MaNhanVat));

    // Sổ tay xem được cả khi còn đang điều tra; lượt đã kết thúc thì không cần nữa.
    [RelayCommand(CanExecute = nameof(DangDieuTra))]
    private Task MoSoTayAsync() => _dieuHuong.DiToiAsync<SoTayViewModel>(_maLuot);

    [RelayCommand(CanExecute = nameof(DangDieuTra))]
    private Task KetLuanAsync() => _dieuHuong.DiToiAsync<KetLuanViewModel>(_maLuot);

    [RelayCommand(CanExecute = nameof(DangDieuTra))]
    private async Task BoCuocAsync()
    {
        if (!_hopThoai.XacNhan(
                "Bỏ cuộc sẽ kết thúc lượt điều tra này: không tính điểm và không thể tiếp tục.\nBạn chắc chắn chứ?",
                "Bỏ cuộc"))
            return;

        await ChayAsync(async () =>
        {
            await _game.BoCuocAsync(_maLuot);
            _dieuHuong.XoaLichSu();
            await _dieuHuong.DiToiAsync<SanhVuAnViewModel>();
        });
    }

    [RelayCommand]
    private Task XemKetQuaAsync() => _dieuHuong.DiToiAsync<KetQuaViewModel>(_maLuot);
}
