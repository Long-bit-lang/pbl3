using HoSoMat.DTO;
using HoSoMat.GUI.Converters;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Một dòng của bảng tài khoản: <see cref="TaiKhoanDTO"/> cùng các cột suy ra.</summary>
public sealed class QuanLyTaiKhoanDong(TaiKhoanDTO tk)
{
    public TaiKhoanDTO Tk { get; } = tk;

    public string VaiTroHienThi => MaSangChuConverter.Doi(Tk.TenVaiTro);

    /// <summary>Thời điểm hết khóa tạm (do đăng nhập sai nhiều lần); null nếu không còn bị khóa.</summary>
    public DateTime? KhoaTamDen => Tk.KhoaDen > DateTime.Now ? Tk.KhoaDen : null;

    public string TrangThaiHienThi => !Tk.TrangThai ? "Bị khóa" : KhoaTamDen is not null ? "Khóa tạm" : "Hoạt động";
}
