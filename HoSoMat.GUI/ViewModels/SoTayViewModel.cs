using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;
using HoSoMat.GUI.Converters;
using HoSoMat.GUI.Services;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Sổ tay điều tra (UC08) và gợi ý của trợ lý (UC09). Ghi chú và gợi ý đã nhận nằm trong CSDL.</summary>
public partial class SoTayViewModel : ViewModelBase
{
    // Yêu cầu gợi ý đang chạy (lượt đã bị trừ ngay khi gửi): sổ tay mở lại chờ chung yêu cầu này
    // thay vì cho xin thêm khi chưa có kết quả.
    private static readonly Dictionary<(int MaTaiKhoan, int MaLuotChoi), Task<GoiYDTO>> GoiYDangCho = new();

    private readonly GameService _game;
    private readonly PhienLamViec _phien;
    private readonly IDieuHuong _dieuHuong;
    private readonly IHopThoai _hopThoai;

    private int _maTaiKhoan;
    private int _maLuot;
    private string _ghiChuDaLuu = "";
    private bool _daDocGhiChu;   // chưa đọc được ghi chú cũ thì không ghi đè
    private bool _daRoi;

    public SoTayViewModel(GameService game, PhienLamViec phien, IDieuHuong dieuHuong, IHopThoai hopThoai)
    {
        _game = game;
        _phien = phien;
        _dieuHuong = dieuHuong;
        _hopThoai = hopThoai;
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
            var hienTruong = await _game.LayHienTruongAsync(ma);
            if (_daRoi) return;
            TenVuAn = hienTruong.TenVuAn;
            DangDieuTra = hienTruong.LuotChoi.TrangThai == TrangThaiLuotChoi.DangChoi;

            await TaiSoTayAsync(docGhiChu: true);

            // Yêu cầu gửi trước khi rời sổ tay vẫn đang chạy: chờ tiếp và hiện kết quả ở màn này.
            if (GoiYDangCho.TryGetValue((_maTaiKhoan, _maLuot), out var dangCho)) await ChoGoiYAsync(dangCho);
            else DangChoGoiY = false;
        });
    }

    /// <summary>Rời bằng menu, Quay lại, Đăng xuất hay đóng cửa sổ: lưu ghi chú khi phiên đăng nhập còn hiệu lực.</summary>
    public override bool CoTheRoi()
    {
        try
        {
            LuuGhiChuNeuDoi();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            if (!_hopThoai.XacNhan($"Không lưu được ghi chú: {ex.Message}\nVẫn rời sổ tay và bỏ phần ghi chú chưa lưu?",
                    "Ghi chú"))
                return false;
            _daDocGhiChu = false;   // đã chấp nhận bỏ: KhiRoi không thử lưu lại
            return true;
        }
    }

    public override void KhiRoi()
    {
        _daRoi = true;
        try
        {
            LuuGhiChuNeuDoi();   // rời sang Thẩm vấn/Kết luận ngay từ sổ tay (không qua CoTheRoi)
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            _hopThoai.Loi("Không lưu được ghi chú: " + ex.Message);
        }
    }

    partial void OnGhiChuChanged(string value)
        => TrangThaiGhiChu = value == _ghiChuDaLuu ? "" : "Chưa lưu";

    /// <summary>Tải sổ tay (gồm gợi ý đã nhận); <paramref name="docGhiChu"/> = true thì nạp cả ghi chú đã lưu.</summary>
    private async Task TaiSoTayAsync(bool docGhiChu = false)
    {
        var soTay = await _game.LaySoTayAsync(_maLuot);
        if (_daRoi) return;

        if (docGhiChu)
        {
            GhiChu = _ghiChuDaLuu = soTay.GhiChu;
            _daDocGhiChu = true;
        }

        DsNhom.Clear();
        foreach (var nhom in soTay.ManhMois
                     .GroupBy(m => m.Loai)
                     .OrderBy(g => ThuTuLoai(g.Key)))
            DsNhom.Add(new SoTayNhomManhMoi($"{MaSangChuConverter.Doi(nhom.Key)} ({nhom.Count()})", nhom.ToList()));

        DsNhanVat.Clear();
        foreach (var nhanVat in soTay.NhanVats) DsNhanVat.Add(nhanVat);

        DsGoiY.Clear();
        foreach (var goiY in soTay.GoiYs) DsGoiY.Add(new SoTayGoiY(goiY.CapDo, goiY.NoiDung, goiY.LaDuPhong));
        ChuaCoGoiY = DsGoiY.Count == 0;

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
            var maLuot = _maLuot;
            var khoa = (_maTaiKhoan, maLuot);
            // Không cho hủy: lượt gợi ý bị tính ngay khi gửi; BLL lưu gợi ý kể cả khi người chơi đã rời sổ tay.
            var yeuCau = Task.Run(() => _game.YeuCauGoiYAsync(maLuot));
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

    /// <summary>Chờ một yêu cầu gợi ý (vừa gửi, hoặc gửi trước khi rời sổ tay) rồi tải lại sổ tay.</summary>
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

            await TaiSoTayAsync();   // gợi ý vừa nhận đã được lưu cùng các gợi ý trước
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

    /// <summary>Lưu ghi chú nếu đã đổi. Chờ đồng bộ vì rời màn hình và đóng cửa sổ là sự kiện đồng bộ.</summary>
    private void LuuGhiChuNeuDoi()
    {
        if (!_daDocGhiChu || GhiChu == _ghiChuDaLuu) return;
        var noiDung = GhiChu;
        // Task.Run: chờ ngoài luồng giao diện để không khóa chết với SynchronizationContext của WPF.
        Task.Run(() => _game.LuuGhiChuAsync(_maLuot, noiDung)).GetAwaiter().GetResult();
        _ghiChuDaLuu = noiDung;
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
