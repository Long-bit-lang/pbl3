using HoSoMat.DTO;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Một thẻ vụ án ở sảnh.</summary>
public sealed class SanhVuAnThe
{
    public SanhVuAnThe(VuAnTomTatDTO vuAn) => VuAn = vuAn;

    public VuAnTomTatDTO VuAn { get; }

    public string ThongTinPhu => $"{VuAn.SoNghiPham} nghi phạm · Biên kịch: {VuAn.TenNguoiTao}";

    public string DiemHienThi => VuAn.DiemCaoNhat is int diem ? $"Điểm cao nhất: {diem}" : "Chưa có điểm";

    /// <summary>Đã kết thúc ít nhất một lượt: nút là "Chơi lại", kèm ghi chú về xếp hạng.</summary>
    public bool LaChoiLai => VuAn.TrangThaiCuaToi is TrangThaiCuaNguoiChoi.DaPha or TrangThaiCuaNguoiChoi.ThatBai;

    public string NhanNut => VuAn.TrangThaiCuaToi switch
    {
        TrangThaiCuaNguoiChoi.DangChoi => "Tiếp tục điều tra",
        TrangThaiCuaNguoiChoi.ChuaChoi => "Bắt đầu",
        _ => "Chơi lại",
    };
}
