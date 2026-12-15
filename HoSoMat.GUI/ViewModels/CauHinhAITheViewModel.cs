using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;
using HoSoMat.GUI.Converters;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Một thẻ cấu hình AI (một loại agent) trên màn hình Cấu hình AI; tự có trạng thái chờ/lỗi riêng.</summary>
public partial class CauHinhAITheViewModel : ViewModelBase
{
    private static readonly string[] GoiYOllama = { MacDinhAI.ModelOllama, "qwen3:4b", "qwen3:14b", "llama3.1:8b" };
    private static readonly string[] GoiYClaude =
        { MacDinhAI.ModelClaudeGoiNhieu, "claude-sonnet-5-5", MacDinhAI.ModelClaudeManh };

    private readonly AdminService _admin;
    private bool _dangNap;   // đang nạp từ CSDL: không tự đổi model theo nhà cung cấp

    public CauHinhAITheViewModel(AdminService admin, CauHinhAIDTO cauHinh)
    {
        _admin = admin;
        MaAgent = cauHinh.LoaiAgent;
        NapTu(cauHinh);
    }

    public string MaAgent { get; }

    public string TenAgent => MaSangChuConverter.Doi(MaAgent);

    public string MoTaAgent => MaAgent switch
    {
        LoaiAgent.NPC => "Nhập vai nhân vật khi người chơi thẩm vấn.",
        LoaiAgent.TroLy => "Đưa gợi ý điều tra trong sổ tay.",
        LoaiAgent.ThamPhan => "Chấm lập luận khi người chơi nộp kết luận.",
        LoaiAgent.BienKich => "Sinh bản nháp vụ án trong xưởng biên kịch.",
        _ => "",
    };

    public IReadOnlyList<string> DsNhaCungCap => NhaCungCapAI.TatCa;

    /// <summary>Gợi ý cho ô Model (người dùng vẫn gõ được tên khác).</summary>
    public ObservableCollection<string> DsModel { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LaClaude))]
    private string _nhaCungCap = NhaCungCapAI.Ollama;

    [ObservableProperty]
    private string _model = "";

    // Ô số để dạng chuỗi để báo lỗi rõ ràng khi nhập sai, thay vì lặng lẽ giữ giá trị cũ.
    [ObservableProperty]
    private string _maxTokens = "";

    [ObservableProperty]
    private string _soLuotToiDa = "";

    [ObservableProperty]
    private string _thoiGianCho = "";

    [ObservableProperty]
    private bool _batAI;

    /// <summary>null: CSDL chưa có dòng cấu hình này, đang hiện giá trị mặc định.</summary>
    [ObservableProperty]
    private DateTime? _ngayCapNhat;

    [ObservableProperty]
    private KetQuaKetNoiAIDTO? _ketQua;

    public bool LaClaude => NhaCungCap == NhaCungCapAI.Claude;

    partial void OnNhaCungCapChanged(string value)
    {
        if (_dangNap) return;
        KetQua = null;
        Model = !LaClaude ? MacDinhAI.ModelOllama
            : MaAgent is LoaiAgent.ThamPhan or LoaiAgent.BienKich ? MacDinhAI.ModelClaudeManh
            : MacDinhAI.ModelClaudeGoiNhieu;
        CapNhatDsModel();
    }

    private void NapTu(CauHinhAIDTO c)
    {
        _dangNap = true;
        NhaCungCap = c.NhaCungCap;
        Model = c.Model;
        MaxTokens = c.MaxTokens.ToString(CultureInfo.InvariantCulture);
        SoLuotToiDa = c.SoLuotToiDaMoiNgay.ToString(CultureInfo.InvariantCulture);
        ThoiGianCho = c.ThoiGianChoGiay.ToString(CultureInfo.InvariantCulture);
        BatAI = c.BatAI;
        NgayCapNhat = c.MaCauHinh == 0 ? null : c.NgayCapNhat;
        _dangNap = false;
        CapNhatDsModel();
    }

    private void CapNhatDsModel()
    {
        var dangNhap = Model;   // ComboBox sửa được có thể xóa chữ khi danh sách thay đổi
        DsModel.Clear();
        foreach (var m in (LaClaude ? GoiYClaude : GoiYOllama).Concat(KetQua?.DanhSachModel ?? []).Distinct())
            DsModel.Add(m);
        Model = dangNhap;
    }

    [RelayCommand]
    private Task LuuAsync() => ChayAsync(async () =>
    {
        var ketQua = await _admin.CapNhatCauHinhAIAsync(new CauHinhAIDTO
        {
            LoaiAgent = MaAgent,
            NhaCungCap = NhaCungCap,
            Model = Model,
            MaxTokens = DocSo(MaxTokens, "Số token tối đa"),
            SoLuotToiDaMoiNgay = DocSo(SoLuotToiDa, "Số lượt tối đa mỗi ngày"),
            ThoiGianChoGiay = DocSo(ThoiGianCho, "Thời gian chờ"),
            BatAI = BatAI,
        });
        NapTu(ketQua);
    }, "Đã lưu cấu hình.");

    [RelayCommand]
    private Task KiemTraAsync(CancellationToken ct) => ChayAsync(async () =>
    {
        KetQua = null;
        KetQua = await _admin.KiemTraKetNoiAsync(NhaCungCap, Model, ct);
        CapNhatDsModel();
    });

    [RelayCommand]
    private void ChonModel(string ten) => Model = ten;

    private static int DocSo(string chuoi, string tenTruong)
        => int.TryParse(chuoi.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var so)
            ? so
            : throw new NghiepVuException($"{tenTruong} phải là số nguyên.");
}
