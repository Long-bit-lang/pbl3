using HoSoMat.DAL.Entities;
using HoSoMat.DTO;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.DAL.Repositories;

/// <summary>Hiện thực <see cref="IThamVanRepository"/>: phiên thẩm vấn và tin nhắn.</summary>
public class ThamVanRepository : IThamVanRepository
{
    private readonly HoSoMatDbContext _db;

    public ThamVanRepository(HoSoMatDbContext db) => _db = db;

    public Task<PhienThamVan?> LayPhienAsync(int maPhien, CancellationToken ct = default)
        => _db.PhienThamVans
            .Include(p => p.NhanVat)
            .Include(p => p.LuotChoi)
            .FirstOrDefaultAsync(p => p.MaPhien == maPhien, ct);

    public Task<PhienThamVan?> LayPhienMoiNhatAsync(int maLuotChoi, int maNhanVat, CancellationToken ct = default)
        => _db.PhienThamVans
            .Include(p => p.NhanVat)
            .Where(p => p.MaLuotChoi == maLuotChoi && p.MaNhanVat == maNhanVat)
            .OrderByDescending(p => p.BatDau)
            .ThenByDescending(p => p.MaPhien)
            .FirstOrDefaultAsync(ct);

    public async Task<List<TinNhan>> LayTinNhanAsync(int maPhien, int? soLuongGanNhat = null, CancellationToken ct = default)
    {
        var truyVan = _db.TinNhans
            .Include(t => t.ManhMoiDinhKem)
            .Where(t => t.MaPhien == maPhien);

        if (soLuongGanNhat is not int soLuong)
        {
            return await truyVan
                .OrderBy(t => t.ThoiGian)
                .ThenBy(t => t.MaTinNhan)
                .ToListAsync(ct);
        }

        if (soLuong <= 0)
            return new List<TinNhan>();

        // Lấy N tin cuối (mới nhất trước) rồi đảo lại cho đúng thứ tự thời gian.
        var ganNhat = await truyVan
            .OrderByDescending(t => t.ThoiGian)
            .ThenByDescending(t => t.MaTinNhan)
            .Take(soLuong)
            .ToListAsync(ct);
        ganNhat.Reverse();
        return ganNhat;
    }

    public async Task<List<TinNhan>> LayTinNhanGanNhatAsync(int maLuotChoi, int maNhanVat, int soLuong,
        CancellationToken ct = default)
    {
        if (soLuong <= 0)
            return new List<TinNhan>();

        var ganNhat = await _db.TinNhans
            .Include(t => t.ManhMoiDinhKem)
            .Where(t => t.PhienThamVan.MaLuotChoi == maLuotChoi && t.PhienThamVan.MaNhanVat == maNhanVat)
            .OrderByDescending(t => t.ThoiGian)
            .ThenByDescending(t => t.MaTinNhan)
            .Take(soLuong)
            .ToListAsync(ct);
        ganNhat.Reverse();
        return ganNhat;
    }

    public Task<int> DemCauHoiAsync(int maLuotChoi, CancellationToken ct = default)
        => _db.TinNhans.CountAsync(t =>
                t.PhienThamVan.MaLuotChoi == maLuotChoi && t.NguoiGui == NguoiGuiTinNhan.NguoiChoi,
            ct);

    public Task<List<int>> LayNhanVatDaThamVanAsync(int maLuotChoi, CancellationToken ct = default)
        => _db.TinNhans
            .Where(t => t.PhienThamVan.MaLuotChoi == maLuotChoi && t.NguoiGui == NguoiGuiTinNhan.NguoiChoi)
            .Select(t => t.PhienThamVan.MaNhanVat)
            .Distinct()
            .OrderBy(ma => ma)
            .ToListAsync(ct);
}
