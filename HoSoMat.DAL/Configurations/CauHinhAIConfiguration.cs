using HoSoMat.DAL.Entities;
using HoSoMat.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng CauHinhAI: nhà cung cấp, model, giới hạn token, hạn mức gọi cho từng loại agent.</summary>
public class CauHinhAIConfiguration : CauHinhThucTheCoSo<CauHinhAI>
{
    public CauHinhAIConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<CauHinhAI> builder)
    {
        builder.ToTable(nameof(CauHinhAI), t =>
        {
            t.HasCheckConstraint("CK_CauHinhAI_LoaiAgent", "LoaiAgent IN ('NPC','TroLy','ThamPhan','BienKich')");
            t.HasCheckConstraint("CK_CauHinhAI_NhaCungCap", "NhaCungCap IN ('Ollama','Claude')");
            t.HasCheckConstraint("CK_CauHinhAI_ThoiGianChoGiay", "ThoiGianChoGiay BETWEEN 5 AND 600");
        });
        builder.HasKey(x => x.MaCauHinh);

        builder.Property(x => x.LoaiAgent).HasMaxLength(20).IsUnicode(false);
        builder.Property(x => x.NhaCungCap).HasMaxLength(20).IsUnicode(false)
            .HasDefaultValue(NhaCungCapAI.Ollama);              // DEFAULT 'Ollama'
        builder.Property(x => x.Model).HasMaxLength(50).IsUnicode(false)
            .HasDefaultValue(MacDinhAI.ModelOllama);            // DEFAULT 'qwen3:8b'

        // Các cột số/bit có DEFAULT khác giá trị mặc định CLR: đặt sentinel = chính giá trị DEFAULT
        // để mọi giá trị khác (kể cả 0/false) luôn được ghi vào INSERT.
        builder.Property(x => x.MaxTokens).HasDefaultValue(1024).HasSentinel(1024);
        builder.Property(x => x.SoLuotToiDaMoiNgay).HasDefaultValue(200).HasSentinel(200);
        builder.Property(x => x.ThoiGianChoGiay).HasDefaultValue(60).HasSentinel(60);
        builder.Property(x => x.BatAI).HasDefaultValue(true).HasSentinel(true);
        CotNgayGioMacDinhHienTai(builder.Property(x => x.NgayCapNhat));

        builder.HasIndex(x => x.LoaiAgent).IsUnique().HasDatabaseName("UQ_CauHinhAI_LoaiAgent");
    }
}
