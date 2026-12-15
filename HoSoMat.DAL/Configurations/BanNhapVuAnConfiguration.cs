using HoSoMat.DAL.Entities;
using HoSoMat.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng BanNhapVuAn: bản nháp vụ án dạng JSON do agent biên kịch sinh, chờ duyệt.</summary>
public class BanNhapVuAnConfiguration : CauHinhThucTheCoSo<BanNhapVuAn>
{
    public BanNhapVuAnConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<BanNhapVuAn> builder)
    {
        builder.ToTable(nameof(BanNhapVuAn), t =>
        {
            t.HasCheckConstraint("CK_BanNhapVuAn_TrangThai", "TrangThai IN ('ChoDuyet','DaDuyet','TuChoi')");
            // ISJSON chỉ có trên SQL Server
            if (LaSqlServer)
                t.HasCheckConstraint("CK_BanNhapVuAn_NoiDungJson", "ISJSON(NoiDungJson) = 1");
        });
        builder.HasKey(x => x.MaBanNhap);

        // YeuCauDauVao, NoiDungJson, KetQuaKiemTra: NVARCHAR(MAX)
        builder.Property(x => x.TrangThai).HasMaxLength(20).IsUnicode(false)
            .HasDefaultValue(TrangThaiBanNhap.ChoDuyet);       // VARCHAR(20) DEFAULT 'ChoDuyet'
        builder.Property(x => x.GhiChuDuyet).HasMaxLength(500);  // NVARCHAR(500) NULL
        CotNgayGioMacDinhHienTai(builder.Property(x => x.NgayTao));
        CotNgayGio(builder.Property(x => x.NgayDuyet));

        builder.HasOne(x => x.NguoiYeuCau)
            .WithMany()
            .HasForeignKey(x => x.MaNguoiYeuCau)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.NguoiDuyet)
            .WithMany()
            .HasForeignKey(x => x.MaNguoiDuyet)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.VuAnTao)
            .WithMany()
            .HasForeignKey(x => x.MaVuAnTao)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
