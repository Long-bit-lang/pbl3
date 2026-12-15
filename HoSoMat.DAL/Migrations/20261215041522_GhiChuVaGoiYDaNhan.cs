using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoSoMat.DAL.Migrations
{
    /// <inheritdoc />
    public partial class GhiChuVaGoiYDaNhan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GhiChu",
                table: "LuotChoi",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GoiYDaNhan",
                columns: table => new
                {
                    MaLuotChoi = table.Column<int>(type: "int", nullable: false),
                    CapDo = table.Column<byte>(type: "tinyint", nullable: false),
                    NoiDung = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    LaDuPhong = table.Column<bool>(type: "bit", nullable: false),
                    ThoiGian = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoiYDaNhan", x => new { x.MaLuotChoi, x.CapDo });
                    table.CheckConstraint("CK_GoiYDaNhan_CapDo", "CapDo >= 1");
                    table.ForeignKey(
                        name: "FK_GoiYDaNhan_LuotChoi_MaLuotChoi",
                        column: x => x.MaLuotChoi,
                        principalTable: "LuotChoi",
                        principalColumn: "MaLuotChoi",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GoiYDaNhan");

            migrationBuilder.DropColumn(
                name: "GhiChu",
                table: "LuotChoi");
        }
    }
}
