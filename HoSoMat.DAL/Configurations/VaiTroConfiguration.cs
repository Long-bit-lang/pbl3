using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng VaiTro: NguoiChoi | BienKich | QuanTri.</summary>
public class VaiTroConfiguration : CauHinhThucTheCoSo<VaiTro>
{
    public VaiTroConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<VaiTro> builder)
    {
        builder.ToTable(nameof(VaiTro));
        builder.HasKey(x => x.MaVaiTro);

        builder.Property(x => x.TenVaiTro).HasMaxLength(50);   // NVARCHAR(50) NOT NULL
        builder.Property(x => x.MoTa).HasMaxLength(255);       // NVARCHAR(255) NULL

        // UNIQUE (TenVaiTro) – hiện thực bằng chỉ mục duy nhất
        builder.HasIndex(x => x.TenVaiTro).IsUnique().HasDatabaseName("UQ_VaiTro_TenVaiTro");
    }
}
