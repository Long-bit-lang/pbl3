using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;
using HoSoMat.GUI.Converters;
using HoSoMat.GUI.Services;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Sổ tay điều tra (UC08) và gợi ý của trợ lý (UC09).</summary>
public partial class SoTayViewModel : ViewModelBase
{
    // Gợi ý không được lưu trong CSDL: giữ lại trong phiên chạy để rời màn hình không mất lượt đã trả điểm.
    private static readonly Dictionary<(int MaTaiKhoan, int MaLuotChoi), List<SoTayGoiY>> GoiYDaNhan = new();

    // Yêu cầu gợi ý đang chạy (lượt đã bị trừ ngay khi gửi): sổ tay mở lại chờ chung yêu cầu này,
    // không cho xin thêm để khỏi bị trừ hai lần.
    private static readonly Dictionary<(int MaTaiKhoan, int MaLuotChoi), Task<GoiYDTO>> GoiYDangCho = new();

    private readonly GameService _game;
    private readonly PhienLamViec _phien;
    private readonly IDieuHuong _dieuHuong;
    private readonly IHopThoai _hopThoai;
    private readonly GhiChuCucBo _ghiChuCucBo;

    private int _maTaiKhoan;
    private int _maLuot;
    private string _ghiChuDaLuu = "";
    private bool _daDocGhiChu;   // chưa đọc được ghi chú cũ thì không ghi đè
    private bool _daRoi;

    public SoTayViewModel(GameService game, PhienLamViec phien, IDieuHuong dieuHuong, IHopThoai hopThoai,
        GhiChuCucBo ghiChuCucBo)
    {
        _game = game;
        _phien = phien;
        _dieuHuong = dieuHuong;
        _hopThoai = hopThoai;
        _ghiChuCucBo = ghiChuCucBo;
    }

    public override string TieuDe => "Sổ tay điều tra";

    public ObservableCollection<SoTayNhomManhMoi> DsNhom { get; } = new();
    public ObservableCollection<NhanVatCongKhaiDTO> DsNhanVat { get; } = new();
    public ObservableCollection<SoTayGoiY> DsGoiY { get; } = new();

