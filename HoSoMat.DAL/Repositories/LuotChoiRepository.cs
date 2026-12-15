using HoSoMat.DAL.Entities;
using HoSoMat.DTO;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.DAL.Repositories;

/// <summary>Hiện thực <see cref="ILuotChoiRepository"/>: lượt chơi, manh mối đã thu, thái độ NPC, kết luận.</summary>
public class LuotChoiRepository : ILuotChoiRepository
{
    private readonly HoSoMatDbContext _db;

    public LuotChoiRepository(HoSoMatDbContext db) => _db = db;

    public Task<LuotChoi?> LayTheoIdAsync(int maLuotChoi, CancellationToken ct = default)
        => _db.LuotChois
            .Include(l => l.VuAn)
            .FirstOrDefaultAsync(l => l.MaLuotChoi == maLuotChoi, ct);

    public Task<LuotChoi?> LayDangChoiAsync(int maTaiKhoan, int maVuAn, CancellationToken ct = default)
        => _db.LuotChois
            .Include(l => l.VuAn)
            .Where(l => l.MaTaiKhoan == maTaiKhoan
                        && l.MaVuAn == maVuAn
                        && l.TrangThai == TrangThaiLuotChoi.DangChoi)
            .OrderByDescending(l => l.BatDau)
            .ThenByDescending(l => l.MaLuotChoi)
            .FirstOrDefaultAsync(ct);

    public Task<List<LuotChoi>> LayTheoTaiKhoanAsync(int maTaiKhoan, CancellationToken ct = default)
        => _db.LuotChois
            .Include(l => l.VuAn)
            .Where(l => l.MaTaiKhoan == maTaiKhoan)
            .OrderByDescending(l => l.BatDau)
            .ThenByDescending(l => l.MaLuotChoi)
            .ToListAsync(ct);

    // ===================== Manh mối đã thu =====================

    public Task<List<ManhMoiDaThu>> LayManhMoiDaThuAsync(int maLuotChoi, CancellationToken ct = default)
        => _db.ManhMoiDaThus
            .Include(m => m.ManhMoi).ThenInclude(mm => mm.DiaDiem)
            .Include(m => m.ManhMoi).ThenInclude(mm => mm.NhanVatNguon)
            .Where(m => m.MaLuotChoi == maLuotChoi)
            .OrderBy(m => m.ThoiGian)
            .ThenBy(m => m.MaManhMoi)
            .ToListAsync(ct);

    public async Task<HashSet<int>> LayMaManhMoiDaThuAsync(int maLuotChoi, CancellationToken ct = default)
    {
        var maTrongCsdl = await _db.ManhMoiDaThus
            .Where(m => m.MaLuotChoi == maLuotChoi)
            .Select(m => m.MaManhMoi)
            .ToListAsync(ct);
        var ketQua = new HashSet<int>(maTrongCsdl);

        // Gộp cả bản ghi vừa thêm trong cùng UoW nhưng chưa SaveChanges (tránh thêm trùng khóa chính).
        foreach (var moi in _db.ChangeTracker.Entries<ManhMoiDaThu>())
        {
            if (moi.State == EntityState.Added && moi.Entity.MaLuotChoi == maLuotChoi)
                ketQua.Add(moi.Entity.MaManhMoi);
        }
        return ketQua;
    }

    public async Task<bool> DaThuManhMoiAsync(int maLuotChoi, int maManhMoi, CancellationToken ct = default)
    {
        // FindAsync xem bộ theo dõi trước (kể cả bản ghi vừa thêm chưa lưu) rồi mới truy vấn CSDL.
        var daThu = await _db.ManhMoiDaThus.FindAsync(new object[] { maLuotChoi, maManhMoi }, ct);
        return daThu is not null && _db.Entry(daThu).State != EntityState.Deleted;
    }

    // ===================== Thái độ NPC =====================

    public async Task<ThaiDoNPC?> LayThaiDoAsync(int maLuotChoi, int maNhanVat, CancellationToken ct = default)
    {
        // FindAsync: trả về cả thái độ vừa tạo trong cùng UoW (chưa lưu) để BLL không tạo trùng.
        var thaiDo = await _db.ThaiDoNPCs.FindAsync(new object[] { maLuotChoi, maNhanVat }, ct);
        return thaiDo is not null && _db.Entry(thaiDo).State != EntityState.Deleted ? thaiDo : null;
    }

    public Task<List<ThaiDoNPC>> LayTatCaThaiDoAsync(int maLuotChoi, CancellationToken ct = default)
        => _db.ThaiDoNPCs
            .Where(t => t.MaLuotChoi == maLuotChoi)
            .OrderBy(t => t.MaNhanVat)
            .ToListAsync(ct);

    // ===================== Kết luận =====================

    public Task<KetLuan?> LayKetLuanAsync(int maLuotChoi, CancellationToken ct = default)
        => _db.KetLuans
            .Include(k => k.NhanVatBiBuocToi)
            .FirstOrDefaultAsync(k => k.MaLuotChoi == maLuotChoi, ct);

    // ===================== Gợi ý =====================

    public async Task<bool> TangSoGoiYAsync(int maLuotChoi, byte soGoiYHienTai, CancellationToken ct = default)
        => await _db.LuotChois
            .Where(l => l.MaLuotChoi == maLuotChoi
                        && l.TrangThai == TrangThaiLuotChoi.DangChoi
                        && l.SoGoiYDaDung == soGoiYHienTai)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.SoGoiYDaDung, (byte)(soGoiYHienTai + 1)), ct) == 1;

    public Task<List<GoiYDaNhan>> LayGoiYDaNhanAsync(int maLuotChoi, CancellationToken ct = default)
        => _db.GoiYDaNhans
            .Where(g => g.MaLuotChoi == maLuotChoi)
            .OrderBy(g => g.CapDo)
            .ToListAsync(ct);

    public async Task<bool> KetThucAsync(int maLuotChoi, string trangThai, DateTime ketThuc, int? diem,
        CancellationToken ct = default)
        => await _db.LuotChois
            .Where(l => l.MaLuotChoi == maLuotChoi && l.TrangThai == TrangThaiLuotChoi.DangChoi)
            .ExecuteUpdateAsync(s => s
                .SetProperty(l => l.TrangThai, trangThai)
                .SetProperty(l => l.KetThuc, (DateTime?)ketThuc)
                .SetProperty(l => l.Diem, diem), ct) == 1;
}
