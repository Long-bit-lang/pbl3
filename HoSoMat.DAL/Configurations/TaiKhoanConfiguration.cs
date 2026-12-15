using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>Bảng TaiKhoan: thông tin đăng nhập, mật khẩu băm BCrypt, trạng thái khóa.</summary>
public class TaiKhoanConfiguration : CauHinhThucTheCoSo<TaiKhoan>
{
    public TaiKhoanConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<TaiKhoan> builder)
    {
        builder.ToTable(nameof(TaiKhoan));
        builder.HasKey(x => x.MaTaiKhoan);

        builder.Property(x => x.TenDangNhap).HasMaxLength(50).IsUnicode(false);   // VARCHAR(50)
        builder.Property(x => x.MatKhauHash).HasMaxLength(100).IsUnicode(false);  // VARCHAR(100)
        builder.Property(x => x.HoTen).HasMaxLength(100);                         // NVARCHAR(100)
        builder.Property(x => x.Email).HasMaxLength(100).IsUnicode(false);        // VARCHAR(100) NULL

        // DEFAULT 1. Sentinel = true: giá trị C# true thì để CSDL tự điền 1 (cùng kết quả),
        // còn false vẫn được ghi vào INSERT (tránh bẫy "giá trị bằng mặc định CLR bị bỏ qua").
        builder.Property(x => x.TrangThai).HasDefaultValue(true).HasSentinel(true);
        builder.Property(x => x.SoLanSaiMatKhau).HasDefaultValue((byte)0);

        CotNgayGio(builder.Property(x => x.KhoaDen));
        CotNgayGioMacDinhHienTai(builder.Property(x => x.NgayTao));
        CotNgayGio(builder.Property(x => x.LanDangNhapCuoi));

        builder.HasIndex(x => x.TenDangNhap).IsUnique().HasDatabaseName("UQ_TaiKhoan_TenDangNhap");
        // UNIQUE thường chỉ cho phép một NULL nên dùng chỉ mục có lọc (giống schema.sql)
        builder.HasIndex(x => x.Email).IsUnique()
            .HasFilter("[Email] IS NOT NULL")
            .HasDatabaseName("UX_TaiKhoan_Email");

        builder.HasOne(x => x.VaiTro)
            .WithMany(v => v.TaiKhoans)
            .HasForeignKey(x => x.MaVaiTro)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
