using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;
using HoSoMat.GUI.Converters;
using HoSoMat.GUI.Services;

namespace HoSoMat.GUI.ViewModels;

/// <summary>
/// Xưởng biên kịch AI (UC16–UC17): gửi yêu cầu cho agent biên kịch, xem bản nháp, sửa JSON, duyệt hoặc từ chối.
/// </summary>
public partial class XuongBienKichViewModel : ViewModelBase
{
    private readonly DraftService _draftService;
    private readonly IDieuHuong _dieuHuong;
    private readonly IHopThoai _hopThoai;

    private CancellationTokenSource? _huySinh;
    private DispatcherTimer? _dongHo;
    private DateTime _batDauSinh;
    private bool _dangDongBo;   // đang tự đổi lựa chọn trong danh sách: không coi là người dùng chọn
    private bool _daRoi;

    public XuongBienKichViewModel(DraftService draftService, IDieuHuong dieuHuong, IHopThoai hopThoai)
    {
        _draftService = draftService;
        _dieuHuong = dieuHuong;
        _hopThoai = hopThoai;
    }

    public override string TieuDe => "Xưởng biên kịch AI";

    // ----- Form yêu cầu -----

    [ObservableProperty] private string _boiCanh = "";
    [ObservableProperty] private string _thoiDai = "Hiện đại";
    [ObservableProperty] private int _soNghiPham = 4;
    [ObservableProperty] private int _doKho = 3;
    [ObservableProperty] private string _ghiChuThem = "";

    public int[] DsSoNghiPham { get; } = { 3, 4, 5 };
    public int[] DsDoKho { get; } = { 1, 2, 3, 4, 5 };
    public string[] DsThoiDai { get; } = { "Hiện đại", "Thập niên 1990", "Thời Pháp thuộc", "Thời phong kiến", "Tương lai gần" };

    // ----- Danh sách và chi tiết -----

    public ObservableCollection<BanNhapVuAnDTO> DsBanNhap { get; } = new();

    public List<XuongBienKichLoc> DsLoc { get; } = new()
    {
        new("", "Tất cả bản nháp"),
        new(TrangThaiBanNhap.ChoDuyet, MaSangChuConverter.Doi(TrangThaiBanNhap.ChoDuyet)),
        new(TrangThaiBanNhap.DaDuyet, MaSangChuConverter.Doi(TrangThaiBanNhap.DaDuyet)),
        new(TrangThaiBanNhap.TuChoi, MaSangChuConverter.Doi(TrangThaiBanNhap.TuChoi)),
    };

