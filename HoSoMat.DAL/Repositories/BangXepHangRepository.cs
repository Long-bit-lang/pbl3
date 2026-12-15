using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.DAL.Repositories;

/// <summary>Hiện thực <see cref="IBangXepHangRepository"/>: đọc view vw_BangXepHang.</summary>
public class BangXepHangRepository : IBangXepHangRepository
{
    private readonly HoSoMatDbContext _db;

    public BangXepHangRepository(HoSoMatDbContext db) => _db = db;

    public Task<List<BangXepHang>> LayAsync(int soLuong = 50, CancellationToken ct = default)
    {
        if (soLuong <= 0)
            return Task.FromResult(new List<BangXepHang>());

        // Entity không khóa nên không bị theo dõi thay đổi (chỉ đọc).
        // Lọc tài khoản chưa chơi TRƯỚC khi lấy top N, nếu không họ chiếm chỗ của người chơi 0 điểm.
        return _db.BangXepHangs
            .Where(b => b.SoLuotChoi > 0)
            .OrderByDescending(b => b.TongDiem)
            .ThenByDescending(b => b.SoVuDaPha)
            .ThenBy(b => b.MaTaiKhoan)
            .Take(soLuong)
            .ToListAsync(ct);
    }
}
