using HoSoMat.DAL.Entities;
using HoSoMat.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng LuotChoi: một lần chơi một vụ án của một người chơi.</summary>
public class LuotChoiConfiguration : CauHinhThucTheCoSo<LuotChoi>
{
    public LuotChoiConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<LuotChoi> builder)
    {
        builder.ToTable(nameof(LuotChoi), t =>
            t.HasCheckConstraint("CK_LuotChoi_TrangThai", "TrangThai IN ('DangChoi','Thang','Thua','Bo')"));
        builder.HasKey(x => x.MaLuotChoi);

        CotNgayGioMacDinhHienTai(builder.Property(x => x.BatDau));
        CotNgayGio(builder.Property(x => x.KetThuc));
        builder.Property(x => x.TrangThai).HasMaxLength(20).IsUnicode(false)
            .HasDefaultValue(TrangThaiLuotChoi.DangChoi);       // VARCHAR(20) DEFAULT 'DangChoi'
        builder.Property(x => x.SoGoiYDaDung).HasDefaultValue((byte)0);
        // GhiChu: NVARCHAR(MAX) NULL – ghi chú riêng của người chơi (độ dài do BLL giới hạn)

        builder.HasIndex(x => new { x.MaTaiKhoan, x.TrangThai }).HasDatabaseName("IX_LuotChoi_TaiKhoan");

        builder.HasOne(x => x.TaiKhoan)
            .WithMany(t => t.LuotChois)
            .HasForeignKey(x => x.MaTaiKhoan)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.VuAn)
            .WithMany(v => v.LuotChois)
            .HasForeignKey(x => x.MaVuAn)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
