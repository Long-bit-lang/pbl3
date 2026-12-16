using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoSoMat.DAL.Migrations
{
    /// <inheritdoc />
    public partial class LuotDangChoiDuyNhat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // CSDL cũ có thể đã có lượt DangChoi trùng (hai thẻ cùng bấm "Bắt đầu" trước khi có chỉ mục): giữ lượt mới
            // nhất (lượt mà sảnh và LayDangChoiAsync đang mở), các lượt còn lại chuyển sang Bỏ cuộc để tạo được chỉ mục.
            migrationBuilder.Sql("""
                WITH Trung AS (
                    SELECT TrangThai, KetThuc,
                           ROW_NUMBER() OVER (PARTITION BY MaTaiKhoan, MaVuAn
                               ORDER BY BatDau DESC, MaLuotChoi DESC) AS ThuTu
                    FROM LuotChoi
                    WHERE TrangThai = 'DangChoi'
                )
                UPDATE Trung SET TrangThai = 'Bo', KetThuc = SYSDATETIME() WHERE ThuTu > 1;
                """);

            migrationBuilder.CreateIndex(
                name: "UX_LuotChoi_DangChoi",
                table: "LuotChoi",
                columns: new[] { "MaTaiKhoan", "MaVuAn" },
                unique: true,
                filter: "[TrangThai] = 'DangChoi'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_LuotChoi_DangChoi",
                table: "LuotChoi");
        }
    }
}
