using HoSoMat.DAL.Entities;
using HoSoMat.DTO;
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

    public async Task<bool> ChotAsync(int maBanNhap, string trangThai, int maNguoiDuyet, DateTime ngayDuyet,
        string? ghiChuDuyet, int? maVuAnTao, CancellationToken ct = default)
        => await _db.BanNhapVuAns
            .Where(b => b.MaBanNhap == maBanNhap && b.TrangThai == TrangThaiBanNhap.ChoDuyet)
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.TrangThai, trangThai)
                .SetProperty(b => b.MaNguoiDuyet, (int?)maNguoiDuyet)
                .SetProperty(b => b.NgayDuyet, (DateTime?)ngayDuyet)
                .SetProperty(b => b.GhiChuDuyet, ghiChuDuyet)
                .SetProperty(b => b.MaVuAnTao, maVuAnTao), ct) == 1;

    public async Task<bool> SuaNoiDungAsync(int maBanNhap, string noiDungJson, string? ketQuaKiemTra,
        CancellationToken ct = default)
        => await _db.BanNhapVuAns
            .Where(b => b.MaBanNhap == maBanNhap && b.TrangThai == TrangThaiBanNhap.ChoDuyet)
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.NoiDungJson, noiDungJson)
                .SetProperty(b => b.KetQuaKiemTra, ketQuaKiemTra), ct) == 1;
}
