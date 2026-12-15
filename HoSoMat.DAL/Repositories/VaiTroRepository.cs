using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.DAL.Repositories;

/// <summary>Hiện thực <see cref="IVaiTroRepository"/> bằng EF Core.</summary>
public class VaiTroRepository : IVaiTroRepository
{
    private readonly HoSoMatDbContext _db;

    public VaiTroRepository(HoSoMatDbContext db) => _db = db;

    public Task<List<VaiTro>> LayTatCaAsync(CancellationToken ct = default)
        => _db.VaiTros.OrderBy(v => v.MaVaiTro).ToListAsync(ct);

    public Task<VaiTro?> LayTheoTenAsync(string tenVaiTro, CancellationToken ct = default)
        => _db.VaiTros.FirstOrDefaultAsync(v => v.TenVaiTro == tenVaiTro, ct);
}
