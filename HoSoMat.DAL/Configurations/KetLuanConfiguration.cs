using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng KetLuan: kết luận cuối của lượt chơi (mỗi lượt chơi tối đa một kết luận).</summary>
public class KetLuanConfiguration : CauHinhThucTheCoSo<KetLuan>
{
    public KetLuanConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<KetLuan> builder)
    {
        builder.ToTable(nameof(KetLuan), t =>
            t.HasCheckConstraint("CK_KetLuan_DiemLapLuan", "DiemLapLuan BETWEEN 0 AND 100"));
        builder.HasKey(x => x.MaKetLuan);
        // LapLuan, NhanXetAI: NVARCHAR(MAX); DungHungThu: BIT NOT NULL (không có DEFAULT)
        CotNgayGioMacDinhHienTai(builder.Property(x => x.ThoiGian));

        // MaLuotChoi UNIQUE – quan hệ một-một với LuotChoi
        builder.HasIndex(x => x.MaLuotChoi).IsUnique().HasDatabaseName("UQ_KetLuan_MaLuotChoi");

        builder.HasOne(x => x.LuotChoi)
            .WithOne(l => l.KetLuan)
            .HasForeignKey<KetLuan>(x => x.MaLuotChoi)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.NhanVatBiBuocToi)
            .WithMany()
            .HasForeignKey(x => x.MaNhanVatBiBuocToi)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
