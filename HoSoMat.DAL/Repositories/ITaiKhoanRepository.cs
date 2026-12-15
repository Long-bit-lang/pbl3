using HoSoMat.DAL.Entities;

namespace HoSoMat.DAL.Repositories;

public interface ITaiKhoanRepository
{
    /// <summary>Kèm VaiTro.</summary>
    Task<TaiKhoan?> LayTheoIdAsync(int maTaiKhoan, CancellationToken ct = default);
    /// <summary>Kèm VaiTro. So khớp không phân biệt hoa thường.</summary>
    Task<TaiKhoan?> LayTheoTenDangNhapAsync(string tenDangNhap, CancellationToken ct = default);
    Task<bool> TonTaiTenDangNhapAsync(string tenDangNhap, CancellationToken ct = default);
    Task<bool> TonTaiEmailAsync(string email, int? boQuaMaTaiKhoan = null, CancellationToken ct = default);
    /// <summary>Tìm theo tên đăng nhập/họ tên/email chứa từ khóa và lọc vai trò (null = tất cả). Kèm VaiTro.</summary>
    Task<List<TaiKhoan>> TimKiemAsync(string? tuKhoa, string? tenVaiTro, CancellationToken ct = default);
    /// <summary>Số tài khoản đang hoạt động thuộc vai trò.</summary>
    Task<int> DemTheoVaiTroAsync(string tenVaiTro, CancellationToken ct = default);
}
