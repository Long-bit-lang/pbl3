using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.DAL.Repositories;

/// <summary>Hiện thực <see cref="ICauTraLoiDuPhongRepository"/>: câu trả lời soạn sẵn khi AI không khả dụng.</summary>
public class CauTraLoiDuPhongRepository : ICauTraLoiDuPhongRepository
{
    private readonly HoSoMatDbContext _db;

    public CauTraLoiDuPhongRepository(HoSoMatDbContext db) => _db = db;

    public async Task<List<CauTraLoiDuPhong>> LayAsync(int? maNhanVat, string tinhHuong, CancellationToken ct = default)
    {
        var danhSach = await _db.CauTraLoiDuPhongs
            .Where(c => c.TinhHuong == tinhHuong && (c.MaNhanVat == null || c.MaNhanVat == maNhanVat))
            .ToListAsync(ct);

        // Câu riêng của nhân vật đứng trước, câu dùng chung (MaNhanVat NULL) đứng sau.
        return danhSach
            .OrderBy(c => c.MaNhanVat is null ? 1 : 0)
            .ThenBy(c => c.MaCau)
            .ToList();
    }
}
