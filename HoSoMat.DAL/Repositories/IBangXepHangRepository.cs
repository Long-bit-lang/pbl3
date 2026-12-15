using HoSoMat.DAL.Entities;

namespace HoSoMat.DAL.Repositories;

public interface IBangXepHangRepository
{
    /// <summary>
    /// Đọc view vw_BangXepHang (chỉ tài khoản đã chơi ít nhất một lượt), sắp theo TongDiem giảm dần rồi SoVuDaPha
    /// giảm dần.
    /// </summary>
    Task<List<BangXepHang>> LayAsync(int soLuong = 50, CancellationToken ct = default);
}
