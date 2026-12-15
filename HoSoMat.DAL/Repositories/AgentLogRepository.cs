using System.Data;
using HoSoMat.DAL.Entities;
using HoSoMat.DTO;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.DAL.Repositories;

/// <summary>Hiện thực <see cref="IAgentLogRepository"/>: nhật ký agent, hạn mức gọi AI, thống kê.</summary>
public class AgentLogRepository : IAgentLogRepository
{
    /// <summary>Số dòng nhật ký tối đa trả về khi bộ lọc không nêu (hoặc nêu giá trị không hợp lệ).</summary>
    private const int SoDongMacDinh = 500;

    private readonly HoSoMatDbContext _db;

    public AgentLogRepository(HoSoMatDbContext db) => _db = db;

    public async Task<bool> ConLuotAsync(int maTaiKhoan, string loaiAgent, CancellationToken ct = default)
    {
        if (_db.Database.IsSqlServer())
        {
            // SQL Server: gọi thủ tục sp_KiemTraHanMucAI, đọc kết quả qua tham số OUTPUT.
            var conLuot = new SqlParameter("@ConLuot", SqlDbType.Bit) { Direction = ParameterDirection.Output };
            var thamSo = new object[]
            {
                new SqlParameter("@MaTaiKhoan", SqlDbType.Int) { Value = maTaiKhoan },
                new SqlParameter("@LoaiAgent", SqlDbType.VarChar, 20) { Value = loaiAgent },
                conLuot
            };
            await _db.Database.ExecuteSqlRawAsync(SqlScripts.GoiThuTucKiemTraHanMucAI, thamSo, ct);
            return conLuot.Value is bool coLuot && coLuot;
        }

        // CSDL khác (SQLite khi kiểm thử): cùng logic với thủ tục bằng LINQ.
        var cauHinh = await _db.CauHinhAIs
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.LoaiAgent == loaiAgent, ct);
        if (cauHinh is null || !cauHinh.BatAI)
            return false;

        var daDung = await DemLuotGoiMoHinhHomNayAsync(maTaiKhoan, loaiAgent, ct);
        return daDung < cauHinh.SoLuotToiDaMoiNgay;
    }

    public Task<int> DemLuotGoiMoHinhHomNayAsync(int maTaiKhoan, string loaiAgent, CancellationToken ct = default)
    {
        // "Hôm nay" = [0h hôm nay, 0h ngày mai) theo giờ máy (khớp SYSDATETIME()).
        var homNay = DateTime.Today;
        var ngayMai = homNay.AddDays(1);
        return _db.AgentLogs.CountAsync(a =>
                a.MaTaiKhoan == maTaiKhoan
                && a.LoaiAgent == loaiAgent
                && a.TenTool == null
                && a.ThoiDiem >= homNay
                && a.ThoiDiem < ngayMai,
            ct);
    }

    public Task<List<AgentLog>> TimKiemAsync(BoLocAgentLogDTO boLoc, CancellationToken ct = default)
    {
        IQueryable<AgentLog> truyVan = _db.AgentLogs.Include(a => a.TaiKhoan);

        if (boLoc.TuNgay is DateTime tuNgay)
            truyVan = truyVan.Where(a => a.ThoiDiem >= tuNgay);
        if (boLoc.DenNgay is DateTime denNgay)
            truyVan = LocDenNgay(truyVan, denNgay);

        if (!string.IsNullOrWhiteSpace(boLoc.LoaiAgent))
        {
            var loai = boLoc.LoaiAgent.Trim();
            truyVan = truyVan.Where(a => a.LoaiAgent == loai);
        }

        if (boLoc.ChiLoi)
            truyVan = truyVan.Where(a => a.CoLoi);

        if (!string.IsNullOrWhiteSpace(boLoc.TuKhoa))
        {
            // Tìm trong TenTool, Model, DauVao, KetQua (collation mặc định của SQL Server không phân biệt hoa thường).
            var k = boLoc.TuKhoa.Trim();
            truyVan = truyVan.Where(a =>
                (a.TenTool != null && a.TenTool.Contains(k))
                || a.Model.Contains(k)
                || (a.DauVao != null && a.DauVao.Contains(k))
                || (a.KetQua != null && a.KetQua.Contains(k)));
        }

        var soDong = boLoc.SoDongToiDa > 0 ? boLoc.SoDongToiDa : SoDongMacDinh;
        return truyVan
            .OrderByDescending(a => a.ThoiDiem)
            .ThenByDescending(a => a.MaLog)
            .Take(soDong)
            .ToListAsync(ct);
    }

    public async Task<List<ThongKeNgayDTO>> ThongKeTheoNgayAsync(DateTime tuNgay, DateTime denNgay,
        CancellationToken ct = default)
    {
        // Lọc theo khoảng ngày ở CSDL; chỉ lấy các cột cần thiết.
        var batDau = tuNgay.Date;
        var duLieu = await LocDenNgay(_db.AgentLogs.Where(a => a.ThoiDiem >= batDau), denNgay.Date)
            .Select(a => new { a.ThoiDiem, a.TenTool, a.TokenVao, a.TokenRa, a.CoLoi })
            .ToListAsync(ct);

        // Nhóm theo ngày ở phía ứng dụng (chạy được trên mọi CSDL, kể cả SQLite).
        return duLieu
            .GroupBy(d => d.ThoiDiem.Date)
            .OrderBy(nhom => nhom.Key)
            .Select(nhom =>
            {
                var tong = nhom.Count();
                var soLoi = nhom.Count(d => d.CoLoi);
                return new ThongKeNgayDTO
                {
                    Ngay = nhom.Key,
                    SoLuotGoiMoHinh = nhom.Count(d => d.TenTool == null),
                    SoLuotGoiTool = nhom.Count(d => d.TenTool != null),
                    TongTokenVao = nhom.Sum(d => (long)(d.TokenVao ?? 0)),
                    TongTokenRa = nhom.Sum(d => (long)(d.TokenRa ?? 0)),
                    SoLoi = soLoi,
                    TiLeLoi = tong == 0 ? 0 : (double)soLoi / tong
                };
            })
            .ToList();
    }

    /// <summary>
    /// Lọc ThoiDiem tới mốc <paramref name="denNgay"/>: nếu mốc chỉ có phần ngày (00:00) thì lấy hết ngày đó,
    /// ngược lại lấy tới đúng thời điểm (bao gồm).
    /// </summary>
    private static IQueryable<AgentLog> LocDenNgay(IQueryable<AgentLog> truyVan, DateTime denNgay)
    {
        if (denNgay.TimeOfDay == TimeSpan.Zero && denNgay < DateTime.MaxValue.Date)
        {
            var ngayKeTiep = denNgay.AddDays(1);
            return truyVan.Where(a => a.ThoiDiem < ngayKeTiep);
        }
        return truyVan.Where(a => a.ThoiDiem <= denNgay);
    }
}
