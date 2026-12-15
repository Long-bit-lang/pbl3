using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng GoiYDaNhan: nội dung các gợi ý của lượt chơi (khóa chính kép, mỗi cấp độ một gợi ý).</summary>
public class GoiYDaNhanConfiguration : CauHinhThucTheCoSo<GoiYDaNhan>
{
    public GoiYDaNhanConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<GoiYDaNhan> builder)
    {
        builder.ToTable(nameof(GoiYDaNhan), t => t.HasCheckConstraint("CK_GoiYDaNhan_CapDo", "CapDo >= 1"));
        builder.HasKey(x => new { x.MaLuotChoi, x.CapDo });   // PRIMARY KEY (MaLuotChoi, CapDo)

        // NoiDung: NVARCHAR(MAX) NOT NULL; LaDuPhong: BIT NOT NULL (không có DEFAULT)
        CotNgayGioMacDinhHienTai(builder.Property(x => x.ThoiGian));

        builder.HasOne(x => x.LuotChoi)
            .WithMany(l => l.GoiYDaNhans)
            .HasForeignKey(x => x.MaLuotChoi)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
