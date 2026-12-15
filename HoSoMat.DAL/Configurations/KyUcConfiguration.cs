using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng KyUc: ký ức / lời khai theo chủ đề, thật hoặc giả, có thể cần manh mối để mở khóa.</summary>
public class KyUcConfiguration : CauHinhThucTheCoSo<KyUc>
{
    public KyUcConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<KyUc> builder)
    {
        builder.ToTable(nameof(KyUc));
        builder.HasKey(x => x.MaKyUc);

        builder.Property(x => x.ChuDe).HasMaxLength(100);   // NVARCHAR(100)
        // NoiDung: NVARCHAR(MAX) NOT NULL
        // DEFAULT 1; sentinel = true để giá trị false (lời khai giả) luôn được ghi vào INSERT
        builder.Property(x => x.LaSuThat).HasDefaultValue(true).HasSentinel(true);

        builder.HasIndex(x => new { x.MaNhanVat, x.ChuDe }).HasDatabaseName("IX_KyUc_NhanVat");

        builder.HasOne(x => x.NhanVat)
            .WithMany(n => n.KyUcs)
            .HasForeignKey(x => x.MaNhanVat)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ManhMoiDieuKien)
            .WithMany()
            .HasForeignKey(x => x.MaManhMoiDieuKien)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
