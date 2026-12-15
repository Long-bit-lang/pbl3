using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng ManhMoiDaThu: manh mối người chơi đã có trong lượt chơi (khóa chính kép).</summary>
public class ManhMoiDaThuConfiguration : CauHinhThucTheCoSo<ManhMoiDaThu>
{
    public ManhMoiDaThuConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<ManhMoiDaThu> builder)
    {
        builder.ToTable(nameof(ManhMoiDaThu), t =>
            t.HasCheckConstraint("CK_ManhMoiDaThu_NguonThu", "NguonThu IN ('KhamPha','ThamVan','GoiY')"));
        builder.HasKey(x => new { x.MaLuotChoi, x.MaManhMoi });   // PRIMARY KEY (MaLuotChoi, MaManhMoi)

        builder.Property(x => x.NguonThu).HasMaxLength(20).IsUnicode(false);  // VARCHAR(20), không có DEFAULT
        CotNgayGioMacDinhHienTai(builder.Property(x => x.ThoiGian));

        builder.HasOne(x => x.LuotChoi)
            .WithMany(l => l.ManhMoiDaThus)
            .HasForeignKey(x => x.MaLuotChoi)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ManhMoi)
            .WithMany()
            .HasForeignKey(x => x.MaManhMoi)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
