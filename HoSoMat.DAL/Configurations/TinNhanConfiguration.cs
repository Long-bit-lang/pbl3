using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng TinNhan: tin nhắn hỏi – đáp, có thể đính kèm bằng chứng.</summary>
public class TinNhanConfiguration : CauHinhThucTheCoSo<TinNhan>
{
    public TinNhanConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<TinNhan> builder)
    {
        builder.ToTable(nameof(TinNhan), t =>
            t.HasCheckConstraint("CK_TinNhan_NguoiGui", "NguoiGui IN ('NguoiChoi','NPC')"));
        builder.HasKey(x => x.MaTinNhan);   // BIGINT IDENTITY

        builder.Property(x => x.NguoiGui).HasMaxLength(10).IsUnicode(false);  // VARCHAR(10), không có DEFAULT
        // NoiDung: NVARCHAR(MAX) NOT NULL
        CotNgayGioMacDinhHienTai(builder.Property(x => x.ThoiGian));

        builder.HasIndex(x => new { x.MaPhien, x.ThoiGian }).HasDatabaseName("IX_TinNhan_Phien");

        builder.HasOne(x => x.PhienThamVan)
            .WithMany(p => p.TinNhans)
            .HasForeignKey(x => x.MaPhien)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ManhMoiDinhKem)
            .WithMany()
            .HasForeignKey(x => x.MaManhMoiDinhKem)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
