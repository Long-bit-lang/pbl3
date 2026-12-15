using HoSoMat.DAL.Entities;
using HoSoMat.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng VuAn: bối cảnh, độ khó, hung thủ, động cơ, trạng thái xuất bản.</summary>
public class VuAnConfiguration : CauHinhThucTheCoSo<VuAn>
{
    public VuAnConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<VuAn> builder)
    {
        builder.ToTable(nameof(VuAn), t =>
        {
            t.HasCheckConstraint("CK_VuAn_DoKho", "DoKho BETWEEN 1 AND 5");
            t.HasCheckConstraint("CK_VuAn_TrangThai", "TrangThai IN ('Nhap','XuatBan','An')");
        });
        builder.HasKey(x => x.MaVuAn);

        builder.Property(x => x.TenVuAn).HasMaxLength(150);   // NVARCHAR(150)
        builder.Property(x => x.TomTat).HasMaxLength(500);    // NVARCHAR(500)
        // BoiCanh: NVARCHAR(MAX) NOT NULL (mặc định của string không giới hạn độ dài)
        builder.Property(x => x.DongCo).HasMaxLength(500);    // NVARCHAR(500) NULL
        builder.Property(x => x.TrangThai).HasMaxLength(20).IsUnicode(false)
            .HasDefaultValue(TrangThaiVuAn.Nhap);              // VARCHAR(20) DEFAULT 'Nhap'
        CotNgayGioMacDinhHienTai(builder.Property(x => x.NgayTao));

        // Liên kết vòng VuAn.MaHungThu -> NhanVat (NhanVat.MaVuAn -> VuAn cấu hình ở NhanVatConfiguration).
        // MaHungThu cho phép NULL để chèn vụ án trước, gán hung thủ sau.
        builder.HasOne(x => x.HungThu)
            .WithMany()
            .HasForeignKey(x => x.MaHungThu)
            .HasConstraintName("FK_VuAn_HungThu")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.NguoiTao)
            .WithMany()
            .HasForeignKey(x => x.MaNguoiTao)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
