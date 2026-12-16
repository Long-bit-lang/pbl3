using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.DAL.Repositories;

/// <summary>Hiện thực <see cref="ITaiKhoanRepository"/> bằng EF Core (thực thể trả về được theo dõi thay đổi).</summary>
public class TaiKhoanRepository : ITaiKhoanRepository
{
    private readonly HoSoMatDbContext _db;

    public TaiKhoanRepository(HoSoMatDbContext db) => _db = db;

    public Task<TaiKhoan?> LayTheoIdAsync(int maTaiKhoan, CancellationToken ct = default)
        => _db.TaiKhoans
            .Include(t => t.VaiTro)
            .FirstOrDefaultAsync(t => t.MaTaiKhoan == maTaiKhoan, ct);

    public Task<TaiKhoan?> LayTheoTenDangNhapAsync(string tenDangNhap, CancellationToken ct = default)
    {
        // Không phân biệt hoa thường: hạ chữ thường cả hai vế (SQLite mặc định phân biệt hoa thường).
        var ten = tenDangNhap.ToLowerInvariant();
        return _db.TaiKhoans
            .Include(t => t.VaiTro)
            .FirstOrDefaultAsync(t => t.TenDangNhap.ToLower() == ten, ct);
    }

    public Task<bool> TonTaiTenDangNhapAsync(string tenDangNhap, CancellationToken ct = default)
    {
        var ten = tenDangNhap.ToLowerInvariant();
        return _db.TaiKhoans.AnyAsync(t => t.TenDangNhap.ToLower() == ten, ct);
    }

    public Task<bool> TonTaiEmailAsync(string email, int? boQuaMaTaiKhoan = null, CancellationToken ct = default)
    {
        var emailThuong = email.ToLowerInvariant();
        return _db.TaiKhoans.AnyAsync(t =>
                t.Email != null
                && t.Email.ToLower() == emailThuong
                && (boQuaMaTaiKhoan == null || t.MaTaiKhoan != boQuaMaTaiKhoan),
            ct);
    }

    public Task<List<TaiKhoan>> TimKiemAsync(string? tuKhoa, string? tenVaiTro, CancellationToken ct = default)
    {
        IQueryable<TaiKhoan> truyVan = _db.TaiKhoans.Include(t => t.VaiTro);

        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            var k = tuKhoa.Trim().ToLowerInvariant();
            truyVan = truyVan.Where(t =>
                t.TenDangNhap.ToLower().Contains(k)
                || t.HoTen.ToLower().Contains(k)
                || (t.Email != null && t.Email.ToLower().Contains(k)));
        }

        if (!string.IsNullOrWhiteSpace(tenVaiTro))
            truyVan = truyVan.Where(t => t.VaiTro.TenVaiTro == tenVaiTro);

        return truyVan.OrderBy(t => t.MaTaiKhoan).ToListAsync(ct);
    }

    public Task<int> GiuVaDemTheoVaiTroAsync(string tenVaiTro, CancellationToken ct = default)
        => _db.TaiKhoans
            .Where(t => t.TrangThai && t.VaiTro.TenVaiTro == tenVaiTro)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.TrangThai, true), ct);

    // Mọi vế phải của SET đọc giá trị cũ của dòng, nên hai SetProperty cùng so một bộ đếm.
    public async Task<bool> GhiNhanLanThuMatKhauAsync(int maTaiKhoan, int soLanToiDa, DateTime bayGio,
        DateTime khoaDen, CancellationToken ct = default)
        => await _db.TaiKhoans
            .Where(t => t.MaTaiKhoan == maTaiKhoan && (t.KhoaDen == null || t.KhoaDen <= bayGio))
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.SoLanSaiMatKhau,
                    t => t.SoLanSaiMatKhau + 1 >= soLanToiDa ? (byte)0 : (byte)(t.SoLanSaiMatKhau + 1))
                .SetProperty(t => t.KhoaDen,
                    t => t.SoLanSaiMatKhau + 1 >= soLanToiDa ? (DateTime?)khoaDen : null), ct) == 1;

    public Task DatLaiSauDangNhapAsync(int maTaiKhoan, DateTime bayGio, CancellationToken ct = default)
        => _db.TaiKhoans
            .Where(t => t.MaTaiKhoan == maTaiKhoan)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.SoLanSaiMatKhau, (byte)0)
                .SetProperty(t => t.KhoaDen, (DateTime?)null)
                .SetProperty(t => t.LanDangNhapCuoi, bayGio), ct);

    public Task<DateTime?> LayKhoaDenAsync(int maTaiKhoan, CancellationToken ct = default)
        => _db.TaiKhoans.Where(t => t.MaTaiKhoan == maTaiKhoan).Select(t => t.KhoaDen).FirstOrDefaultAsync(ct);
}
