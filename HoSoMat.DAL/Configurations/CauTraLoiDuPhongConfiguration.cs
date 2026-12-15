using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng CauTraLoiDuPhong: câu trả lời soạn sẵn khi AI không khả dụng (MaNhanVat NULL = dùng chung).</summary>
public class CauTraLoiDuPhongConfiguration : CauHinhThucTheCoSo<CauTraLoiDuPhong>
{
    public CauTraLoiDuPhongConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<CauTraLoiDuPhong> builder)
    {
        builder.ToTable(nameof(CauTraLoiDuPhong));
        builder.HasKey(x => x.MaCau);

        builder.Property(x => x.TinhHuong).HasMaxLength(30).IsUnicode(false);  // VARCHAR(30)
        builder.Property(x => x.NoiDung).HasMaxLength(500);                    // NVARCHAR(500)

        builder.HasOne(x => x.NhanVat)
            .WithMany()
            .HasForeignKey(x => x.MaNhanVat)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
