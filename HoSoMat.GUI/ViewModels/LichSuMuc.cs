using HoSoMat.DTO;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Một dòng trong "Lịch sử của tôi".</summary>
public sealed class LichSuLuot
{
    public LichSuLuot(LuotChoiDTO luot) => Luot = luot;

    public LuotChoiDTO Luot { get; }

    public string DiemHienThi => Luot.Diem?.ToString() ?? "—";

    public bool DangChoi => Luot.TrangThai == TrangThaiLuotChoi.DangChoi;

    public bool CoKetQua => Luot.TrangThai is TrangThaiLuotChoi.Thang or TrangThaiLuotChoi.Thua;
}

/// <summary>Một dòng bảng xếp hạng; <see cref="LaToi"/> để tô nổi người đang đăng nhập.</summary>
public sealed record LichSuHang(BangXepHangDTO Dong, bool LaToi);
