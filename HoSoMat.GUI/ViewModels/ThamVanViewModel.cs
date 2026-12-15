using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;
using HoSoMat.GUI.Services;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Thẩm vấn một nhân vật (UC06) và đưa bằng chứng đối chất (UC07).</summary>
public partial class ThamVanViewModel : ViewModelBase
{
    private readonly GameService _game;
    private readonly IDieuHuong _dieuHuong;
    private readonly IHopThoai _hopThoai;

    // Hiệu ứng gõ chữ khi câu trả lời về một lần (Claude, câu dự phòng).
    private readonly DispatcherTimer _boGoChu = new() { Interval = TimeSpan.FromMilliseconds(20) };
    private ThamVanTinNhan? _tinDangGo;
    private string _noiDungDayDu = "";
    private int _viTriGo;
    private int _buocGo = 1;

    // Manh mối đã có trong sổ tay – để nhận ra manh mối mới kể cả khi lượt hỏi bị hủy giữa chừng.
    private readonly HashSet<int> _manhMoiDaBiet = new();

    private CancellationTokenSource? _huy;
    private int _maLuot;
    private int _maNhanVat;
    private bool _daRoi;

    public ThamVanViewModel(GameService game, IDieuHuong dieuHuong, IHopThoai hopThoai)
    {
        _game = game;
        _dieuHuong = dieuHuong;
        _hopThoai = hopThoai;
        _boGoChu.Tick += (_, _) => GoTiep();
    }

    public override string TieuDe => NhanVat is null ? "Thẩm vấn" : $"Thẩm vấn – {NhanVat.HoTen}";

    /// <summary>View cuộn khung chat xuống tin mới nhất.</summary>
    public event EventHandler? CanCuonXuongCuoi;

    /// <summary>View đưa con trỏ về ô nhập câu hỏi.</summary>
    public event EventHandler? CanNhapCauHoi;

    public ObservableCollection<ThamVanTinNhan> DsTinNhan { get; } = new();
    public ObservableCollection<ManhMoiDaThuDTO> DsManhMoiMoi { get; } = new();

