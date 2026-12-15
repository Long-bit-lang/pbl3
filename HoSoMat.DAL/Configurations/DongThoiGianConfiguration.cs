using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng DongThoiGian: các sự kiện theo thời gian (thật và theo lời khai).</summary>
public class DongThoiGianConfiguration : CauHinhThucTheCoSo<DongThoiGian>
{
    public DongThoiGianConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<DongThoiGian> builder)
    {
        builder.ToTable(nameof(DongThoiGian));
        builder.HasKey(x => x.MaSuKien);

        // ThoiDiem: TIME(0) trên SQL Server (chỉ giờ:phút:giây); SQLite lưu dạng TEXT
        var thoiDiem = builder.Property(x => x.ThoiDiem);
        if (LaSqlServer)
            thoiDiem.HasColumnType("time(0)");

        builder.Property(x => x.MoTa).HasMaxLength(500);   // NVARCHAR(500)
        // DEFAULT 1; sentinel = true để giá trị false (theo lời khai) luôn được ghi vào INSERT
        builder.Property(x => x.LaSuThat).HasDefaultValue(true).HasSentinel(true);

        builder.HasOne(x => x.VuAn)
            .WithMany(v => v.DongThoiGians)
            .HasForeignKey(x => x.MaVuAn)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.NhanVat)
            .WithMany()
            .HasForeignKey(x => x.MaNhanVat)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.DiaDiem)
            .WithMany()
            .HasForeignKey(x => x.MaDiaDiem)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