    [ObservableProperty] private string _locTrangThai = "";
    [ObservableProperty] private bool _chuaCoBanNhap;
    [ObservableProperty] private BanNhapVuAnDTO? _banNhapDangChon;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HienForm), nameof(HienChiTiet))]
    [NotifyCanExecuteChangedFor(nameof(DuyetCommand), nameof(TuChoiCommand), nameof(LuuJsonCommand),
        nameof(KhoiPhucJsonCommand))]
    private XuongBienKichChiTiet? _chiTiet;

    [ObservableProperty] private string _noiDungJsonSua = "";
    [ObservableProperty] private int _tabDangChon;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HienForm), nameof(HienChiTiet))]
    private bool _dangSinh;

    [ObservableProperty] private string _thoiGianCho = "";

    public bool HienForm => !DangSinh && ChiTiet is null;
    public bool HienChiTiet => !DangSinh && ChiTiet is not null;

    private bool JsonDaSua => ChiTiet is { ChoDuyet: true } ct && NoiDungJsonSua != ct.BanNhap.NoiDungJson;
    private bool CoTheSua => ChiTiet is { ChoDuyet: true };
    private bool CoTheDuyet => ChiTiet?.BanNhap.CoTheDuyet == true;

    public override Task KhiMoAsync(object? thamSo) => ChayAsync(() => TaiDanhSachAsync(null));

    public override void KhiRoi()
    {
        _daRoi = true;
        _huySinh?.Cancel();
        _dongHo?.Stop();
    }

    // =====================================================================
    // Danh sách
    // =====================================================================

    /// <summary>
    /// Tải lại danh sách theo bộ lọc và chọn bản nháp chỉ định (null: không chọn).
    /// boLocNeuKhongThay: bản nháp vừa đổi trạng thái không còn khớp bộ lọc thì chuyển về "Tất cả".
    /// </summary>
    private async Task TaiDanhSachAsync(int? maChon, bool boLocNeuKhongThay = true)
    {
        var ds = await _draftService.LayDanhSachAsync(LocTrangThai.Length == 0 ? null : LocTrangThai);

        if (boLocNeuKhongThay && maChon is not null && LocTrangThai.Length > 0 && ds.All(b => b.MaBanNhap != maChon))
        {
            _dangDongBo = true;
            LocTrangThai = "";
            _dangDongBo = false;
            ds = await _draftService.LayDanhSachAsync();
        }

        _dangDongBo = true;
        DsBanNhap.Clear();
        foreach (var b in ds) DsBanNhap.Add(b);
        BanNhapDangChon = DsBanNhap.FirstOrDefault(b => b.MaBanNhap == maChon);
        _dangDongBo = false;
        ChuaCoBanNhap = DsBanNhap.Count == 0;
        HienThi(BanNhapDangChon);
    }

    private void HienThi(BanNhapVuAnDTO? banNhap)
    {
        if (banNhap?.MaBanNhap != ChiTiet?.BanNhap.MaBanNhap) TabDangChon = 0;
        ChiTiet = banNhap is null ? null : XuongBienKichChiTiet.Tu(banNhap);
        NoiDungJsonSua = banNhap?.NoiDungJson ?? "";
    }

    partial void OnLocTrangThaiChanged(string? oldValue, string newValue)
    {
        if (!_dangDongBo) _ = DoiBoLocAsync(oldValue ?? "");
    }

    private async Task DoiBoLocAsync(string locCu)
    {
        await Task.Yield();
        if (JsonDaSua && !HoiBoJson())
        {
            _dangDongBo = true;
            LocTrangThai = locCu;
            _dangDongBo = false;
            return;
        }
        var ma = ChiTiet?.BanNhap.MaBanNhap;
        await ChayAsync(() => TaiDanhSachAsync(ma, boLocNeuKhongThay: false));
    }

    partial void OnBanNhapDangChonChanged(BanNhapVuAnDTO? oldValue, BanNhapVuAnDTO? newValue)
    {
        if (!_dangDongBo && newValue is not null) _ = ChonBanNhapAsync(oldValue, newValue);
    }

    private async Task ChonBanNhapAsync(BanNhapVuAnDTO? cu, BanNhapVuAnDTO moi)
    {
        await Task.Yield();   // để ListBox cập nhật xong rồi mới hỏi / trả lại lựa chọn cũ
        if (!ReferenceEquals(BanNhapDangChon, moi) || moi.MaBanNhap == ChiTiet?.BanNhap.MaBanNhap) return;
        if (JsonDaSua && !HoiBoJson())
        {
            _dangDongBo = true;
            BanNhapDangChon = cu;
            _dangDongBo = false;
            return;
        }
        HienThi(moi);
    }

    public override bool CoTheRoi()
        => DangSinh
            ? _hopThoai.XacNhan("Đang sinh bản nháp, rời màn hình sẽ hủy việc này. Vẫn rời đi?", "Đang sinh bản nháp")
            : !JsonDaSua || HoiBoJson();

    private bool HoiBoJson()
        => _hopThoai.XacNhan("Bạn đã sửa JSON nhưng chưa lưu. Bỏ các thay đổi đó?", "Chưa lưu");

    /// <summary>Về form yêu cầu.</summary>
    [RelayCommand]
    private void YeuCauMoi()
    {
        if (JsonDaSua && !HoiBoJson()) return;
        _dangDongBo = true;
        BanNhapDangChon = null;
        _dangDongBo = false;
        HienThi(null);
    }

    [RelayCommand]
    private void DungLaiYeuCau()
    {
        if (ChiTiet is null || XuongBienKichChiTiet.DocYeuCau(ChiTiet.BanNhap.YeuCauDauVao) is not { } yc) return;
        if (JsonDaSua && !HoiBoJson()) return;
        BoiCanh = yc.BoiCanh ?? "";
        ThoiDai = yc.ThoiDai ?? "";
        SoNghiPham = yc.SoNghiPham;
        DoKho = yc.DoKho;
        GhiChuThem = yc.GhiChuThem ?? "";
        _dangDongBo = true;
        BanNhapDangChon = null;
        _dangDongBo = false;
        HienThi(null);
    }

    // =====================================================================
    // Sinh bản nháp (chờ lâu, hủy được)
    // =====================================================================

    [RelayCommand]
    private async Task SinhAsync()
    {
        if (string.IsNullOrWhiteSpace(BoiCanh))
        {
            ThongBaoLoi = "Vui lòng nhập bối cảnh cho vụ án.";
            return;
        }

        var yeuCau = new YeuCauSinhVuAnDTO
        {
            BoiCanh = BoiCanh.Trim(),
            ThoiDai = ThoiDai.Trim(),
            SoNghiPham = SoNghiPham,
            DoKho = DoKho,
            GhiChuThem = string.IsNullOrWhiteSpace(GhiChuThem) ? null : GhiChuThem.Trim(),
        };

        using var huy = new CancellationTokenSource();
        _huySinh = huy;
        BatDauDemGio();
        DangSinh = true;
        BanNhapVuAnDTO? moi = null;
        try
        {
            await ChayAsync(async () => moi = await _draftService.SinhBanNhapAsync(yeuCau, huy.Token));
        }
        finally
        {
            _dongHo?.Stop();
            _huySinh = null;
            DangSinh = false;
        }

        if (moi is null || _daRoi) return;
        await ChayAsync(() => TaiDanhSachAsync(moi.MaBanNhap), moi.KiemTra.HopLe
            ? "Đã sinh bản nháp. Hãy đọc kỹ trước khi duyệt."
            : "Đã sinh bản nháp nhưng còn lỗi nhất quán: hãy sửa ở tab JSON hoặc sinh lại.");
    }

    [RelayCommand]
    private void Huy() => _huySinh?.Cancel();

    private void BatDauDemGio()
    {
        _batDauSinh = DateTime.Now;
        ThoiGianCho = "Đã chờ 00:00";
        if (_dongHo is null)
        {
            _dongHo = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _dongHo.Tick += (_, _) =>
            {
                var cho = DateTime.Now - _batDauSinh;
                ThoiGianCho = $"Đã chờ {(int)cho.TotalMinutes:00}:{cho.Seconds:00}";
            };
        }
        _dongHo.Start();
    }

    // =====================================================================
    // Sửa JSON, duyệt, từ chối
    // =====================================================================

    [RelayCommand(CanExecute = nameof(CoTheSua))]
    private async Task LuuJsonAsync()
    {
        if (ChiTiet is not { } ct) return;
        await ChayAsync(async () =>
        {
            var banNhap = await _draftService.CapNhatNoiDungAsync(ct.BanNhap.MaBanNhap, NoiDungJsonSua);
            HienThi(banNhap);   // nhận bản JSON đã chuẩn hóa nên không còn coi là "đang sửa"
            await TaiDanhSachAsync(banNhap.MaBanNhap);
        }, "Đã lưu và kiểm tra lại bản nháp.");
    }

    [RelayCommand(CanExecute = nameof(CoTheSua))]
    private void KhoiPhucJson() => NoiDungJsonSua = ChiTiet?.BanNhap.NoiDungJson ?? "";

    [RelayCommand(CanExecute = nameof(CoTheDuyet))]
    private async Task DuyetAsync()
    {
        if (ChiTiet is not { } ct) return;
        if (JsonDaSua)
        {
            ThongBaoLoi = "JSON đã sửa nhưng chưa lưu. Hãy bấm \"Lưu & kiểm tra lại\" hoặc \"Khôi phục\" trước khi duyệt.";
            return;
        }
        if (!_hopThoai.XacNhan(
                $"Duyệt bản nháp \"{ct.TenVuAn}\"?\n\nHệ thống sẽ tạo một vụ án mới (chưa xuất bản) từ nội dung này; " +
                "bản nháp AI sau đó không sửa được nữa.", "Duyệt bản nháp"))
            return;

        var maVuAn = 0;
        if (!await ChayAsync(async () => maVuAn = await _draftService.DuyetAsync(ct.BanNhap.MaBanNhap))) return;
        await ChayAsync(() => TaiDanhSachAsync(ct.BanNhap.MaBanNhap), "Đã duyệt bản nháp và tạo vụ án mới.");

        if (_hopThoai.XacNhan("Đã tạo vụ án mới. Mở trong Quản lý vụ án ngay?", "Duyệt thành công"))
            await _dieuHuong.DiToiAsync<QuanLyVuAnViewModel>((int?)maVuAn);
    }

    [RelayCommand(CanExecute = nameof(CoTheSua))]
    private async Task TuChoiAsync()
    {
        if (ChiTiet is not { } ct) return;
        var ghiChu = _hopThoai.NhapChuoi(
            "Lý do từ chối (không bắt buộc). Bản nháp đã từ chối thì không sửa hay duyệt được nữa.",
            "Từ chối bản nháp", nhieuDong: true);
        if (ghiChu is null) return;
        await ChayAsync(async () =>
        {
            await _draftService.TuChoiAsync(ct.BanNhap.MaBanNhap, ghiChu);
            await TaiDanhSachAsync(ct.BanNhap.MaBanNhap);
        }, "Đã từ chối bản nháp.");
    }

    [RelayCommand]
    private async Task MoVuAnAsync()
    {
        if (ChiTiet?.BanNhap.MaVuAnTao is not { } maVuAn || (JsonDaSua && !HoiBoJson())) return;
        await _dieuHuong.DiToiAsync<QuanLyVuAnViewModel>((int?)maVuAn);
    }
}