    [ObservableProperty] private string _tenVuAn = "";
    [ObservableProperty] private int _soManhMoi;
    [ObservableProperty] private int _soCauHoi;
    [ObservableProperty] private bool _khongCoManhMoi;
    [ObservableProperty] private bool _chuaCoGoiY = true;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(XinGoiYCommand))]
    private bool _dangChoGoiY;
    [ObservableProperty] private string _ghiChu = "";
    [ObservableProperty] private string _trangThaiGhiChu = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NhanNutGoiY))]
    [NotifyCanExecuteChangedFor(nameof(XinGoiYCommand))]
    private int _soGoiYConLai;

    [ObservableProperty] private int _soGoiYDaDung;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(XinGoiYCommand), nameof(KetLuanCommand))]
    private bool _dangDieuTra;

    public string NhanNutGoiY => $"Gợi ý (còn {SoGoiYConLai})";

    public override Task KhiMoAsync(object? thamSo)
    {
        if (thamSo is not int ma)
        {
            ThongBaoLoi = "Thiếu mã lượt chơi.";
            return Task.CompletedTask;
        }
        _maLuot = ma;
        _maTaiKhoan = _phien.NguoiDung?.MaTaiKhoan ?? 0;
        DangChoGoiY = GoiYDangCho.ContainsKey((_maTaiKhoan, _maLuot));   // khóa nút gợi ý ngay từ đầu

        return ChayAsync(async () =>
        {
            string? loiGhiChu = null;
            try
            {
                GhiChu = _ghiChuDaLuu = _ghiChuCucBo.Doc(_maTaiKhoan, _maLuot);
                _daDocGhiChu = true;
                TrangThaiGhiChu = "";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                loiGhiChu = "Không đọc được ghi chú đã lưu: " + ex.Message;
            }

            var hienTruong = await _game.LayHienTruongAsync(ma);
            if (_daRoi) return;
            TenVuAn = hienTruong.TenVuAn;
            DangDieuTra = hienTruong.LuotChoi.TrangThai == TrangThaiLuotChoi.DangChoi;

            await TaiSoTayAsync();
            HienGoiYDaNhan();
            if (loiGhiChu is not null) ThongBaoLoi = loiGhiChu;

            // Yêu cầu gửi trước khi rời sổ tay vẫn đang chạy: chờ tiếp và hiện kết quả ở màn này.
            if (GoiYDangCho.TryGetValue((_maTaiKhoan, _maLuot), out var dangCho)) await ChoGoiYAsync(dangCho);
            else DangChoGoiY = false;
        });
    }

    public override void KhiRoi()
    {
        _daRoi = true;
        try
        {
            LuuGhiChuNeuDoi();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            _hopThoai.Loi("Không lưu được ghi chú: " + ex.Message);
        }
    }

    partial void OnGhiChuChanged(string value)
        => TrangThaiGhiChu = value == _ghiChuDaLuu ? "" : "Chưa lưu";

    private async Task TaiSoTayAsync()
    {
        var soTay = await _game.LaySoTayAsync(_maLuot);
        if (_daRoi) return;

        DsNhom.Clear();
        foreach (var nhom in soTay.ManhMois
                     .GroupBy(m => m.Loai)
                     .OrderBy(g => ThuTuLoai(g.Key)))
            DsNhom.Add(new SoTayNhomManhMoi($"{MaSangChuConverter.Doi(nhom.Key)} ({nhom.Count()})", nhom.ToList()));

        DsNhanVat.Clear();
        foreach (var nhanVat in soTay.NhanVats) DsNhanVat.Add(nhanVat);

        SoManhMoi = soTay.ManhMois.Count;
        KhongCoManhMoi = SoManhMoi == 0;
        SoCauHoi = soTay.SoCauHoiDaHoi;
        SoGoiYDaDung = soTay.SoGoiYDaDung;
        SoGoiYConLai = soTay.SoGoiYConLai;
    }

    private static int ThuTuLoai(string loai)
    {
        for (var i = 0; i < LoaiManhMoi.TatCa.Count; i++)
            if (LoaiManhMoi.TatCa[i] == loai) return i;
        return LoaiManhMoi.TatCa.Count;
    }

    private void HienGoiYDaNhan()
    {
        DsGoiY.Clear();
        if (GoiYDaNhan.TryGetValue((_maTaiKhoan, _maLuot), out var ds))
            foreach (var goiY in ds) DsGoiY.Add(goiY);
        ChuaCoGoiY = DsGoiY.Count == 0;
    }

    private bool CoTheXinGoiY() => DangDieuTra && SoGoiYConLai > 0 && !DangChoGoiY;

    [RelayCommand(CanExecute = nameof(CoTheXinGoiY))]
    private async Task XinGoiYAsync()
    {
        var cauHoi = $"Dùng một lượt gợi ý sẽ bị trừ {LuatChoi.PhatMoiGoiY} điểm và không hoàn lại (còn {SoGoiYConLai} lượt).";
        if (SoGoiYConLai == 1)
            cauHoi += "\nĐây là gợi ý cuối cùng: trợ lý có thể trao thêm một manh mối bạn còn thiếu.";
        if (!_hopThoai.XacNhan(cauHoi + "\nBạn muốn dùng gợi ý chứ?", "Xin gợi ý")) return;

        await ChayAsync(async () =>
        {
            var khoa = (_maTaiKhoan, _maLuot);
            var yeuCau = GuiYeuCauGoiYAsync(khoa);
            GoiYDangCho[khoa] = yeuCau;
            try
            {
                await ChoGoiYAsync(yeuCau);
            }
            finally
            {
                GoiYDangCho.Remove(khoa);
            }
        });
    }

    /// <summary>Gọi trợ lý và nhớ nội dung gợi ý, kể cả khi người chơi đã rời sổ tay.</summary>
    private async Task<GoiYDTO> GuiYeuCauGoiYAsync((int MaTaiKhoan, int MaLuotChoi) khoa)
    {
        // Không cho hủy: lượt gợi ý đã bị tính ngay khi gửi yêu cầu.
        var goiY = await Task.Run(() => _game.YeuCauGoiYAsync(khoa.MaLuotChoi));
        if (!GoiYDaNhan.TryGetValue(khoa, out var ds)) GoiYDaNhan[khoa] = ds = new List<SoTayGoiY>();
        ds.Add(new SoTayGoiY(LuatChoi.SoGoiYToiDa - goiY.SoGoiYConLai, goiY.NoiDung, goiY.LaDuPhong));
        return goiY;
    }

    /// <summary>Chờ một yêu cầu gợi ý (vừa gửi, hoặc gửi trước khi rời sổ tay) rồi hiện kết quả.</summary>
    private async Task ChoGoiYAsync(Task<GoiYDTO> yeuCau)
    {
        DangChoGoiY = true;
        try
        {
            GoiYDTO goiY;
            try
            {
                goiY = await yeuCau;
            }
            catch
            {
                // Lượt gợi ý có thể đã bị tính trước khi lỗi: đọc lại số lượt còn lại.
                if (!_daRoi)
                {
                    try { await TaiSoTayAsync(); }
                    catch (Exception ex) { Debug.WriteLine(ex); }
                }
                throw;
            }
            if (_daRoi) return;

            HienGoiYDaNhan();
            await TaiSoTayAsync();
            if (goiY.ManhMoiMoi is not null)
                ThongBao = $"Trợ lý đã thêm manh mối vào sổ tay: {goiY.ManhMoiMoi.TenManhMoi}";
        }
        finally
        {
            DangChoGoiY = false;
        }
    }

    [RelayCommand]
    private Task LuuGhiChuAsync() => ChayAsync(() =>
    {
        LuuGhiChuNeuDoi();
        return Task.CompletedTask;
    });

    private void LuuGhiChuNeuDoi()
    {
        if (!_daDocGhiChu || GhiChu == _ghiChuDaLuu) return;
        _ghiChuCucBo.Luu(_maTaiKhoan, _maLuot, GhiChu);
        _ghiChuDaLuu = GhiChu;
        TrangThaiGhiChu = "Đã lưu";
    }

    [RelayCommand]
    private Task ThamVanNhanVatAsync(NhanVatCongKhaiDTO? nhanVat)
        => nhanVat is null || !DangDieuTra
            ? Task.CompletedTask
            : _dieuHuong.DiToiAsync<ThamVanViewModel>(new ThamSoThamVan(_maLuot, nhanVat.MaNhanVat));

    [RelayCommand(CanExecute = nameof(DangDieuTra))]
    private Task KetLuanAsync() => _dieuHuong.DiToiAsync<KetLuanViewModel>(_maLuot);
}
