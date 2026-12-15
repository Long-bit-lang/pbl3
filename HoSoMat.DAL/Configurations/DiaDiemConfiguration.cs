using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng DiaDiem: các địa điểm có thể khám phá trong vụ án.</summary>
public class DiaDiemConfiguration : CauHinhThucTheCoSo<DiaDiem>
{
    public DiaDiemConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<DiaDiem> builder)
    {
        builder.ToTable(nameof(DiaDiem));
        builder.HasKey(x => x.MaDiaDiem);

        builder.Property(x => x.TenDiaDiem).HasMaxLength(100);  // NVARCHAR(100)
        // MoTa: NVARCHAR(MAX) NULL
        builder.Property(x => x.HinhAnh).HasMaxLength(255);     // NVARCHAR(255) NULL

        builder.HasOne(x => x.VuAn)
            .WithMany(v => v.DiaDiems)
            .HasForeignKey(x => x.MaVuAn)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