    public IReadOnlyList<string> DsCauHoiGoiY { get; } = new[]
    {
        "Tối hôm xảy ra vụ án, anh/chị ở đâu và làm gì?",
        "Quan hệ giữa anh/chị và nạn nhân thế nào?",
        "Anh/chị có thấy hay nghe điều gì bất thường không?",
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieuDe), nameof(MoTaNhanVat))]
    private NhanVatCongKhaiDTO? _nhanVat;

    public string MoTaNhanVat => NhanVat is null
        ? ""
        : string.Join(" · ", new[] { NhanVat.NgheNghiep, NhanVat.Tuoi is int tuoi ? $"{tuoi} tuổi" : null }
            .Where(s => !string.IsNullOrWhiteSpace(s)));

    [ObservableProperty] private int _doTinTuong;
    [ObservableProperty] private int _doCangThang;
    [ObservableProperty] private string? _thayDoiTinTuong;
    [ObservableProperty] private string? _thayDoiCangThang;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GuiCommand))]
    private string _cauHoi = "";

    /// <summary>Bằng chứng sẽ đưa ra cùng câu hỏi tiếp theo.</summary>
    [ObservableProperty]
    private ManhMoiDaThuDTO? _bangChung;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoTheNhap))]
    [NotifyCanExecuteChangedFor(nameof(GuiCommand), nameof(DuaBangChungCommand))]
    private bool _dangHoi;

    /// <summary>Đã mở được phiên thẩm vấn.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoTheNhap))]
    [NotifyCanExecuteChangedFor(nameof(GuiCommand), nameof(DuaBangChungCommand))]
    private bool _sanSang;

    public bool CoTheNhap => SanSang && !DangHoi;

    /// <summary>Dòng cảnh báo vàng: AI tắt, hết lượt, lỗi kết nối…</summary>
    [ObservableProperty] private string? _canhBao;

    [ObservableProperty] private bool _coManhMoiMoi;
    [ObservableProperty] private bool _chuaCoTinNhan;

    public override Task KhiMoAsync(object? thamSo)
    {
        if (thamSo is not ThamSoThamVan thamSoThamVan)
        {
            ThongBaoLoi = "Thiếu thông tin nhân vật cần thẩm vấn.";
            return Task.CompletedTask;
        }
        _maLuot = thamSoThamVan.MaLuotChoi;
        _maNhanVat = thamSoThamVan.MaNhanVat;

        return ChayAsync(async () =>
        {
            var phien = await _game.MoPhienThamVanAsync(_maLuot, _maNhanVat);
            var soTay = await _game.LaySoTayAsync(_maLuot);
            if (_daRoi) return;

            foreach (var manhMoi in soTay.ManhMois) _manhMoiDaBiet.Add(manhMoi.MaManhMoi);
            ApDungPhien(phien);
            SanSang = true;
            CanNhapCauHoi?.Invoke(this, EventArgs.Empty);
        });
    }

    public override void KhiRoi()
    {
        _daRoi = true;
        _boGoChu.Stop();
        _huy?.Cancel();
    }

    private bool CoTheGui() => CoTheNhap && !string.IsNullOrWhiteSpace(CauHoi);

    [RelayCommand(CanExecute = nameof(CoTheGui))]
    private async Task GuiAsync()
    {
        if (!CoTheGui() || NhanVat is null) return;

        var cauHoi = CauHoi.Trim();
        var bangChung = BangChung;
        HoanTatGoChu();
        CanhBao = null;
        ThayDoiTinTuong = null;
        ThayDoiCangThang = null;

        var soTinTruoc = DsTinNhan.Count;
        var tinDap = new ThamVanTinNhan
        {
            TenNguoiGui = NhanVat.HoTen,
            ThoiGian = DateTime.Now,
            DangCho = true,
        };
        DsTinNhan.Add(new ThamVanTinNhan
        {
            LaNguoiChoi = true,
            TenNguoiGui = "Thám tử",
            TenBangChung = bangChung?.TenManhMoi,
            ThoiGian = DateTime.Now,
            NoiDung = cauHoi,
        });
        DsTinNhan.Add(tinDap);
        ChuaCoTinNhan = false;
        CauHoi = "";
        BangChung = null;
        CanCuonXuongCuoi?.Invoke(this, EventArgs.Empty);

        var huy = new CancellationTokenSource();
        _huy = huy;
        DangHoi = true;

        // Progress gọi lại trên luồng giao diện, nội dung là TOÀN BỘ câu trả lời tính đến lúc đó ("" = viết lại).
        // Đoạn đầu tiên chưa hiện: nếu cả câu về một lần thì để hiệu ứng gõ chữ lo.
        var daXong = false;
        var soDoan = 0;
        var tienTrinh = new Progress<string>(vanBan =>
        {
            if (daXong || huy.IsCancellationRequested) return;
            if (string.IsNullOrEmpty(vanBan))
            {
                soDoan = 0;
                tinDap.NoiDung = "";
                tinDap.DangCho = true;
                return;
            }
            if (++soDoan < 2) return;
            tinDap.DangCho = false;
            tinDap.NoiDung = vanBan;
        });

        await ChayAsync(async () =>
        {
            try
            {
                // Task.Run: không để phần xử lý đồng bộ của tầng AI làm đứng giao diện.
                var phanHoi = await Task.Run(() => _game.ThamVanAsync(_maLuot, _maNhanVat, cauHoi,
                    bangChung?.MaManhMoi, tienTrinh, huy.Token), huy.Token);
                daXong = true;
                if (_daRoi) return;

                tinDap.DangCho = false;
                tinDap.LaDuPhong = phanHoi.LaDuPhong;
                BatDauGoChu(tinDap, phanHoi.NoiDung);
                CapNhatThaiDo(phanHoi.DoTinTuong, phanHoi.DoCangThang);
                CanhBao = phanHoi.ThongBao ?? (phanHoi.LaDuPhong ? "Nhân vật trả lời bằng câu có sẵn." : null);
                ThemManhMoiMoi(phanHoi.ManhMoiMoi);
            }
            catch
            {
                daXong = true;
                if (!_daRoi) await DongBoLaiAsync(tinDap, soTinTruoc, cauHoi, bangChung);
                throw;   // ChayAsync đổi thành thông báo (kể cả "Đã hủy thao tác.")
            }
        });

        _huy = null;
        huy.Dispose();
        DangHoi = false;
        if (!_daRoi) CanNhapCauHoi?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Huy() => _huy?.Cancel();

    private bool CoTheDuaBangChung() => CoTheNhap;

    [RelayCommand(CanExecute = nameof(CoTheDuaBangChung))]
    private Task DuaBangChungAsync() => ChayAsync(async () =>
    {
        var soTay = await _game.LaySoTayAsync(_maLuot);
        if (_daRoi) return;

        var chon = _hopThoai.ChonBangChung(soTay.ManhMois);
        if (chon is null) return;
        BangChung = chon;
        if (string.IsNullOrWhiteSpace(CauHoi))
            CauHoi = $"Anh/chị giải thích thế nào về \"{chon.TenManhMoi}\"?";
        CanNhapCauHoi?.Invoke(this, EventArgs.Empty);
    });

    [RelayCommand]
    private void BoBangChung() => BangChung = null;

    [RelayCommand]
    private void ChonCauHoiGoiY(string? cau)
    {
        if (!CoTheNhap || cau is null) return;
        CauHoi = cau;
        CanNhapCauHoi?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void DongManhMoiMoi()
    {
        DsManhMoiMoi.Clear();
        CoManhMoiMoi = false;
    }

    [RelayCommand]
    private Task MoSoTayAsync() => _dieuHuong.DiToiAsync<SoTayViewModel>(_maLuot);

    private void ApDungPhien(PhienThamVanDTO phien)
    {
        NhanVat = phien.NhanVat;
        DoTinTuong = phien.NhanVat.DoTinTuong;
        DoCangThang = phien.NhanVat.DoCangThang;

        DsTinNhan.Clear();
        foreach (var tin in phien.TinNhans) DsTinNhan.Add(ThamVanTinNhan.Tu(tin, phien.NhanVat.HoTen));
        ChuaCoTinNhan = DsTinNhan.Count == 0;
        CanCuonXuongCuoi?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Lượt hỏi bị hủy hoặc lỗi: đọc lại từ CSDL (câu hỏi có thể đã được lưu, thái độ và sổ tay có thể đã đổi).
    /// Câu hỏi chưa được lưu thì trả về ô nhập.
    /// </summary>
    private async Task DongBoLaiAsync(ThamVanTinNhan tinDap, int soTinTruoc, string cauHoi, ManhMoiDaThuDTO? bangChung)
    {
        var daLuu = false;
        try
        {
            var phien = await _game.MoPhienThamVanAsync(_maLuot, _maNhanVat);
            var soTay = await _game.LaySoTayAsync(_maLuot);
            if (_daRoi) return;

            daLuu = phien.TinNhans.Count > soTinTruoc;
            var tinTuongCu = DoTinTuong;
            var cangThangCu = DoCangThang;
            ApDungPhien(phien);
            ThayDoiTinTuong = MoTaThayDoi(tinTuongCu, DoTinTuong);
            ThayDoiCangThang = MoTaThayDoi(cangThangCu, DoCangThang);
            ThemManhMoiMoi(soTay.ManhMois);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);   // không che lỗi gốc; chỉ gỡ bong bóng đang chờ
            DsTinNhan.Remove(tinDap);
        }

        if (!daLuu)
        {
            CauHoi = cauHoi;
            BangChung = bangChung;
        }
    }

    private void CapNhatThaiDo(int tinTuong, int cangThang)
    {
        ThayDoiTinTuong = MoTaThayDoi(DoTinTuong, tinTuong);
        ThayDoiCangThang = MoTaThayDoi(DoCangThang, cangThang);
        DoTinTuong = tinTuong;
        DoCangThang = cangThang;
    }

    private static string? MoTaThayDoi(int cu, int moi)
        => moi == cu ? null : moi > cu ? $"▲ +{moi - cu}" : $"▼ −{cu - moi}";

    private void ThemManhMoiMoi(IEnumerable<ManhMoiDaThuDTO> manhMois)
    {
        foreach (var manhMoi in manhMois)
            if (_manhMoiDaBiet.Add(manhMoi.MaManhMoi))
                DsManhMoiMoi.Add(manhMoi);
        CoManhMoiMoi = DsManhMoiMoi.Count > 0;
    }

    /// <summary>Hiện dần <paramref name="noiDung"/>, tiếp từ phần chữ đã hiện trùng khớp (đã stream đủ thì xong ngay).</summary>
    private void BatDauGoChu(ThamVanTinNhan tin, string noiDung)
    {
        var chung = 0;
        var toiDa = Math.Min(tin.NoiDung.Length, noiDung.Length);
        while (chung < toiDa && tin.NoiDung[chung] == noiDung[chung]) chung++;

        _tinDangGo = tin;
        _noiDungDayDu = noiDung;
        _viTriGo = chung;
        _buocGo = Math.Max(1, (noiDung.Length - chung) / 150);   // câu dài vẫn xong trong vài giây
        if (chung >= noiDung.Length)
        {
            HoanTatGoChu();
            return;
        }
        tin.NoiDung = noiDung[..chung];
        _boGoChu.Start();
    }

    private void GoTiep()
    {
        if (_tinDangGo is null)
        {
            _boGoChu.Stop();
            return;
        }

        _viTriGo = Math.Min(_noiDungDayDu.Length, _viTriGo + _buocGo);
        // Không cắt đôi một cặp surrogate (emoji).
        if (_viTriGo < _noiDungDayDu.Length && char.IsLowSurrogate(_noiDungDayDu[_viTriGo])) _viTriGo++;

        if (_viTriGo >= _noiDungDayDu.Length) HoanTatGoChu();
        else _tinDangGo.NoiDung = _noiDungDayDu[.._viTriGo];
    }

    private void HoanTatGoChu()
    {
        _boGoChu.Stop();
        if (_tinDangGo is not null) _tinDangGo.NoiDung = _noiDungDayDu;
        _tinDangGo = null;
    }
}
