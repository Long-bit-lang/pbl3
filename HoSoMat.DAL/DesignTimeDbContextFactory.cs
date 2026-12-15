using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HoSoMat.DAL;

/// <summary>
/// Dùng cho công cụ <c>dotnet ef</c> (tạo migration, sinh script) lúc thiết kế.
/// Chuỗi kết nối đọc từ biến môi trường HOSOMAT_DB, nếu không có thì dùng SQL Server cục bộ.
/// </summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<HoSoMatDbContext>
{
    public const string BienMoiTruongChuoiKetNoi = "HOSOMAT_DB";

    public const string ChuoiKetNoiMacDinh =
        "Server=localhost;Database=HoSoMatDB;Trusted_Connection=True;TrustServerCertificate=True";

    public HoSoMatDbContext CreateDbContext(string[] args)
    {
        var chuoiKetNoi = Environment.GetEnvironmentVariable(BienMoiTruongChuoiKetNoi);
        if (string.IsNullOrWhiteSpace(chuoiKetNoi))
            chuoiKetNoi = ChuoiKetNoiMacDinh;

        var options = new DbContextOptionsBuilder<HoSoMatDbContext>()
            .UseSqlServer(chuoiKetNoi)
            .Options;
        return new HoSoMatDbContext(options);
    }
}
