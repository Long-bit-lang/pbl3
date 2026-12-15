using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng AgentLog: nhật ký lượt gọi mô hình (TenTool NULL) và lượt gọi công cụ.</summary>
public class AgentLogConfiguration : CauHinhThucTheCoSo<AgentLog>
{
    public AgentLogConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<AgentLog> builder)
    {
        builder.ToTable(nameof(AgentLog));
        builder.HasKey(x => x.MaLog);   // BIGINT IDENTITY

        builder.Property(x => x.LoaiAgent).HasMaxLength(20).IsUnicode(false);  // VARCHAR(20), không có CHECK
        builder.Property(x => x.Model).HasMaxLength(50).IsUnicode(false);      // VARCHAR(50)
        builder.Property(x => x.TenTool).HasMaxLength(50).IsUnicode(false);    // VARCHAR(50) NULL
        // DauVao, KetQua: NVARCHAR(MAX) NULL
        builder.Property(x => x.CoLoi).HasDefaultValue(false);                 // BIT DEFAULT 0
        CotNgayGioMacDinhHienTai(builder.Property(x => x.ThoiDiem));

        builder.HasIndex(x => new { x.ThoiDiem, x.LoaiAgent }).HasDatabaseName("IX_AgentLog_ThoiDiem");
        builder.HasIndex(x => new { x.MaTaiKhoan, x.ThoiDiem }).HasDatabaseName("IX_AgentLog_TaiKhoan");

        builder.HasOne(x => x.TaiKhoan)
            .WithMany()
            .HasForeignKey(x => x.MaTaiKhoan)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.LuotChoi)
            .WithMany()
            .HasForeignKey(x => x.MaLuotChoi)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
