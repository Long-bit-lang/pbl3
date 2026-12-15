using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.DAL.Repositories;

/// <summary>Hiện thực <see cref="IBanNhapRepository"/>: bản nháp vụ án do agent biên kịch sinh.</summary>
public class BanNhapRepository : IBanNhapRepository
{
    private readonly HoSoMatDbContext _db;

    public BanNhapRepository(HoSoMatDbContext db) => _db = db;

    public Task<BanNhapVuAn?> LayTheoIdAsync(int maBanNhap, CancellationToken ct = default)
        => _db.BanNhapVuAns
            .Include(b => b.NguoiYeuCau)
            .FirstOrDefaultAsync(b => b.MaBanNhap == maBanNhap, ct);

    public Task<List<BanNhapVuAn>> LayTheoNguoiYeuCauAsync(int maTaiKhoan, string? trangThai = null,
        CancellationToken ct = default)
    {
        var truyVan = _db.BanNhapVuAns
            .Include(b => b.NguoiYeuCau)
            .Where(b => b.MaNguoiYeuCau == maTaiKhoan);

        if (!string.IsNullOrWhiteSpace(trangThai))
            truyVan = truyVan.Where(b => b.TrangThai == trangThai);

        return truyVan
            .OrderByDescending(b => b.NgayTao)
            .ThenByDescending(b => b.MaBanNhap)
            .ToListAsync(ct);
    }
}
