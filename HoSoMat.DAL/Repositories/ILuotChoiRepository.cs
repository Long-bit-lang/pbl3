using HoSoMat.DAL.Entities;

namespace HoSoMat.DAL.Repositories;

public interface ILuotChoiRepository
{
    /// <summary>Kèm VuAn.</summary>
    Task<LuotChoi?> LayTheoIdAsync(int maLuotChoi, CancellationToken ct = default);
    /// <summary>Lượt chơi đang ở trạng thái DangChoi của tài khoản với vụ án (kèm VuAn).</summary>
    Task<LuotChoi?> LayDangChoiAsync(int maTaiKhoan, int maVuAn, CancellationToken ct = default);
    /// <summary>Kèm VuAn; mới nhất trước.</summary>
    Task<List<LuotChoi>> LayTheoTaiKhoanAsync(int maTaiKhoan, CancellationToken ct = default);

    /// <summary>Kèm ManhMoi (DiaDiem, NhanVatNguon); sắp theo ThoiGian.</summary>
    Task<List<ManhMoiDaThu>> LayManhMoiDaThuAsync(int maLuotChoi, CancellationToken ct = default);
    Task<HashSet<int>> LayMaManhMoiDaThuAsync(int maLuotChoi, CancellationToken ct = default);
    Task<bool> DaThuManhMoiAsync(int maLuotChoi, int maManhMoi, CancellationToken ct = default);

    Task<ThaiDoNPC?> LayThaiDoAsync(int maLuotChoi, int maNhanVat, CancellationToken ct = default);
    Task<List<ThaiDoNPC>> LayTatCaThaiDoAsync(int maLuotChoi, CancellationToken ct = default);

    /// <summary>Kèm NhanVatBiBuocToi.</summary>
    Task<KetLuan?> LayKetLuanAsync(int maLuotChoi, CancellationToken ct = default);
}
