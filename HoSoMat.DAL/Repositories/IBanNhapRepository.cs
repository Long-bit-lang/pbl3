using HoSoMat.DAL.Entities;

namespace HoSoMat.DAL.Repositories;

public interface IBanNhapRepository
{
    /// <summary>Kèm NguoiYeuCau.</summary>
    Task<BanNhapVuAn?> LayTheoIdAsync(int maBanNhap, CancellationToken ct = default);
    /// <summary>Bản nháp do tài khoản yêu cầu; trangThai = null: tất cả. Mới nhất trước, kèm NguoiYeuCau.</summary>
    Task<List<BanNhapVuAn>> LayTheoNguoiYeuCauAsync(int maTaiKhoan, string? trangThai = null, CancellationToken ct = default);
}
