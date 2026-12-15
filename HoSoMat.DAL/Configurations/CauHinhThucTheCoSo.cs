using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>
/// Lớp cơ sở cho cấu hình Fluent API của các entity (khớp database/schema.sql).
/// Ghi nhớ mô hình có đang được dựng cho SQL Server hay không: kiểu/hàm đặc thù SQL Server
/// (datetime2, time(0), DEFAULT SYSDATETIME(), CHECK ISJSON) chỉ áp khi chạy trên SQL Server.
/// Với SQLite (kiểm thử) bỏ qua các phần đó – entity đã tự gán <c>DateTime.Now</c>.
/// CHECK thường, UNIQUE, chỉ mục và DEFAULT hằng số thì áp cho mọi nhà cung cấp.
/// </summary>
public abstract class CauHinhThucTheCoSo<T> : IEntityTypeConfiguration<T> where T : class
{
    protected CauHinhThucTheCoSo(bool laSqlServer) => LaSqlServer = laSqlServer;

    /// <summary>true nếu mô hình đang được dựng cho SQL Server.</summary>
    protected bool LaSqlServer { get; }

    public abstract void Configure(EntityTypeBuilder<T> builder);

    /// <summary>Cột DATETIME2 NOT NULL DEFAULT SYSDATETIME() (chỉ phần đặc thù SQL Server).</summary>
    protected void CotNgayGioMacDinhHienTai(PropertyBuilder<DateTime> cot)
    {
        if (!LaSqlServer)
            return;
        cot.HasColumnType("datetime2").HasDefaultValueSql("SYSDATETIME()");
    }

    /// <summary>Cột DATETIME2 NULL (không có giá trị mặc định).</summary>
    protected void CotNgayGio(PropertyBuilder<DateTime?> cot)
    {
        if (LaSqlServer)
            cot.HasColumnType("datetime2");
    }
}
