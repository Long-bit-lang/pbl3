using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.DAL.Repositories;

/// <summary>Hiện thực <see cref="ICauHinhAIRepository"/>: cấu hình AI của từng loại agent.</summary>
public class CauHinhAIRepository : ICauHinhAIRepository
{
    private readonly HoSoMatDbContext _db;

    public CauHinhAIRepository(HoSoMatDbContext db) => _db = db;

    public Task<List<CauHinhAI>> LayTatCaAsync(CancellationToken ct = default)
        => _db.CauHinhAIs.OrderBy(c => c.MaCauHinh).ToListAsync(ct);

    public Task<CauHinhAI?> LayTheoLoaiAsync(string loaiAgent, CancellationToken ct = default)
        => _db.CauHinhAIs.FirstOrDefaultAsync(c => c.LoaiAgent == loaiAgent, ct);
}
