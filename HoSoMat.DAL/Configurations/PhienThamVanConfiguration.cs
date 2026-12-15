using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng PhienThamVan: phiên thẩm vấn một nhân vật trong lượt chơi.</summary>
public class PhienThamVanConfiguration : CauHinhThucTheCoSo<PhienThamVan>
{
    public PhienThamVanConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<PhienThamVan> builder)
    {
        builder.ToTable(nameof(PhienThamVan));
        builder.HasKey(x => x.MaPhien);

        CotNgayGioMacDinhHienTai(builder.Property(x => x.BatDau));
        CotNgayGio(builder.Property(x => x.KetThuc));

        builder.HasOne(x => x.LuotChoi)
            .WithMany(l => l.PhienThamVans)
            .HasForeignKey(x => x.MaLuotChoi)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.NhanVat)
            .WithMany()
            .HasForeignKey(x => x.MaNhanVat)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
