using System.Collections.ObjectModel;
using System.Text.Encodings.Web;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;
using HoSoMat.GUI.Converters;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Quản trị viên xem nhật ký agent và thống kê lượt gọi AI theo ngày (UC20).</summary>
public partial class NhatKyAgentViewModel : ViewModelBase
{
    private const int SoDongToiDa = 500;
    private const double ChieuCaoCot = 110;   // chiều cao (pixel) của cột lớn nhất

    private static readonly JsonSerializerOptions TuyChonJson = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,   // giữ nguyên tiếng Việt khi hiển thị
    };

    private readonly AdminService _admin;
    private int _lanLoc;   // bỏ kết quả của lần lọc cũ khi đã có lần lọc mới hơn

    public NhatKyAgentViewModel(AdminService admin)
    {
        _admin = admin;
        DsLoaiAgent = LoaiAgent.TatCa
            .Select(l => new KeyValuePair<string, string>(l, MaSangChuConverter.Doi(l)))
            .Prepend(new KeyValuePair<string, string>("", "Tất cả agent"))
            .ToList();
    }

    public override string TieuDe => "Nhật ký agent";

    public IReadOnlyList<KeyValuePair<string, string>> DsLoaiAgent { get; }

    public ObservableCollection<AgentLogDTO> DsNhatKy { get; } = new();
    public ObservableCollection<ThongKeNgayDTO> DsThongKe { get; } = new();
    public ObservableCollection<NhatKyAgentCot> DsCot { get; } = new();

    // ----- Bộ lọc -----

    [ObservableProperty]
    private DateTime? _tuNgay = DateTime.Today.AddDays(-6);

    [ObservableProperty]
    private DateTime? _denNgay = DateTime.Today;

    [ObservableProperty]
    private string _loaiAgentLoc = "";

    [ObservableProperty]
    private bool _chiLoi;

    [ObservableProperty]
    private string _tuKhoa = "";

    // ----- Kết quả -----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TomTatChon), nameof(DauVaoHienThi), nameof(KetQuaHienThi))]
    private AgentLogDTO? _chon;

    [ObservableProperty]
    private bool _khongCoNhatKy;

    [ObservableProperty]
    private string _tomTatSoDong = "";

    [ObservableProperty]
    private string _khoangThongKe = "";

    [ObservableProperty]
    private bool _khongCoThongKe;

    [ObservableProperty]
    private int _tongLuotMoHinh;

    [ObservableProperty]
    private int _tongLuotTool;

    [ObservableProperty]
    private long _tongToken;

    [ObservableProperty]
    private int _tongLoi;

    public string TomTatChon => Chon is null ? "" :
        $"{Chon.ThoiDiem:dd/MM/yyyy HH:mm:ss} · {Chon.TenDangNhap} · {MaSangChuConverter.Doi(Chon.LoaiAgent)} · " +
        $"{Chon.TenTool ?? "gọi mô hình"} · {Chon.Model}" +
        (Chon.MaLuotChoi is int ma ? $" · lượt chơi #{ma}" : "");

    public string DauVaoHienThi => DinhDang(Chon?.DauVao);
    public string KetQuaHienThi => DinhDang(Chon?.KetQua);

    public override Task KhiMoAsync(object? thamSo) => LocAsync();

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task LocAsync() => ChayAsync(async () =>
    {
        int lan = ++_lanLoc;
        KhongCoNhatKy = KhongCoThongKe = false;

        var nhatKy = await _admin.LayNhatKyAsync(new BoLocAgentLogDTO
        {
            TuNgay = TuNgay,
            DenNgay = DenNgay,
            LoaiAgent = LoaiAgentLoc,
            ChiLoi = ChiLoi,
            TuKhoa = TuKhoa,
            SoDongToiDa = SoDongToiDa,
        });
        if (lan != _lanLoc) return;

        DsNhatKy.Clear();
        foreach (var dong in nhatKy) DsNhatKy.Add(dong);
        Chon = null;
        KhongCoNhatKy = DsNhatKy.Count == 0;
        TomTatSoDong = nhatKy.Count >= SoDongToiDa
            ? $"Chỉ hiện {SoDongToiDa} dòng mới nhất – hãy thu hẹp bộ lọc để xem phần còn lại."
            : $"{nhatKy.Count} dòng.";

        // Thống kê cần khoảng ngày cụ thể; để trống thì lấy 30 ngày gần nhất.
        var den = DenNgay ?? DateTime.Today;
        var tu = TuNgay ?? den.AddDays(-29);
        VeThongKe(new List<ThongKeNgayDTO>());   // xóa số cũ phòng khi khoảng ngày bị từ chối
        KhoangThongKe = "";
        var thongKe = await _admin.ThongKeTheoNgayAsync(tu, den);
        if (lan != _lanLoc) return;

        VeThongKe(thongKe);
        KhoangThongKe = $"Thống kê từ {tu:dd/MM/yyyy} đến {den:dd/MM/yyyy}, tính trên mọi agent " +
                        "(không áp dụng bộ lọc agent, chỉ lỗi, từ khóa).";
        KhongCoThongKe = TongLuotMoHinh + TongLuotTool == 0;
    });

    [RelayCommand]
    private Task DatLaiAsync()
    {
        TuNgay = DateTime.Today.AddDays(-6);
        DenNgay = DateTime.Today;
        LoaiAgentLoc = "";
        ChiLoi = false;
        TuKhoa = "";
        return LocAsync();
    }

    private void VeThongKe(List<ThongKeNgayDTO> ds)
    {
        TongLuotMoHinh = ds.Sum(d => d.SoLuotGoiMoHinh);
        TongLuotTool = ds.Sum(d => d.SoLuotGoiTool);
        TongToken = ds.Sum(d => d.TongTokenVao + d.TongTokenRa);
        TongLoi = ds.Sum(d => d.SoLoi);

        long maxLuot = ds.Select(d => (long)d.SoLuotGoiMoHinh).DefaultIfEmpty().Max();
        long maxToken = ds.Select(d => d.TongTokenVao + d.TongTokenRa).DefaultIfEmpty().Max();

        DsThongKe.Clear();
        DsCot.Clear();
        for (int i = 0; i < ds.Count; i++)
        {
            var d = ds[i];
            long token = d.TongTokenVao + d.TongTokenRa;
            bool cuoi = i == ds.Count - 1;   // chỉ ghi số ở cột lớn nhất và cột mới nhất
            DsThongKe.Add(d);
            DsCot.Add(new NhatKyAgentCot(
                d.Ngay.ToString("dd/MM"),
                Cao(d.SoLuotGoiMoHinh, maxLuot),
                Nhan(d.SoLuotGoiMoHinh, maxLuot, cuoi),
                $"{d.Ngay:dd/MM/yyyy}: {d.SoLuotGoiMoHinh:N0} lượt gọi mô hình",
                Cao(token, maxToken),
                Nhan(token, maxToken, cuoi),
                $"{d.Ngay:dd/MM/yyyy}: {token:N0} token (vào {d.TongTokenVao:N0}, ra {d.TongTokenRa:N0})"));
        }
    }

    private static double Cao(long giaTri, long lonNhat)
        => giaTri <= 0 ? 0 : Math.Max(2, ChieuCaoCot * giaTri / lonNhat);

    private static string Nhan(long giaTri, long lonNhat, bool cuoi)
    {
        if (giaTri <= 0 || (giaTri != lonNhat && !cuoi)) return "";
        // Rút gọn để nhãn không rộng hơn cột.
        if (giaTri >= 1_000_000) return $"{giaTri / 1_000_000.0:0.#}tr";
        if (giaTri >= 10_000) return $"{giaTri / 1000.0:0.#}k";
        return giaTri.ToString("N0");
    }

    /// <summary>JSON thì thụt lề cho dễ đọc, còn lại giữ nguyên.</summary>
    private static string DinhDang(string? noiDung)
    {
        if (string.IsNullOrWhiteSpace(noiDung)) return "(trống)";
        try
        {
            using var tai = JsonDocument.Parse(noiDung);
            return JsonSerializer.Serialize(tai.RootElement, TuyChonJson);
        }
        catch (JsonException)
        {
            return noiDung;
        }
    }
}
