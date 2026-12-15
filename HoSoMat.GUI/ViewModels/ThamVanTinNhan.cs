using CommunityToolkit.Mvvm.ComponentModel;
using HoSoMat.DTO;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Một bong bóng trong khung chat thẩm vấn.</summary>
public partial class ThamVanTinNhan : ObservableObject
{
    public bool LaNguoiChoi { get; init; }
    public string TenNguoiGui { get; init; } = "";
    public string? TenBangChung { get; init; }
    public DateTime ThoiGian { get; init; }

    /// <summary>Nội dung đang hiển thị (tăng dần khi nhân vật đang "gõ").</summary>
    [ObservableProperty]
    private string _noiDung = "";

    /// <summary>Đang chờ nhân vật trả lời và chưa có chữ nào.</summary>
    [ObservableProperty]
    private bool _dangCho;

    /// <summary>Câu trả lời có sẵn (AI tắt, hết lượt hoặc lỗi).</summary>
    [ObservableProperty]
    private bool _laDuPhong;

    public static ThamVanTinNhan Tu(TinNhanDTO tin, string tenNhanVat)
    {
        var laNguoiChoi = tin.NguoiGui != NguoiGuiTinNhan.NPC;
        return new ThamVanTinNhan
        {
            LaNguoiChoi = laNguoiChoi,
            TenNguoiGui = laNguoiChoi ? "Thám tử" : tenNhanVat,
            TenBangChung = tin.TenManhMoiDinhKem,
            ThoiGian = tin.ThoiGian,
            NoiDung = tin.NoiDung,
        };
    }
}
