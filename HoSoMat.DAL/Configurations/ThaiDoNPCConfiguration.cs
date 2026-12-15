using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng ThaiDoNPC: độ tin tưởng, độ căng thẳng của nhân vật trong lượt chơi (khóa chính kép).</summary>
public class ThaiDoNPCConfiguration : CauHinhThucTheCoSo<ThaiDoNPC>
{
    public ThaiDoNPCConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<ThaiDoNPC> builder)
    {
        builder.ToTable(nameof(ThaiDoNPC), t =>
        {
            t.HasCheckConstraint("CK_ThaiDoNPC_DoTinTuong", "DoTinTuong BETWEEN 0 AND 100");
            t.HasCheckConstraint("CK_ThaiDoNPC_DoCangThang", "DoCangThang BETWEEN 0 AND 100");
        });
        builder.HasKey(x => new { x.MaLuotChoi, x.MaNhanVat });   // PRIMARY KEY (MaLuotChoi, MaNhanVat)

        // DEFAULT 50 / 20. Sentinel = giá trị mặc định: giá trị 0 vẫn được ghi đúng vào INSERT
        // (nếu để sentinel mặc định của byte là 0 thì EF sẽ bỏ qua cột và CSDL tự điền 50/20).
        builder.Property(x => x.DoTinTuong).HasDefaultValue((byte)50).HasSentinel((byte)50);
        builder.Property(x => x.DoCangThang).HasDefaultValue((byte)20).HasSentinel((byte)20);
        CotNgayGioMacDinhHienTai(builder.Property(x => x.CapNhatLuc));

        builder.HasOne(x => x.LuotChoi)
            .WithMany(l => l.ThaiDoNPCs)
            .HasForeignKey(x => x.MaLuotChoi)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.NhanVat)
            .WithMany()
            .HasForeignKey(x => x.MaNhanVat)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
