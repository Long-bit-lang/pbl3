using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng NhanVat: hồ sơ, tính cách, cách nói chuyện (dùng cho prompt của agent nghi phạm).</summary>
public class NhanVatConfiguration : CauHinhThucTheCoSo<NhanVat>
{
    public NhanVatConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<NhanVat> builder)
    {
        builder.ToTable(nameof(NhanVat));
        builder.HasKey(x => x.MaNhanVat);

        builder.Property(x => x.HoTen).HasMaxLength(100);          // NVARCHAR(100)
        builder.Property(x => x.NgheNghiep).HasMaxLength(100);     // NVARCHAR(100) NULL
        builder.Property(x => x.QuanHeNanNhan).HasMaxLength(200);  // NVARCHAR(200) NULL
        builder.Property(x => x.TinhCach).HasMaxLength(500);       // NVARCHAR(500)
        builder.Property(x => x.CachNoiChuyen).HasMaxLength(500);  // NVARCHAR(500)
        builder.Property(x => x.LaNanNhan).HasDefaultValue(false); // BIT DEFAULT 0
        builder.Property(x => x.HinhAnh).HasMaxLength(255);        // NVARCHAR(255) NULL

        // NhanVat.MaVuAn -> VuAn (nửa còn lại của liên kết vòng với VuAn.MaHungThu)
        builder.HasOne(x => x.VuAn)
            .WithMany(v => v.NhanVats)
            .HasForeignKey(x => x.MaVuAn)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
