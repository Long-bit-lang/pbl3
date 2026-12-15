using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng BiMat: bí mật của nhân vật và manh mối mở khóa.</summary>
public class BiMatConfiguration : CauHinhThucTheCoSo<BiMat>
{
    public BiMatConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<BiMat> builder)
    {
        builder.ToTable(nameof(BiMat), t => t.HasCheckConstraint("CK_BiMat_MucDo", "MucDo BETWEEN 1 AND 3"));
        builder.HasKey(x => x.MaBiMat);
        // NoiDung: NVARCHAR(MAX) NOT NULL; MucDo: TINYINT NOT NULL (không có DEFAULT)

        builder.HasOne(x => x.NhanVat)
            .WithMany(n => n.BiMats)
            .HasForeignKey(x => x.MaNhanVat)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ManhMoiMoKhoa)
            .WithMany()
            .HasForeignKey(x => x.MaManhMoiMoKhoa)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
