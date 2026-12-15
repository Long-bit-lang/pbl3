using System.Data.Common;
using HoSoMat.DAL.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace HoSoMat.DAL;

/// <summary>
/// Khởi tạo CSDL khi ứng dụng chạy: tạo/cập nhật lược đồ rồi nạp dữ liệu khởi tạo (idempotent).
/// </summary>
public static class HoSoMatDbInitializer
{
    /// <summary>Phiên bản EF Core ghi vào __EFMigrationsHistory khi đánh dấu baseline.</summary>
    public const string PhienBanEfCore = "8.0.34";

    /// <summary>
    /// SQL Server: <c>MigrateAsync()</c>. database/schema.sql hiện tại tự ghi lịch sử migration nên không cần gì thêm;
    /// CSDL tạo bằng bản schema.sql cũ (có bảng VaiTro nhưng chưa có lịch sử) được ghi migration đầu tiên là
    /// "đã áp dụng" (baseline) trước, để <c>MigrateAsync()</c> chỉ áp các migration sau đó.
    /// CSDL khác (SQLite khi kiểm thử): <c>EnsureCreatedAsync()</c> + tạo view vw_BangXepHang bằng SQL di động.
    /// Sau đó nạp dữ liệu: luôn nạp dữ liệu cơ bản (VaiTro, CauHinhAI, câu dự phòng dùng chung);
    /// <paramref name="napDuLieuMau"/> = true thì nạp thêm tài khoản mặc định và vụ án mẫu.
    /// </summary>
    public static async Task KhoiTaoAsync(IDbContextFactory<HoSoMatDbContext> factory, bool napDuLieuMau = true,
        CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        if (db.Database.IsSqlServer())
        {
            await GhiBaselineNeuTaoTuScriptAsync(db, ct);
            await db.Database.MigrateAsync(ct);
        }
        else
        {
            var vuaTao = await db.Database.EnsureCreatedAsync(ct);
            if (vuaTao || !await CoViewBangXepHangAsync(db, ct))
                await db.Database.ExecuteSqlRawAsync(SqlScripts.TaoViewBangXepHangDiDong, ct);
        }

        if (napDuLieuMau)
            await DuLieuMau.NapDuLieuMauAsync(db, ct);
        else
            await DuLieuMau.NapDuLieuCoBanAsync(db, ct);
    }

    /// <summary>
    /// CSDL tạo bằng bản schema.sql cũ (trước khi script tự ghi lịch sử) có đủ bảng/view/thủ tục của migration
    /// đầu tiên nhưng chưa có lịch sử migration: tạo bảng __EFMigrationsHistory (nếu chưa có) và ghi migration
    /// đầu tiên là đã áp dụng, để MigrateAsync() không tạo lại các bảng đã tồn tại mà chỉ áp các migration sau.
    /// </summary>
    private static async Task GhiBaselineNeuTaoTuScriptAsync(HoSoMatDbContext db, CancellationToken ct)
    {
        // CSDL chưa tồn tại: để MigrateAsync() tự tạo từ đầu.
        if (!await db.Database.CanConnectAsync(ct))
            return;

        var lichSu = db.GetService<IHistoryRepository>();
        var coBangLichSu = await lichSu.ExistsAsync(ct);
        if (coBangLichSu && (await lichSu.GetAppliedMigrationsAsync(ct)).Count > 0)
            return;   // đã có lịch sử migration

        var ketQua = await db.Database
            .SqlQueryRaw<int>("SELECT CASE WHEN OBJECT_ID(N'VaiTro', N'U') IS NULL THEN 0 ELSE 1 END AS [Value]")
            .ToListAsync(ct);
        var coBangVaiTro = ketQua.FirstOrDefault() == 1;
        if (!coBangVaiTro)
            return;   // CSDL trống: MigrateAsync() sẽ tạo đầy đủ

        var migrationDauTien = db.Database.GetMigrations().FirstOrDefault();
        if (migrationDauTien is null)
            return;

        if (!coBangLichSu)
            await db.Database.ExecuteSqlRawAsync(lichSu.GetCreateIfNotExistsScript(), ct);
        await db.Database.ExecuteSqlRawAsync(
            lichSu.GetInsertScript(new HistoryRow(migrationDauTien, PhienBanEfCore)), ct);
    }

    /// <summary>Kiểm tra view vw_BangXepHang đã tồn tại chưa (bằng một truy vấn thử, chạy được trên mọi CSDL).</summary>
    private static async Task<bool> CoViewBangXepHangAsync(HoSoMatDbContext db, CancellationToken ct)
    {
        try
        {
            await db.BangXepHangs.Take(1).ToListAsync(ct);
            return true;
        }
        catch (DbException)
        {
            return false;   // view chưa có
        }
    }
}
