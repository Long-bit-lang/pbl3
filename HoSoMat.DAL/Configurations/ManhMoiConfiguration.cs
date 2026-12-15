using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng ManhMoi: manh mối, nguồn (địa điểm hoặc nhân vật), có bắt buộc hay không.</summary>
public class ManhMoiConfiguration : CauHinhThucTheCoSo<ManhMoi>
{
    public ManhMoiConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<ManhMoi> builder)
    {
        builder.ToTable(nameof(ManhMoi), t =>
        {
            t.HasCheckConstraint("CK_ManhMoi_Loai", "Loai IN ('VatChung','LoiKhai','TaiLieu')");
            // Mọi manh mối đều phải có cách để người chơi tìm thấy
            t.HasCheckConstraint("CK_ManhMoi_Nguon", "MaDiaDiem IS NOT NULL OR MaNhanVatNguon IS NOT NULL");
        });
        builder.HasKey(x => x.MaManhMoi);

        builder.Property(x => x.TenManhMoi).HasMaxLength(150);         // NVARCHAR(150)
        // MoTa: NVARCHAR(MAX) NOT NULL
        builder.Property(x => x.Loai).HasMaxLength(20).IsUnicode(false); // VARCHAR(20), không có DEFAULT
        builder.Property(x => x.LaBatBuoc).HasDefaultValue(false);     // BIT DEFAULT 0

        builder.HasOne(x => x.VuAn)
            .WithMany(v => v.ManhMois)
            .HasForeignKey(x => x.MaVuAn)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.DiaDiem)
            .WithMany(d => d.ManhMois)
            .HasForeignKey(x => x.MaDiaDiem)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.NhanVatNguon)
            .WithMany()
            .HasForeignKey(x => x.MaNhanVatNguon)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
